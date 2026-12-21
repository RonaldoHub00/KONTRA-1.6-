// KONTRA 1.6 - roda UM mapa no jogo: grava tdm\match_config.ini, abre o cstrike.exe,
// espera fechar e le tdm\match_result.ini (escrito pelo tdm_core no fim da partida).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

public static class MatchRunner
{
    // Nivel dos bots da proxima partida = nivel do YaPB + 1 (1..5 -> bot_difficulty 0..4); 0 = o padrao do yapb.cfg.
    // Vale so para a proxima chamada de Play (a carreira define; a Partida Rapida nao).
    public static int BotLevel;

    // O humano sempre joga no lado T
    public static void Play(Team human, Team enemy, string map, Action<MatchResult> done)
    {
        string tdm = Data.MatchDir;
        string resultPath = Path.Combine(tdm, "match_result.ini");
        string idT = human.Id, idCT = enemy.Id;
        Directory.CreateDirectory(tdm);
        // no CS:GO o plugin le o loadout da pasta dele; a tela de Loadout grava no 1.6
        string loadout = Path.Combine(Data.Cstrike, "tdm\\loadout.ini");
        if (Data.IsCsgo && File.Exists(loadout)) File.Copy(loadout, Path.Combine(tdm, "loadout.ini"), true);
        // bots com os nicks do elenco: no T o humano ocupa uma vaga (4 nicks), no CT os 5
        var botsT = Bots(human, 4);
        var botsCT = Bots(enemy, 5);
        string rosterT = Roster(botsT), rosterCT = Roster(botsCT);
        // AWPers reais (Role == "AWP") nascem de AWP no jogo
        string awp = Roster(botsT.Concat(botsCT).Where(p => p.Role == "AWP").ToList());
        File.WriteAllText(Path.Combine(tdm, "match_config.ini"),
            "team_t=" + human.Name + "\r\nteam_ct=" + enemy.Name +
            "\r\nlogo_t=" + human.Id + "\r\nlogo_ct=" + enemy.Id +
            "\r\ntime_limit=240\r\novertime_time=30\r\nmap=" + map + "\r\n" +
            (BotLevel >= 1 && BotLevel <= 5 ? "bot_difficulty=" + (BotLevel - 1) + "\r\n" : "") +
            (rosterT != "" ? "roster_t=" + rosterT + "\r\n" : "") +
            (rosterCT != "" ? "roster_ct=" + rosterCT + "\r\n" : "") +
            (awp != "" ? "awp=" + awp + "\r\n" : ""));
        BotLevel = 0;
        if (File.Exists(resultPath)) File.Delete(resultPath);

        // multiplayer: amigos conectados na sala -> vagas para ate 5 humanos alem dos bots
        var lobby = Lobby.Current;
        bool friends = lobby != null && lobby.IsHost && lobby.HasFriends;
        Process game;
        try {
            game = Data.IsCsgo
                // CS:GO: -insecure (VAC desligado) e obrigatorio para o SourceMod; casual + plugin = TDM
                ? Process.Start(new ProcessStartInfo {
                    FileName = Path.Combine(Data.CsgoDir, "csgo.exe"),
                    WorkingDirectory = Data.CsgoDir,
                    Arguments = "-insecure -novid -console -nojoy -high +mat_queue_mode 2 +game_type 0 +game_mode 0 " + (friends ? "+maxplayers 16 +sv_lan 0" : "+maxplayers 10") + " +map " + map,
                    UseShellExecute = false
                })
                // 1.6: maxplayers 11 porque o YaPB deixa 1 vaga livre, entao 5x5 precisa de 11
                : Process.Start(new ProcessStartInfo {
                    FileName = Path.Combine(Data.ModDir, "cstrike.exe"),
                    WorkingDirectory = Data.ModDir,
                    Arguments = "-game cstrike -console +map " + map + " +maxplayers 11 +log on",
                    UseShellExecute = false
                });
        } catch (Exception e) {
            MessageBox.Show("Não consegui abrir o jogo:\n" + e.Message, "KONTRA 1.6");
            done(new MatchResult { Aborted = true });
            return;
        }

        var win = Application.Current.MainWindow;
        win.WindowState = WindowState.Minimized;
        var started = DateTime.Now;
        new Thread(() => {
            if (game != null) game.WaitForExit();
            // o cstrike.exe desta instalacao pode ser so um atualizador que abre o jogo de verdade
            if ((DateTime.Now - started).TotalSeconds < 15) WaitForGameProcesses();
            var r = ReadResult(resultPath, idT, idCT);
            win.Dispatcher.Invoke(new Action(() => {
                win.WindowState = WindowState.Normal;
                win.Activate();
                done(r);
            }));
        }) { IsBackground = true }.Start();
    }

    // Convidado do multiplayer: abre o CS:GO e conecta no servidor do anfitriao (o plugin e a carreira rodam so la).
    // -insecure nao e exigido para entrar num servidor inseguro, mas deixa o cliente igual ao anfitriao.
    public static void Join(string hostIp, string map)
    {
        if (!Data.IsCsgo) { MessageBox.Show("O multiplayer precisa do CS:GO legacy configurado no launcher.", "KONTRA 1.6"); return; }
        try {
            Process.Start(new ProcessStartInfo {
                FileName = Path.Combine(Data.CsgoDir, "csgo.exe"),
                WorkingDirectory = Data.CsgoDir,
                Arguments = "-insecure -novid -console -nojoy -high +mat_queue_mode 2 +connect " + hostIp + ":27015",
                UseShellExecute = false
            });
        } catch (Exception e) {
            MessageBox.Show("Não consegui abrir o CS:GO:\n" + e.Message, "KONTRA 1.6");
        }
    }

    // Espera ate 20 s o jogo aparecer e depois ate ele fechar
    static void WaitForGameProcesses()
    {
        var deadline = DateTime.Now.AddSeconds(20);
        bool seen = false;
        while (true) {
            var procs = Process.GetProcessesByName("cstrike").Concat(Process.GetProcessesByName("hl")).Concat(Process.GetProcessesByName("csgo")).ToList();
            if (procs.Count > 0) {
                seen = true;
                foreach (var p in procs) { try { p.WaitForExit(); } catch { } }
                continue; // pode ter aberto outro processo enquanto esperava
            }
            if (seen || DateTime.Now > deadline) return;
            Thread.Sleep(500);
        }
    }

    // Resultado que ficou no disco sem o launcher registrar (ex.: launcher fechado durante o jogo).
    // So vale se o match_config.ini for desta partida (mesmos times e mapa); o arquivo e consumido.
    public static MatchResult TakePendingResult(string teamT, string teamCT, string map)
    {
        string tdm = Data.MatchDir;
        string cfg = Path.Combine(tdm, "match_config.ini"), res = Path.Combine(tdm, "match_result.ini");
        if (!File.Exists(cfg) || !File.Exists(res)) return null;
        var kv = File.ReadAllLines(cfg).Select(l => l.Split(new[] { '=' }, 2)).Where(p => p.Length == 2)
            .GroupBy(p => p[0].Trim().ToLower()).ToDictionary(g => g.Key, g => g.Last()[1].Trim());
        Func<string, string> get = k => kv.ContainsKey(k) ? kv[k] : "";
        if (get("logo_t") != teamT || get("logo_ct") != teamCT || get("map") != map) return null;
        var r = ReadResult(res, teamT, teamCT);
        if (r.Aborted) return null;
        File.Delete(res);
        return r;
    }

    // "KSCERATO,yuurih,..." com nicks limpos (sem , " ; nem quebra de linha; ate 31 chars); "" se nao ha elenco
    static string Roster(List<Player> bots)
    {
        return string.Join(",", bots.Select(p => CleanNick(p.Nick)).Where(n => n != ""));
    }

    // os primeiros max jogadores do elenco; se o AWPer ficou de fora, ele entra no lugar do ultimo
    static List<Player> Bots(Team t, int max)
    {
        if (t == null || t.Players == null) return new List<Player>();
        var bots = t.Players.Where(p => p != null).Take(max).ToList();
        var awper = t.Players.FirstOrDefault(p => p != null && p.Role == "AWP");
        if (awper != null && !bots.Contains(awper) && bots.Count == max) bots[max - 1] = awper;
        return bots;
    }

    // shortcut: corta em 31 caracteres, nao bytes; nick nao-ASCII muito longo pode passar de 31 bytes no jogo
    static string CleanNick(string n)
    {
        n = new string((n ?? "").Where(c => c != ',' && c != '"' && c != ';' && c >= ' ').ToArray()).Trim();
        return n.Length > 31 ? n.Substring(0, 31).Trim() : n;
    }

    // Linhas "player=<nick>;<T|CT>;<kills>;<deaths>" do match_result.ini; lado T = teamT, CT = teamCT
    public static List<PlayerStat> ParsePlayers(IEnumerable<string> lines, string teamT, string teamCT)
    {
        var list = new List<PlayerStat>();
        foreach (var line in lines) {
            var kv = line.Split(new[] { '=' }, 2);
            if (kv.Length != 2 || kv[0].Trim().ToLower() != "player") continue;
            var f = kv[1].Split(';');
            if (f.Length != 4 || f[0].Trim() == "") continue;
            string side = f[1].Trim().ToUpper();
            if (side != "T" && side != "CT") continue;
            int k, d;
            int.TryParse(f[2].Trim(), out k);
            int.TryParse(f[3].Trim(), out d);
            list.Add(new PlayerStat { Nick = f[0].Trim(), Team = side == "T" ? teamT : teamCT, Kills = k, Deaths = d, Maps = 1 });
        }
        return list;
    }

    static MatchResult ReadResult(string path, string teamT, string teamCT)
    {
        if (!File.Exists(path)) return new MatchResult { Aborted = true };
        var lines = File.ReadAllLines(path);
        var kv = new Dictionary<string, string>();
        foreach (var line in lines) {
            var p = line.Split(new[] { '=' }, 2);
            if (p.Length == 2) kv[p[0].Trim().ToLower()] = p[1].Trim();
        }
        Func<string, string> get = k => kv.ContainsKey(k) ? kv[k] : "";
        Func<string, int> num = k => { int n; int.TryParse(get(k), out n); return n; };
        string winner = get("winner").ToUpper();
        if (winner != "T" && winner != "CT") return new MatchResult { Aborted = true };
        return new MatchResult {
            Winner = winner, ScoreT = num("score_t"), ScoreCT = num("score_ct"),
            Overtime = get("overtime") == "1", MvpName = get("mvp_name"), MvpKills = num("mvp_kills"),
            Players = ParsePlayers(lines, teamT, teamCT)
        };
    }
}
