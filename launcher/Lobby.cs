// KONTRA 1.6 - multiplayer sem servidor: codigo de amizade + sala por TCP entre os PCs
// (Radmin VPN ou rede local). O anfitriao abre a sala (porta 27600) e o CS:GO como servidor;
// os amigos entram pelo codigo, clicam em Pronto e o launcher deles conecta no CS:GO do anfitriao.
// Protocolo: uma mensagem JSON por linha. Convidado -> anfitriao: join {nick}, ready {ready}, ping.
// Anfitriao -> convidado: state {players[{nick, ready}], team, ev, next, map}, start {ip, map}, bye {msg}.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

public class Friend { public string Name; public string Code; }

public static class FriendCode
{
    public const int DefaultPort = 27600;
    const string Abc = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"; // sem 0, 1, I, O

    // 32 bits do IPv4 + 8 bits (porta - 27600) = 40 bits = 8 letras: "KTR-XXXX-XXXX"
    public static string Encode(IPAddress ip, int port)
    {
        var b = ip.GetAddressBytes();
        if (b.Length != 4 || port < DefaultPort || port > DefaultPort + 255) throw new ArgumentException("precisa de IPv4 e porta 27600..27855");
        ulong v = ((ulong)b[0] << 32) | ((ulong)b[1] << 24) | ((ulong)b[2] << 16) | ((ulong)b[3] << 8) | (uint)(port - DefaultPort);
        var s = new char[8];
        for (int i = 7; i >= 0; i--) { s[i] = Abc[(int)(v & 31)]; v >>= 5; }
        var t = new string(s);
        return "KTR-" + t.Substring(0, 4) + "-" + t.Substring(4);
    }

    // aceita minusculas, espacos e sem tracos; false se nao for um codigo valido
    public static bool Decode(string code, out IPAddress ip, out int port)
    {
        ip = null; port = 0;
        string s = new string((code ?? "").ToUpperInvariant().Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')).ToArray());
        if (s.Length == 11 && s.StartsWith("KTR")) s = s.Substring(3);
        if (s.Length != 8) return false;
        ulong v = 0;
        foreach (char c in s) {
            int k = Abc.IndexOf(c);
            if (k < 0) return false;
            v = (v << 5) | (uint)k;
        }
        ip = new IPAddress(new[] { (byte)(v >> 32), (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8) });
        port = DefaultPort + (int)(v & 255);
        return true;
    }

    // IP do Radmin VPN (26.x.x.x) se houver; senao o primeiro IPv4 de rede local; null se nenhum
    public static IPAddress MyIp()
    {
        var all = new List<IPAddress>();
        try {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) {
                if (n.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var a in n.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork) all.Add(a.Address);
            }
        } catch { }
        var radmin = all.FirstOrDefault(a => a.GetAddressBytes()[0] == 26);
        return radmin ?? all.FirstOrDefault(a => {
            var b = a.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168);
        });
    }

    public static string MyCode()
    {
        var ip = MyIp();
        return ip == null ? null : Encode(ip, DefaultPort);
    }

    static string FriendsPath { get { return Path.Combine(Data.KontraDir, "friends.json"); } }

    public static List<Friend> LoadFriends()
    {
        try {
            var l = new JavaScriptSerializer().Deserialize<List<Friend>>(File.ReadAllText(FriendsPath));
            if (l != null) return l.Where(f => f != null && f.Code != null).ToList();
        } catch { }
        return new List<Friend>();
    }

    public static void SaveFriends(List<Friend> l) { File.WriteAllText(FriendsPath, new JavaScriptSerializer().Serialize(l)); }
}

public class LobbyPlayer { public string Nick; public bool Ready; }

public class Lobby
{
    public static Lobby Current;                    // sala aberta (anfitriao ou convidado); null = sem multiplayer
    public static Action<string, string> OnStart;   // convidado: (ip do anfitriao, mapa) quando o anfitriao comeca
    public event Action Changed;                    // chamado na thread da interface

    public bool IsHost, Closed, Connected, MeReady;
    public string Status = "";                      // erro ou aviso para a tela
    public string Team = "", Event = "", Next = "", Map = ""; // resumo da carreira do anfitriao
    public string HostIp = "";
    readonly List<LobbyPlayer> players = new List<LobbyPlayer>(); // [0] = anfitriao
    readonly object gate = new object();
    TcpListener listener;
    readonly List<Conn> conns = new List<Conn>();   // anfitriao: um por amigo
    Conn server;                                    // convidado: conexao com o anfitriao

    class Conn { public TcpClient Tcp; public StreamWriter W; public LobbyPlayer P; }

    const int MaxLine = 4096, MaxPlayers = 5, Timeout = 20000;
    const string NoConnect = "Não consegui conectar na sala do amigo. Confira: os dois com o Radmin VPN ligado e na mesma rede, " +
        "o código certo, a sala criada e o KONTRA liberado no Firewall do Windows do anfitrião (clique em Permitir no aviso).";

    public List<LobbyPlayer> Players()
    {
        lock (gate) return players.Select(p => new LobbyPlayer { Nick = p.Nick, Ready = p.Ready }).ToList();
    }
    public bool HasFriends { get { lock (gate) return !Closed && conns.Count > 0; } }
    public bool AllReady { get { lock (gate) return conns.All(c => c.P.Ready); } }

    // ---- anfitriao ------------------------------------------------------------------
    public static Lobby Host(string nick, int port, out string error)
    {
        error = null;
        var l = new Lobby { IsHost = true, Connected = true };
        l.players.Add(new LobbyPlayer { Nick = CleanNick(nick), Ready = true });
        try { l.listener = new TcpListener(IPAddress.Any, port); l.listener.Start(); }
        catch (Exception e) { error = "Não consegui abrir a sala na porta " + port + ": " + e.Message; return null; }
        new Thread(l.AcceptLoop) { IsBackground = true }.Start();
        new Thread(() => { while (!l.Closed) { Thread.Sleep(5000); l.Broadcast(false); } }) { IsBackground = true }.Start(); // mantem a conexao viva
        return l;
    }

    // resumo mostrado para os amigos na sala
    public void SetCareer(string team, string ev, string next, string map)
    {
        lock (gate) { Team = team ?? ""; Event = ev ?? ""; Next = next ?? ""; Map = map ?? ""; }
        Broadcast(true);
    }

    // manda os amigos conectarem; o Pronto volta a false para o proximo mapa
    public void Start(string map)
    {
        List<Conn> list;
        lock (gate) { list = conns.ToList(); foreach (var c in list) c.P.Ready = false; }
        foreach (var c in list) Send(c, new { t = "start", ip = HostIp, map = map });
        Broadcast(true);
    }

    void AcceptLoop()
    {
        while (!Closed) {
            TcpClient t;
            try { t = listener.AcceptTcpClient(); } catch { return; }
            new Thread(() => Serve(t)) { IsBackground = true }.Start();
        }
    }

    void Serve(TcpClient t)
    {
        var c = new Conn { Tcp = t };
        try {
            t.ReceiveTimeout = Timeout; t.SendTimeout = 5000;
            var s = t.GetStream();
            c.W = new StreamWriter(s, new UTF8Encoding(false));
            var m = Parse(ReadLine(s));
            string nick = m != null && (string)m["t"] == "join" ? CleanNick(Str(m, "nick")) : "";
            if (nick == "") return;
            lock (gate) {
                if (Closed) return;
                if (players.Count >= MaxPlayers) { Send(c, new { t = "bye", msg = "A sala está cheia (máximo " + MaxPlayers + " jogadores)." }); return; }
                string baseNick = nick;
                for (int i = 2; players.Any(p => p.Nick == nick); i++) nick = baseNick + " " + i;
                c.P = new LobbyPlayer { Nick = nick };
                players.Add(c.P); conns.Add(c);
            }
            Broadcast(true);
            string line;
            while ((line = ReadLine(s)) != null) {
                m = Parse(line);
                if (m != null && (string)m["t"] == "ready") { lock (gate) c.P.Ready = Bool(m, "ready"); Broadcast(true); }
            }
        } catch { }
        finally {
            bool was;
            lock (gate) { was = conns.Remove(c); if (c.P != null) players.Remove(c.P); }
            try { t.Close(); } catch { }
            if (was) Broadcast(true);
        }
    }

    void Broadcast(bool changed)
    {
        object st; List<Conn> list;
        lock (gate) {
            st = new { t = "state", players = players.Select(p => new { nick = p.Nick, ready = p.Ready }).ToArray(), team = Team, ev = Event, next = Next, map = Map };
            list = conns.ToList();
        }
        foreach (var c in list) Send(c, st);
        if (changed) Raise();
    }

    // ---- convidado ------------------------------------------------------------------
    public static Lobby Join(string nick, IPAddress ip, int port)
    {
        var l = new Lobby { HostIp = ip.ToString(), Status = "Conectando na sala..." };
        new Thread(() => l.ClientLoop(CleanNick(nick), ip, port)) { IsBackground = true }.Start();
        return l;
    }

    public void SetReady(bool ready)
    {
        MeReady = ready;
        var c = server;
        if (c != null) Send(c, new { t = "ready", ready = ready });
        Raise();
    }

    void ClientLoop(string nick, IPAddress ip, int port)
    {
        var t = new TcpClient();
        try {
            var ar = t.BeginConnect(ip, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(6000)) throw new TimeoutException();
            t.EndConnect(ar);
        } catch {
            try { t.Close(); } catch { }
            Fail(NoConnect);
            return;
        }
        var c = new Conn { Tcp = t };
        try {
            t.ReceiveTimeout = Timeout; t.SendTimeout = 5000;
            var s = t.GetStream();
            c.W = new StreamWriter(s, new UTF8Encoding(false));
            lock (gate) { if (Closed) { t.Close(); return; } server = c; }
            Send(c, new { t = "join", nick = nick });
            new Thread(() => { while (!Closed) { Thread.Sleep(5000); Send(c, new { t = "ping" }); } }) { IsBackground = true }.Start();
            string line;
            while ((line = ReadLine(s)) != null) {
                var m = Parse(line);
                if (m == null) continue;
                string type = (string)m["t"];
                if (type == "state") { ApplyState(m); Raise(); }
                else if (type == "bye") { Fail(Str(m, "msg")); return; }
                else if (type == "start") {
                    string map = Str(m, "map");
                    if (!Regex.IsMatch(map, "^[A-Za-z0-9_]{1,64}$")) map = "";
                    MeReady = false;
                    var h = OnStart;
                    // conecta no IP que eu usei para chegar ao anfitriao, nao no que veio na mensagem
                    if (h != null && !Closed) Dispatch(() => h(HostIp, map));
                    Raise();
                }
            }
        } catch { }
        if (!Closed) Fail("A conexão com o anfitrião caiu (ele fechou a sala ou o Radmin VPN desconectou).");
    }

    void ApplyState(Dictionary<string, object> m)
    {
        object o;
        var list = new List<LobbyPlayer>();
        if (m.TryGetValue("players", out o) && o is object[])
            foreach (var e in ((object[])o).Take(MaxPlayers)) {
                var d = e as Dictionary<string, object>;
                if (d == null) continue;
                string nick = CleanNick(Str(d, "nick"));
                if (nick != "") list.Add(new LobbyPlayer { Nick = nick, Ready = Bool(d, "ready") });
            }
        lock (gate) {
            players.Clear(); players.AddRange(list);
            Team = Str(m, "team"); Event = Str(m, "ev"); Next = Str(m, "next"); Map = Str(m, "map");
            Connected = true; Status = "";
        }
    }

    // ---- comum ----------------------------------------------------------------------
    public static void Leave()
    {
        var l = Current;
        Current = null;
        if (l != null) l.Close();
    }

    public void Close()
    {
        List<Conn> list;
        lock (gate) { Closed = true; list = conns.ToList(); if (server != null) list.Add(server); }
        try { if (listener != null) listener.Stop(); } catch { }
        foreach (var c in list) { try { c.Tcp.Close(); } catch { } }
    }

    void Fail(string msg)
    {
        Status = msg; Connected = false;
        Close();
        Raise();
    }

    void Raise() { Dispatch(() => { var h = Changed; if (h != null) h(); }); }

    static void Dispatch(Action a)
    {
        var app = Application.Current;
        if (app != null) app.Dispatcher.BeginInvoke(a); else a();
    }

    static void Send(Conn c, object msg)
    {
        try { lock (c) { c.W.WriteLine(new JavaScriptSerializer().Serialize(msg)); c.W.Flush(); } }
        catch { try { c.Tcp.Close(); } catch { } } // a thread de leitura percebe e limpa
    }

    // uma linha UTF-8 de no maximo MaxLine bytes; null no fim da conexao
    static string ReadLine(Stream s)
    {
        var buf = new List<byte>();
        while (true) {
            int b = s.ReadByte();
            if (b < 0) return null;
            if (b == '\n') return Encoding.UTF8.GetString(buf.ToArray()).TrimEnd('\r');
            if (buf.Count >= MaxLine) throw new IOException("mensagem grande demais");
            buf.Add((byte)b);
        }
    }

    // objeto JSON com "t" texto; null para qualquer outra coisa
    public static Dictionary<string, object> Parse(string line)
    {
        if (line == null || line.Length > MaxLine) return null;
        try {
            var d = new JavaScriptSerializer().DeserializeObject(line) as Dictionary<string, object>;
            return d != null && d.ContainsKey("t") && d["t"] is string ? d : null;
        } catch { return null; }
    }

    static string Str(Dictionary<string, object> d, string k)
    {
        object o;
        if (!d.TryGetValue(k, out o) || !(o is string)) return "";
        var s = new string(((string)o).Where(c => c >= ' ').ToArray()).Trim();
        return s.Length > 80 ? s.Substring(0, 80) : s;
    }

    static bool Bool(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is bool && (bool)o; }

    public static string CleanNick(string n)
    {
        n = new string((n ?? "").Where(c => c >= ' ' && c != '"' && c != ';' && c != ',').ToArray()).Trim();
        return n.Length > 24 ? n.Substring(0, 24).Trim() : n;
    }

    // ---- --teste-lobby: codigos, mensagens e uma sala de verdade em 127.0.0.1 --------
    public static int SelfTest()
    {
        int fail = 0;
        Action<bool, string> check = (ok, what) => { if (!ok) { fail++; Console.Error.WriteLine("FALHOU: " + what); } };
        foreach (var sample in new[] { "26.12.200.7", "192.168.0.10", "10.0.0.1", "0.0.0.0", "255.255.255.255", "172.16.5.4" })
            foreach (int port in new[] { 27600, 27601, 27855 }) {
                string code = FriendCode.Encode(IPAddress.Parse(sample), port);
                IPAddress ip; int p;
                check(Regex.IsMatch(code, "^KTR-[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}$"), "formato " + code);
                check(FriendCode.Decode(code, out ip, out p) && ip.ToString() == sample && p == port, "ida e volta " + sample + ":" + port);
                check(FriendCode.Decode(" " + code.ToLower().Replace("-", "") + " ", out ip, out p) && ip.ToString() == sample, "minusculas " + code);
                check(FriendCode.Decode(code.Substring(4), out ip, out p) && ip.ToString() == sample, "sem KTR " + code);
            }
        IPAddress x; int y;
        foreach (var bad in new[] { null, "", "KTR", "KTR-0000-0000", "KTR-ABCD-EFG", "KTR-ABCD-EFGHJ", "KTR-ABCD-EFGI" })
            check(!FriendCode.Decode(bad, out x, out y), "codigo invalido aceito: " + bad);

        foreach (var bad in new[] { null, "", "lixo", "{}", "[1,2]", "{\"t\":5}", "{\"t\":null}", "\"join\"", "{\"t\":\"join\"" })
            check(Parse(bad) == null, "mensagem invalida aceita: " + bad);
        var j = Parse("{\"t\":\"join\",\"nick\":\"Fulano\"}");
        check(j != null && Str(j, "nick") == "Fulano", "join valido");
        check(CleanNick(" a;b\"c,d\n ") == "abcd", "limpa nick");
        check(CleanNick(new string('x', 50)).Length == 24, "corta nick");
        var st = Parse("{\"t\":\"state\",\"players\":[{\"nick\":\"A\",\"ready\":true},5,{\"nick\":\"\"},{\"nick\":\"B\",\"ready\":\"sim\"}]}");
        var tmp = new Lobby();
        tmp.ApplyState(st);
        var pl = tmp.Players();
        check(pl.Count == 2 && pl[0].Ready && !pl[1].Ready, "state com lixo no meio");

        // sala de verdade no loopback
        string err;
        var host = Host("Anfitrião", 27650, out err);
        check(host != null, "abrir sala: " + err);
        if (host == null) return fail;
        host.HostIp = "127.0.0.1";
        string gotIp = null, gotMap = null;
        OnStart = (ip, map) => { gotIp = ip; gotMap = map; };
        var guest = Join("Amigo", IPAddress.Loopback, 27650);
        Func<Func<bool>, bool> wait = cond => { for (int i = 0; i < 100 && !cond(); i++) Thread.Sleep(50); return cond(); };
        check(wait(() => host.HasFriends && guest.Players().Count == 2), "amigo entrou");
        check(!host.AllReady, "ainda nao pronto");
        guest.SetReady(true);
        check(wait(() => host.AllReady), "pronto chegou no anfitriao");
        host.SetCareer("FURIA", "IEM Katowice", "vs NAVI", "Dust2");
        check(wait(() => guest.Team == "FURIA" && guest.Map == "Dust2"), "resumo da carreira chegou");
        host.Start("de_dust2");
        check(wait(() => gotMap == "de_dust2" && gotIp == "127.0.0.1"), "start chegou");
        check(!host.AllReady, "pronto zerado depois do start");
        // um cliente que manda lixo nao derruba a sala
        var junk = new TcpClient("127.0.0.1", 27650);
        var js = junk.GetStream();
        var bytes = Encoding.UTF8.GetBytes("{nao e json}\n" + new string('a', 5000) + "\n");
        js.Write(bytes, 0, bytes.Length);
        Thread.Sleep(300);
        junk.Close();
        check(wait(() => host.Players().Count == 2), "lixo ignorado");
        guest.Close();
        check(wait(() => !host.HasFriends), "amigo saiu");
        host.Close();
        OnStart = null;
        return fail;
    }
}
