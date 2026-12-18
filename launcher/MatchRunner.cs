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
    // Nivel dos bots da proxima partida (1 facil, 2 medio, 3 dificil); 0 = o padrao do yapb.cfg.
    // Vale so para a proxima chamada de Play (a carreira define; a Partida Rapida nao).
    public static int BotLevel;

    // O humano sempre joga no lado T
    public static void Play(Team human, Team enemy, string map, Action<MatchResult> done)
    {
        string tdm = Path.Combine(Data.Cstrike, "tdm");
        string resultPath = Path.Combine(tdm, "match_result.ini");
        Directory.CreateDirectory(tdm);
        File.WriteAllText(Path.Combine(tdm, "match_config.ini"),
            "team_t=" + human.Name + "\r\nteam_ct=" + enemy.Name +
            "\r\nlogo_t=" + human.Id + "\r\nlogo_ct=" + enemy.Id +
            "\r\ntime_limit=240\r\novertime_time=30\r\nmap=" + map + "\r\n" +
            (BotLevel > 0 ? "bot_difficulty=" + BotLevel + "\r\n" : ""));
        BotLevel = 0;
        if (File.Exists(resultPath)) File.Delete(resultPath);

        Process game;
        try {
            // maxplayers 11: o plugin de bots deixa 1 vaga livre, entao 5x5 precisa de 11
            game = Process.Start(new ProcessStartInfo {
                FileName = Path.Combine(Data.ModDir, "cstrike.exe"),
                WorkingDirectory = Data.ModDir,
                Arguments = "-game cstrike -console +map " + map + " +maxplayers 11 +log on",
                UseShellExecute = false
            });
        } catch (Exception e) {
            MessageBox.Show("Não consegui abrir o cstrike.exe:\n" + e.Message, "KONTRA 1.6");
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
            var r = ReadResult(resultPath);
            win.Dispatcher.Invoke(new Action(() => {
                win.WindowState = WindowState.Normal;
                win.Activate();
                done(r);
            }));
        }) { IsBackground = true }.Start();
    }

    // Espera ate 20 s o jogo aparecer e depois ate ele fechar
    static void WaitForGameProcesses()
    {
        var deadline = DateTime.Now.AddSeconds(20);
        bool seen = false;
        while (true) {
            var procs = Process.GetProcessesByName("cstrike").Concat(Process.GetProcessesByName("hl")).ToList();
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
        string tdm = Path.Combine(Data.Cstrike, "tdm");
        string cfg = Path.Combine(tdm, "match_config.ini"), res = Path.Combine(tdm, "match_result.ini");
        if (!File.Exists(cfg) || !File.Exists(res)) return null;
        var kv = File.ReadAllLines(cfg).Select(l => l.Split(new[] { '=' }, 2)).Where(p => p.Length == 2)
            .GroupBy(p => p[0].Trim().ToLower()).ToDictionary(g => g.Key, g => g.Last()[1].Trim());
        Func<string, string> get = k => kv.ContainsKey(k) ? kv[k] : "";
        if (get("logo_t") != teamT || get("logo_ct") != teamCT || get("map") != map) return null;
        var r = ReadResult(res);
        if (r.Aborted) return null;
        File.Delete(res);
        return r;
    }

    static MatchResult ReadResult(string path)
    {
        if (!File.Exists(path)) return new MatchResult { Aborted = true };
        var kv = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(path)) {
            var p = line.Split(new[] { '=' }, 2);
            if (p.Length == 2) kv[p[0].Trim().ToLower()] = p[1].Trim();
        }
        Func<string, string> get = k => kv.ContainsKey(k) ? kv[k] : "";
        Func<string, int> num = k => { int n; int.TryParse(get(k), out n); return n; };
        string winner = get("winner").ToUpper();
        if (winner != "T" && winner != "CT") return new MatchResult { Aborted = true };
        return new MatchResult {
            Winner = winner, ScoreT = num("score_t"), ScoreCT = num("score_ct"),
            Overtime = get("overtime") == "1", MvpName = get("mvp_name"), MvpKills = num("mvp_kills")
        };
    }
}
