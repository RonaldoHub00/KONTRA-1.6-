// KONTRA 1.6 - tela Multiplayer: meu codigo de amizade, lista de amigos e a sala (anfitriao ou convidado).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class LobbyPage : Grid
{
    readonly StackPanel room = new StackPanel();
    readonly StackPanel friendsList = new StackPanel();
    List<Friend> friends = FriendCode.LoadFriends();
    Lobby watched;

    public LobbyPage()
    {
        Ui.Decorate(this, "MULTIPLAYER", "JOGUE O CAMPEONATO COM SEUS AMIGOS  /  RADMIN VPN OU REDE LOCAL");
        Children.Add(Panel(40, 560, 1, Left()));
        Children.Add(Panel(624, 616, 2, room));
        Unloaded += (s, e) => Watch(null);
        Lobby.OnStart = MatchRunner.Join;
        DrawRoom();
    }

    static FrameworkElement Panel(double x, double w, int index, UIElement body)
    {
        var glass = Ui.Glass(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        glass.Width = w; glass.Height = 520; glass.Margin = new Thickness(x, 156, 0, 0);
        glass.HorizontalAlignment = HorizontalAlignment.Left; glass.VerticalAlignment = VerticalAlignment.Top;
        Ui.AnimateIn(glass, index);
        return glass;
    }

    static TextBox Box(double width)
    {
        return new TextBox {
            FontFamily = Ui.Font, FontSize = 20, Width = width, MaxLength = 24, Foreground = Brushes.White, Background = CareerKit.Box,
            CaretBrush = Brushes.White, BorderBrush = CareerKit.LineBr, BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 2, 8, 2), VerticalContentAlignment = VerticalAlignment.Center
        };
    }

    static Border Small(string text, Action click)
    {
        var b = Ui.Button(text, 18, click);
        b.Padding = new Thickness(12, 3, 12, 3); b.Margin = new Thickness(8, 0, 0, 0);
        b.VerticalAlignment = VerticalAlignment.Center;
        return b;
    }

    // ---- coluna da esquerda: meu codigo e amigos -------------------------------------
    UIElement Left()
    {
        var p = new StackPanel();
        p.Children.Add(CareerKit.T("MEU CÓDIGO DE AMIZADE", 22, Brushes.White));
        string code = FriendCode.MyCode();
        if (code == null) p.Children.Add(Para("Sem rede: ligue o Radmin VPN (ou conecte na rede local) e abra esta tela de novo.", 16, CareerKit.Lose));
        else {
            var copy = Small("Copiar", () => { try { Clipboard.SetText(code); } catch { } });
            p.Children.Add(CareerKit.HRow(CareerKit.T(code, 40, Ui.Gold), copy));
            var ip = FriendCode.MyIp();
            p.Children.Add(Para(ip.GetAddressBytes()[0] == 26 ? "Pelo Radmin VPN (" + ip + ")." : "Pela rede local (" + ip + "). Para jogar pela internet, ligue o Radmin VPN.", 14, CareerKit.Gray(160)));
        }
        p.Children.Add(CareerKit.M(CareerKit.T("AMIGOS", 22, Brushes.White), 0, 20, 0, 6));
        var name = Box(170); var fcode = Box(170); fcode.MaxLength = 16;
        var msg = Para("", 15, CareerKit.Lose);
        Func<bool> valid = () => {
            IPAddress ip; int port;
            bool ok = FriendCode.Decode(fcode.Text, out ip, out port);
            msg.Text = ok ? "" : "Código inválido. Ele tem o formato KTR-XXXX-XXXX.";
            return ok;
        };
        p.Children.Add(CareerKit.HRow(CareerKit.T("Nome ", 15, CareerKit.Gray(160)), name, CareerKit.T("  Código ", 15, CareerKit.Gray(160)), fcode));
        p.Children.Add(CareerKit.M(CareerKit.HRow(
            CareerKit.M(Small("Adicionar", () => {
                if (!valid()) return;
                IPAddress ip; int port; FriendCode.Decode(fcode.Text, out ip, out port);
                friends.Add(new Friend { Name = Lobby.CleanNick(name.Text) == "" ? "Amigo" : Lobby.CleanNick(name.Text), Code = FriendCode.Encode(ip, port) });
                SaveFriends(); name.Text = ""; fcode.Text = "";
            }), 0, 0, 0, 0),
            Small("Entrar sem salvar", () => { if (valid()) JoinCode(fcode.Text); })), 0, 6, 0, 2));
        p.Children.Add(msg);
        p.Children.Add(CareerKit.M(friendsList, 0, 8, 0, 0));
        DrawFriends();
        return p;
    }

    void SaveFriends()
    {
        try { FriendCode.SaveFriends(friends); } catch (Exception e) { MessageBox.Show("Não consegui salvar friends.json: " + e.Message, "KONTRA 1.6"); }
        DrawFriends();
    }

    void DrawFriends()
    {
        friendsList.Children.Clear();
        if (friends.Count == 0) friendsList.Children.Add(Para("Nenhum amigo ainda. Peça o código dele e adicione acima.", 16, CareerKit.Gray(150)));
        foreach (var f in friends) {
            var fr = f;
            var row = CareerKit.Cols(new double[] { -1, 150, 0, 0 },
                CareerKit.T(fr.Name, 20, Brushes.White), CareerKit.T(fr.Code, 16, CareerKit.Gray(170)),
                Small("Entrar", () => JoinCode(fr.Code)), Small("Remover", () => { friends.Remove(fr); SaveFriends(); }));
            row.Margin = new Thickness(0, 0, 0, 6);
            friendsList.Children.Add(row);
        }
    }

    // ---- coluna da direita: a sala -----------------------------------------------------
    void JoinCode(string code)
    {
        IPAddress ip; int port;
        if (!FriendCode.Decode(code, out ip, out port)) return;
        if (!Data.IsCsgo) { MessageBox.Show("O multiplayer precisa do CS:GO legacy configurado no launcher.", "KONTRA 1.6"); return; }
        Lobby.Leave();
        Lobby.Current = Lobby.Join(Data.HumanNick, ip, port);
        DrawRoom();
    }

    void CreateRoom()
    {
        if (!Data.IsCsgo) { MessageBox.Show("O multiplayer precisa do CS:GO legacy configurado no launcher.", "KONTRA 1.6"); return; }
        var ip = FriendCode.MyIp();
        if (ip == null) { MessageBox.Show("Sem rede: ligue o Radmin VPN ou conecte na rede local.", "KONTRA 1.6"); return; }
        Lobby.Leave();
        string err;
        var l = Lobby.Host(Data.HumanNick, FriendCode.DefaultPort, out err);
        if (l == null) { MessageBox.Show(err, "KONTRA 1.6"); return; }
        l.HostIp = ip.ToString();
        Lobby.Current = l;
        DrawRoom();
    }

    void Watch(Lobby l)
    {
        if (watched != null) watched.Changed -= DrawRoom;
        watched = l;
        if (l != null) l.Changed += DrawRoom;
    }

    void DrawRoom()
    {
        var l = Lobby.Current;
        if (l != watched) Watch(l);
        room.Children.Clear();
        if (l == null) {
            room.Children.Add(CareerKit.T("SALA", 22, Brushes.White));
            room.Children.Add(CareerKit.M(Para("Crie uma sala e passe seu código para os amigos, ou clique em Entrar no amigo que criou a sala. " +
                "Todos precisam do Radmin VPN ligado (ou da mesma rede local) e do mesmo CS:GO legacy.", 17, CareerKit.Gray(190)), 0, 6, 0, 16));
            room.Children.Add(AlignLeft(Ui.Button("Criar sala", 26, CreateRoom)));
            return;
        }
        if (l.Closed) {
            room.Children.Add(CareerKit.T("SALA FECHADA", 22, CareerKit.Lose));
            room.Children.Add(CareerKit.M(Para(l.Status, 17, CareerKit.Gray(200)), 0, 6, 0, 16));
            room.Children.Add(AlignLeft(Ui.Button("OK", 26, () => { Lobby.Leave(); DrawRoom(); })));
            return;
        }
        if (!l.Connected) {
            room.Children.Add(Para(l.Status, 22, Brushes.White));
            room.Children.Add(CareerKit.M(AlignLeft(Ui.Button("Cancelar", 22, () => { Lobby.Leave(); DrawRoom(); })), 0, 16, 0, 0));
            return;
        }
        var pl = l.Players();
        room.Children.Add(CareerKit.T(l.IsHost ? "SUA SALA" : "SALA DE " + (pl.Count > 0 ? pl[0].Nick.ToUpper() : "?"), 22, Brushes.White));
        for (int i = 0; i < pl.Count; i++) {
            string state = i == 0 ? "anfitrião" : pl[i].Ready ? "PRONTO" : "esperando";
            room.Children.Add(CareerKit.Cols(new double[] { -1, 0 }, CareerKit.T(pl[i].Nick, 22, Brushes.White),
                CareerKit.T(state, 20, i == 0 ? Ui.Gold : pl[i].Ready ? CareerKit.Win : CareerKit.Gray(150))));
        }
        room.Children.Add(CareerKit.M(CareerKit.T("CAMPEONATO DO ANFITRIÃO", 18, CareerKit.Gray(170)), 0, 16, 0, 2));
        if (l.Team == "") room.Children.Add(CareerKit.T("O anfitrião ainda não abriu a próxima partida.", 17, CareerKit.Gray(190)));
        else {
            room.Children.Add(CareerKit.T(l.Team + "  ·  " + l.Event, 22, Brushes.White));
            room.Children.Add(CareerKit.T("Próxima: " + l.Next + "  ·  " + l.Map, 20, CareerKit.Gray(210)));
        }
        if (l.IsHost) {
            room.Children.Add(CareerKit.M(Para("Jogue o campeonato normalmente. Quando clicar em Jogar, a partida começa sozinha assim que todos " +
                "estiverem prontos, e o CS:GO dos amigos entra no seu. Libere o KONTRA e o CS:GO no Firewall do Windows se ele perguntar.", 15, CareerKit.Gray(170)), 0, 14, 0, 10));
            room.Children.Add(CareerKit.HRow(Ui.Button("Ir para o campeonato", 22, () => Nav.Go(new CareerPage())), Small("Fechar sala", () => { Lobby.Leave(); DrawRoom(); })));
        } else {
            room.Children.Add(CareerKit.M(Para("Clique em Pronto. Quando o anfitrião começar, seu CS:GO abre e entra no servidor dele. " +
                "Se não conectar, abra o console (tecla ') e digite retry.", 15, CareerKit.Gray(170)), 0, 14, 0, 10));
            var ready = Ui.Button(l.MeReady ? "PRONTO ✓" : "Pronto", 26, () => l.SetReady(!l.MeReady));
            if (l.MeReady) Ui.StyleCard(ready, true);
            room.Children.Add(CareerKit.HRow(ready, Small("Sair da sala", () => { Lobby.Leave(); DrawRoom(); })));
        }
    }

    // paragrafo que quebra linha (CareerKit.T corta com reticencias)
    static TextBlock Para(string s, double size, Brush b)
    {
        var t = Ui.Text(s, size, b);
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    static FrameworkElement AlignLeft(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
}
