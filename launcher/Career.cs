// KONTRA 1.6 - motor da carreira (temporadas, suico, playoffs, simulacao, estatisticas, ranking, saves).
// So logica: a UI joga as minhas series e devolve via ReportMySeries.
// C# 5 (csc do .NET Framework 4). Textos com acento usam \u para nao depender do codepage do csc.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public static class CareerEngine
{
    const int EventsPerSeason = 14;
    static Random rng = new Random();

    // Calendario fixo da temporada (indices 6 e 13 = Majors, que trocam de nome a cada temporada).
    static readonly string[][] Calendar = {
        new[] { "IEM Katowice", "IEM" }, new[] { "Thunderpick World Championship", "THUNDERPICK" },
        new[] { "PGL Cluj-Napoca", "PGL" }, new[] { "BLAST Open Lisbon", "BLAST" },
        new[] { "BLAST Rivals Hong Kong", "RIVALS" }, new[] { "PGL Astana", "PGL" }, null,
        new[] { "Esports World Cup", "EWC" }, new[] { "IEM Dallas", "IEM" },
        new[] { "Thunderpick Open Malta", "THUNDERPICK" }, new[] { "BLAST Rivals Seville", "RIVALS" },
        new[] { "PGL Bucharest", "PGL" }, new[] { "IEM Chengdu", "IEM" }, null,
    };
    static readonly string[] Majors = { "PGL Major Copenhagen", "IEM Major Cologne", "BLAST Major Austin", "PGL Major Antwerp", "BLAST Major Paris", "IEM Major Rio" };

    // ---------------------------------------------------------------- API publica

    public static CareerState NewCareer(string myTeamId, string slot)
    {
        CareerState c = new CareerState();
        c.MyTeam = myTeamId;
        c.Season = 1;
        c.Slot = UniqueSlot(Sanitize(slot)); // nunca sobrescreve outra carreira com o mesmo nome
        FillSeason(c);
        return c;
    }

    public static EventState CurrentEvent(CareerState c)
    {
        return c.Events[c.EventIndex];
    }

    public static SeriesState NextMySeries(CareerState c)
    {
        EventState ev = CurrentEvent(c);
        while (true)
        {
            if (ev.Champion != null || ev.MyEliminated) { Close(c, ev, true); return null; }
            List<SeriesState> open = Open(ev);
            SeriesState mine = open.Find(s => s.A == c.MyTeam || s.B == c.MyTeam);
            if (mine != null)
            {
                // Contrato da UI: A = meu time (serie ainda vazia, trocar e seguro).
                if (mine.B == c.MyTeam) { mine.B = mine.A; mine.A = c.MyTeam; }
                return mine;
            }
            if (open.Count > 0) SimulateOpen(ev, c.MyTeam, null, true);
            else CreateNextRound(ev);
        }
    }

    public static void ReportMySeries(CareerState c, SeriesState s)
    {
        EventState ev = CurrentEvent(c);
        // A UI pode devolver uma copia (ex.: depois de Load); valida contra a serie aberta real.
        SeriesState real = Open(ev).Find(x => x.Stage == s.Stage && x.A == s.A && x.B == s.B);
        if (real == null) throw new InvalidOperationException("Serie nao encontrada ou ja jogada: " + s.A + " x " + s.B);
        if (real != s) real.Maps = s.Maps;

        int need = real.Bo / 2 + 1, winsA = 0, winsB = 0;
        foreach (MapGame m in real.Maps)
        {
            if (m.Winner == null) m.Winner = m.ScoreA >= m.ScoreB ? real.A : real.B;
            if (m.Winner == real.A) winsA++; else winsB++;
            if (m.Stats == null || m.Stats.Count == 0) SimStats(m, real.A, real.B); // jogo sem estatistica: estima
            else FillRatings(m);
        }
        if (winsA != need && winsB != need) throw new InvalidOperationException("Serie incompleta: " + winsA + "-" + winsB);
        real.Winner = winsA == need ? real.A : real.B;
        Apply(ev, real, c.MyTeam);
        SimulateOpen(ev, c.MyTeam, real.Stage, true);
        if (ev.Champion != null) SimulateOpen(ev, c.MyTeam, null, false); // final jogada: fecha a disputa de 3o
        Close(c, ev, true);
    }

    public static bool EventFinished(CareerState c)
    {
        return Done(CurrentEvent(c));
    }

    public static void FinishEvent(CareerState c)
    {
        EventState ev = CurrentEvent(c);
        while (!Done(ev))
        {
            // Se eu ainda estiver vivo, minhas series tambem sao simuladas (= "simular resto").
            if (Open(ev).Count > 0) SimulateOpen(ev, c.MyTeam, null, false);
            else CreateNextRound(ev);
        }
        Close(c, ev, true);
    }

    public static bool NextEvent(CareerState c)
    {
        FinishEvent(c); // idempotente
        if (c.EventIndex >= EventsPerSeason - 1) return false;
        c.EventIndex++;
        return true;
    }

    public static void NewSeason(CareerState c)
    {
        c.Season++;
        c.RankPoints = new Dictionary<string, double>();
        FillSeason(c);
    }

    public static string[] SeasonSummary(CareerState c)
    {
        List<string> lines = new List<string>();
        lines.Add("Temporada " + c.Season + " - " + TeamName(c.MyTeam));
        int majors = 0;
        List<string> won = new List<string>();
        foreach (EventState ev in c.Events)
        {
            lines.Add(ev.Name + ": " + (ev.Champion == null ? "n\u00e3o disputado" : MyResult(ev, c.MyTeam)));
            if (ev.Champion == c.MyTeam) { won.Add(ev.Name); if (ev.IsMajor) majors++; }
        }
        lines.Add("T\u00edtulos na temporada: " + won.Count + " (Majors: " + majors + ")" + (won.Count > 0 ? " - " + string.Join(", ", won) : ""));
        lines.Add(RankLine(c));
        return lines.ToArray();
    }

    // Ranking estilo HLTV da temporada: todos os times, maior pontuacao primeiro (zerados no fim).
    public static List<KeyValuePair<string, double>> Ranking(CareerState c)
    {
        Dictionary<string, double> pts = c.RankPoints ?? new Dictionary<string, double>();
        return Data.Teams.Select(t => t.Id).Union(pts.Keys)
            .Select(id => new KeyValuePair<string, double>(id, pts.ContainsKey(id) ? pts[id] : 0))
            .OrderByDescending(kv => kv.Value).ThenByDescending(kv => Rating(kv.Key)).ThenBy(kv => kv.Key).ToList();
    }

    // Totais da temporada por jogador (teamId null = todos); Rating = media por mapa.
    public static List<PlayerStat> PlayerTotals(CareerState c, string teamId)
    {
        return Totals(c.Events, teamId);
    }

    public static List<PlayerStat> EventTotals(EventState ev)
    {
        return Totals(new[] { ev }, null);
    }

    // Nivel dos bots da serie (convencao de SeriesState.BotLevel = YaPB + 1).
    // Base: suico 70% facil / 25% medio / 5% dificil, playoffs 40/40/20, final 0/80/20
    // (facil 2, medio 3, dificil 4). Tier 1 = um nivel mais facil, Tier 3 = um mais dificil.
    public static int DrawBotLevel(EventState ev, string stage)
    {
        int r = rng.Next(100);
        int easy, medium;
        if (stage != null && stage.StartsWith("swiss")) { easy = 70; medium = 25; }
        else if (stage == "final") { easy = 0; medium = 80; }
        else { easy = 40; medium = 40; }
        int level = r < easy ? 2 : r < easy + medium ? 3 : 4;
        int tier = ev == null ? 2 : ev.Tier;
        if (tier == 1) level--;
        else if (tier >= 3) level++;
        return Math.Max(1, Math.Min(5, level));
    }

    // ---------------------------------------------------------------- saves (um arquivo por carreira)

    public static List<string> ListSlots()
    {
        Migrate();
        Directory.CreateDirectory(Data.SavesDir);
        return new DirectoryInfo(Data.SavesDir).GetFiles("*.json")
            .Where(f => f.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => Path.GetFileNameWithoutExtension(f.Name)).ToList();
    }

    public static CareerState Load(string slot)
    {
        Migrate();
        string path = SlotPath(Sanitize(slot));
        if (!File.Exists(path)) return null;
        CareerState c = FromJson(File.ReadAllText(path));
        if (c == null) return null;
        if (string.IsNullOrEmpty(c.Slot)) c.Slot = Sanitize(slot);
        if (c.RankPoints == null) c.RankPoints = new Dictionary<string, double>();
        return c;
    }

    public static void Save(CareerState c)
    {
        c.Slot = string.IsNullOrEmpty(c.Slot) ? UniqueSlot("Carreira 1") : Sanitize(c.Slot);
        Directory.CreateDirectory(Data.SavesDir);
        string path = SlotPath(c.Slot);
        // Grava num .tmp e troca, para um crash no meio nao destruir o save anterior.
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, ToJson(c));
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    public static void DeleteSlot(string slot)
    {
        string path = SlotPath(Sanitize(slot));
        if (File.Exists(path)) File.Delete(path);
    }

    static string SlotPath(string slot)
    {
        return Path.Combine(Data.SavesDir, slot + ".json");
    }

    // Nome digitado -> nome de arquivo valido ("Minha: carreira" -> "Minha_ carreira").
    static string Sanitize(string slot)
    {
        char[] bad = Path.GetInvalidFileNameChars();
        string s = new string((slot ?? "").Select(ch => bad.Contains(ch) ? '_' : ch).ToArray()).Trim().TrimEnd('.');
        if (s.Length > 40) s = s.Substring(0, 40).Trim();
        if (Regex.IsMatch(s, "^(con|prn|aux|nul|com\\d|lpt\\d)$", RegexOptions.IgnoreCase)) s = "_" + s;
        return s == "" ? "Carreira" : s;
    }

    static string UniqueSlot(string s)
    {
        string name = s;
        for (int n = 2; Data.SavesDir != null && File.Exists(SlotPath(name)); n++) name = s + " (" + n + ")";
        return name;
    }

    // Save antigo (kontra\save.json, um so) vira o slot "Carreira 1" uma vez; o original fica como .migrado.
    static void Migrate()
    {
        string old = Data.SavePath;
        if (!File.Exists(old)) return;
        CareerState c;
        try { c = FromJson(File.ReadAllText(old)); }
        catch { return; } // corrompido: deixa o arquivo como esta
        if (c != null && c.Events != null)
        {
            c.Slot = UniqueSlot("Carreira 1");
            if (c.RankPoints == null) c.RankPoints = new Dictionary<string, double>();
            for (int i = 0; i < c.Events.Count; i++)
            {
                EventState ev = c.Events[i];
                if (ev.Brand == null) Brand(ev, c.Season, i); // "Campeonato N" / "Otan Major N" -> calendario novo
                if (ev.Placement == null) ev.Placement = new Dictionary<string, int>();
                if (ev.Evps == null) ev.Evps = new List<string>();
                // nivel antigo: 1 facil, 2 medio, 3 dificil -> YaPB + 1
                foreach (SeriesState s in ev.Swiss.Concat(ev.Playoffs)) if (s.BotLevel >= 1 && s.BotLevel <= 3) s.BotLevel++;
                Close(c, ev, false); // eventos ja terminados ganham colocacao e pontos de ranking
            }
            Save(c);
        }
        string bak = old + ".migrado";
        if (File.Exists(bak)) File.Delete(bak);
        File.Move(old, bak);
    }

    // ---------------------------------------------------------------- temporada / evento

    static void FillSeason(CareerState c)
    {
        c.EventIndex = 0;
        c.Events = new List<EventState>();
        for (int i = 0; i < EventsPerSeason; i++)
        {
            EventState ev = CreateEvent(i == 6 || i == 13, c.MyTeam);
            Brand(ev, c.Season, i);
            c.Events.Add(ev);
        }
    }

    static void Brand(EventState ev, int season, int i)
    {
        if (i == 6 || i == 13)
        {
            ev.Name = Majors[(Math.Max(0, season - 1) * 2 + (i == 13 ? 1 : 0)) % Majors.Length];
            ev.Brand = "MAJOR";
        }
        else
        {
            ev.Name = Calendar[i][0];
            ev.Brand = Calendar[i][1];
        }
        ev.Tier = ev.Brand == "THUNDERPICK" || ev.Brand == "RIVALS" ? 1 : ev.Brand == "EWC" || ev.Brand == "MAJOR" ? 3 : 2;
    }

    static EventState CreateEvent(bool isMajor, string me)
    {
        EventState ev = new EventState();
        ev.IsMajor = isMajor;
        ev.Teams.Add(me);
        // Sorteio ponderado pelo rating: os fortes aparecem mais, mas nao sempre.
        List<Team> pool = Data.Teams.Where(t => t.Id != me).ToList();
        int size = isMajor ? 32 : 16;
        while (ev.Teams.Count < size && pool.Count > 0)
        {
            int total = pool.Sum(t => t.Rating + 20);
            int roll = rng.Next(total), k = 0;
            while (roll >= pool[k].Rating + 20) { roll -= pool[k].Rating + 20; k++; }
            ev.Teams.Add(pool[k].Id);
            pool.RemoveAt(k);
        }
        foreach (string t in ev.Teams) ev.Record[t] = new int[] { 0, 0 };
        return ev;
    }

    static List<SeriesState> Open(EventState ev)
    {
        return ev.Swiss.Concat(ev.Playoffs).Where(s => s.Winner == null).ToList();
    }

    // Evento acabou: final jogada e nenhuma serie aberta (a disputa de 3o pode terminar depois da final).
    static bool Done(EventState ev)
    {
        return ev.Champion != null && Open(ev).Count == 0;
    }

    // Simula series abertas (todas, ou so de um stage); skipMine deixa as minhas para a UI.
    static void SimulateOpen(EventState ev, string me, string stage, bool skipMine)
    {
        foreach (SeriesState s in Open(ev))
        {
            if (stage != null && s.Stage != stage) continue;
            if (skipMine && (s.A == me || s.B == me)) continue;
            SimSeries(s, null);
            Apply(ev, s, me);
        }
    }

    static string Loser(SeriesState s)
    {
        return s.Winner == s.A ? s.B : s.A;
    }

    static void Apply(EventState ev, SeriesState s, string me)
    {
        string loser = Loser(s);
        if (s.Stage.StartsWith("swiss"))
        {
            ev.Record[s.Winner][0]++;
            ev.Record[loser][1]++;
        }
        else if (s.Stage == "final") ev.Champion = s.Winner;
        if (s.Stage == "third") { if (s.A == me || s.B == me) ev.MyEliminated = true; } // ganhando ou perdendo, acabou
        else if (loser == me && s.Stage != "sf" && (!s.Stage.StartsWith("swiss") || ev.Record[me][1] >= 3)) ev.MyEliminated = true;
        // perder a semi nao elimina ainda: falta a disputa de 3o lugar
    }

    // Chamado so quando nao ha serie aberta e nao ha campeao.
    static void CreateNextRound(EventState ev)
    {
        List<string> active = ev.Teams.Where(t => ev.Record[t][0] < 3 && ev.Record[t][1] < 3).ToList();
        if (active.Count > 0)
        {
            string stage = "swiss-" + (ev.Swiss.Count == 0 ? 1 : int.Parse(ev.Swiss[ev.Swiss.Count - 1].Stage.Substring(6)) + 1);
            foreach (string[] p in PairSwiss(ev, active)) ev.Swiss.Add(MakeSeries(p[0], p[1], 1, stage));
            return;
        }
        if (ev.Playoffs.Count == 0)
        {
            // Seed: 3-0 > 3-1 > 3-2; empate desempatado pelo rating.
            List<string> seeds = ev.Teams.Where(t => ev.Record[t][0] == 3)
                .OrderBy(t => ev.Record[t][1]).ThenByDescending(t => Rating(t)).ToList();
            int[] order = BracketOrder(seeds.Count);
            for (int i = 0; i < order.Length; i += 2)
                ev.Playoffs.Add(MakeSeries(seeds[order[i] - 1], seeds[order[i + 1] - 1], 3, StageFor(seeds.Count)));
            return;
        }
        string last = ev.Playoffs[ev.Playoffs.Count - 1].Stage;
        List<SeriesState> prev = ev.Playoffs.FindAll(s => s.Stage == last);
        if (last == "sf") ev.Playoffs.Add(MakeSeries(Loser(prev[0]), Loser(prev[1]), 3, "third"));
        for (int i = 0; i < prev.Count; i += 2)
            ev.Playoffs.Add(MakeSeries(prev[i].Winner, prev[i + 1].Winner, 3, StageFor(prev.Count)));
    }

    // Ordem classica de chave (1v8, 4v5, 2v7, 3v6...): vencedores de series vizinhas se cruzam depois.
    static int[] BracketOrder(int n)
    {
        List<int> o = new List<int> { 1, 2 };
        while (o.Count < n)
        {
            int m = o.Count * 2;
            List<int> next = new List<int>();
            foreach (int s in o) { next.Add(s); next.Add(m + 1 - s); }
            o = next;
        }
        return o.ToArray();
    }

    static string StageFor(int teams)
    {
        switch (teams) { case 16: return "r16"; case 8: return "qf"; case 4: return "sf"; default: return "final"; }
    }

    static SeriesState MakeSeries(string a, string b, int bo, string stage)
    {
        SeriesState s = new SeriesState();
        s.A = a; s.B = b; s.Bo = bo; s.Stage = stage;
        return s;
    }

    // ---------------------------------------------------------------- fim do evento: colocacao, MVP, ranking

    // Uma vez por evento terminado (guarda: Placement vazio).
    static void Close(CareerState c, EventState ev, bool history)
    {
        if (!Done(ev) || ev.Placement.Count > 0) return;
        Place(ev);
        PickMvp(ev);
        if (c.RankPoints == null) c.RankPoints = new Dictionary<string, double>();
        foreach (KeyValuePair<string, int> kv in ev.Placement)
        {
            double p = Points(ev, kv.Key, kv.Value);
            if (p <= 0) continue;
            double cur;
            c.RankPoints.TryGetValue(kv.Key, out cur);
            c.RankPoints[kv.Key] = cur + p;
        }
        if (!history) return;
        c.History.Add("T" + c.Season + " " + ev.Name + ": campe\u00e3o " + TeamName(ev.Champion)
            + (ev.Mvp != null ? " | MVP: " + ev.Mvp : "") + " | meu time: " + MyResult(ev, c.MyTeam));
        if (c.EventIndex == EventsPerSeason - 1 && ev == CurrentEvent(c)) c.History.Add("T" + c.Season + " " + RankLine(c));
    }

    // 1 campeao, 2 vice, 3/4 pela disputa de 3o, depois por fase de eliminacao (QF, R16) e por fim
    // os eliminados no suico pela campanha. Empates dentro de uma fase: campanha no suico, depois rating.
    static void Place(EventState ev)
    {
        List<List<string>> groups = new List<List<string>>();
        groups.Add(new List<string> { ev.Champion });
        SeriesState fin = ev.Playoffs.LastOrDefault(s => s.Stage == "final");
        if (fin != null) groups.Add(new List<string> { Loser(fin) });
        SeriesState third = ev.Playoffs.FirstOrDefault(s => s.Stage == "third" && s.Winner != null);
        if (third != null) { groups.Add(new List<string> { third.Winner }); groups.Add(new List<string> { Loser(third) }); }
        foreach (string st in new[] { "sf", "qf", "r16" }) // "sf" so conta em saves antigos sem disputa de 3o
            groups.Add(ev.Playoffs.Where(s => s.Stage == st && s.Winner != null).Select(Loser).ToList());
        groups.Add(ev.Teams.ToList());
        int place = 1;
        foreach (List<string> g in groups)
            foreach (string t in g.Where(x => x != null && !ev.Placement.ContainsKey(x)).OrderByDescending(x => ev.Record[x][0])
                .ThenBy(x => ev.Record[x][1]).ThenByDescending(x => Rating(x)).ToList())
                ev.Placement[t] = place++;
    }

    // Pontos de ranking: base pelo peso do evento x fator da colocacao.
    // Major 1000 > EWC 700 > PGL/IEM/BLAST 400 > Thunderpick/Rivals 200.
    static double Points(EventState ev, string team, int place)
    {
        double basePts = ev.IsMajor ? 1000 : ev.Tier >= 3 ? 700 : ev.Tier == 2 ? 400 : 200;
        int[] rec;
        double f;
        if (ev.Record.TryGetValue(team, out rec) && rec[1] >= 3) f = 0.02 * rec[0]; // caiu no suico
        else if (place == 1) f = 1.0;
        else if (place == 2) f = 0.6;
        else if (place == 3) f = 0.45;
        else if (place == 4) f = 0.4;
        else if (place <= 8) f = 0.25;
        else f = 0.12;
        return basePts * f;
    }

    // MVP: melhor rating entre quem jogou pelo menos metade dos mapas do mais ativo, de preferencia
    // do campeao ou do vice (estilo HLTV). EVPs: os proximos 5 a 7 melhores.
    static void PickMvp(EventState ev)
    {
        List<PlayerStat> tot = EventTotals(ev);
        if (tot.Count == 0) return;
        int most = tot.Max(p => p.Maps);
        List<PlayerStat> ok = tot.Where(p => p.Maps * 2 >= most).ToList();
        SeriesState fin = ev.Playoffs.LastOrDefault(s => s.Stage == "final");
        string runner = fin == null ? null : Loser(fin);
        List<PlayerStat> top = ok.Where(p => p.Team == ev.Champion || p.Team == runner).ToList();
        PlayerStat mvp = (top.Count > 0 ? top : ok)[0];
        ev.Mvp = mvp.Nick;
        ev.Evps = ok.Where(p => p != mvp).Take(rng.Next(5, 8)).Select(p => p.Nick).ToList();
    }

    static List<PlayerStat> Totals(IEnumerable<EventState> evs, string teamId)
    {
        return evs.SelectMany(e => e.Swiss.Concat(e.Playoffs)).SelectMany(s => s.Maps)
            .SelectMany(m => m.Stats ?? new List<PlayerStat>())
            .Where(p => p != null && (teamId == null || p.Team == teamId))
            .GroupBy(p => p.Team + "|" + p.Nick)
            .Select(g =>
            {
                int maps = g.Sum(p => Math.Max(1, p.Maps));
                return new PlayerStat {
                    Nick = g.First().Nick, Team = g.First().Team, Kills = g.Sum(p => p.Kills), Deaths = g.Sum(p => p.Deaths),
                    Maps = maps, Rating = Math.Round(g.Sum(p => p.Rating * Math.Max(1, p.Maps)) / maps, 2)
                };
            })
            .OrderByDescending(p => p.Rating).ThenByDescending(p => p.Kills).ToList();
    }

    // ---------------------------------------------------------------- pareamento suico

    static List<string[]> PairSwiss(EventState ev, List<string> active)
    {
        HashSet<string> played = new HashSet<string>(ev.Swiss.Select(s => Key(s.A, s.B)));
        // Embaralha e ordena por campanha (mais vitorias, menos derrotas): grupos ficam contiguos.
        List<string> sorted = active.OrderBy(t => rng.Next()).ToList()
            .OrderByDescending(t => ev.Record[t][0]).ThenBy(t => ev.Record[t][1]).ToList();
        List<string[]> pairs = new List<string[]>();
        foreach (var g in sorted.GroupBy(t => ev.Record[t][0] * 10 + ev.Record[t][1]))
        {
            List<string[]> gp = new List<string[]>();
            List<string> group = g.ToList();
            if (!Match(group, new bool[group.Count], played, gp)) { pairs = null; break; }
            pairs.AddRange(gp);
        }
        if (pairs != null) return pairs;
        // Reparo: grupo sem pareamento valido -> mistura com campanhas vizinhas (lista ja ordenada).
        pairs = new List<string[]>();
        if (Match(sorted, new bool[sorted.Count], played, pairs)) return pairs;
        // shortcut: aceita revanche se nem isso fecha; nunca aconteceu nos testes (grupos sempre pares).
        pairs = new List<string[]>();
        Match(sorted, new bool[sorted.Count], new HashSet<string>(), pairs);
        return pairs;
    }

    // Backtracking: primeiro livre contra o proximo livre sem revanche.
    static bool Match(List<string> t, bool[] used, HashSet<string> played, List<string[]> pairs)
    {
        int i = Array.IndexOf(used, false);
        if (i < 0) return true;
        used[i] = true;
        for (int j = i + 1; j < t.Count; j++)
        {
            if (used[j] || played.Contains(Key(t[i], t[j]))) continue;
            used[j] = true;
            pairs.Add(new string[] { t[i], t[j] });
            if (Match(t, used, played, pairs)) return true;
            used[j] = false;
            pairs.RemoveAt(pairs.Count - 1);
        }
        used[i] = false;
        return false;
    }

    static string Key(string a, string b)
    {
        return string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
    }

    // ---------------------------------------------------------------- simulacao

    // Preenche Maps e Winner. forced != null: esse time vence todos os mapas (usado no SelfTest).
    static void SimSeries(SeriesState s, string forced)
    {
        int need = s.Bo / 2 + 1, winsA = 0, winsB = 0;
        double pA = 1.0 / (1.0 + Math.Exp(-(Rating(s.A) - Rating(s.B)) / 12.0));
        List<string> pool = Data.Maps.Select(m => m.File).Where(f => !s.Maps.Any(g => g.Map == f)).ToList();
        while (winsA < need && winsB < need)
        {
            if (pool.Count == 0) pool = Data.Maps.Select(m => m.File).ToList(); // so se houver menos mapas que jogos
            MapGame g = new MapGame();
            int k = rng.Next(pool.Count);
            g.Map = pool[k];
            pool.RemoveAt(k);
            int n = s.Maps.Count;
            g.PickedBy = s.Bo == 1 || n == 2 ? "decider" : (n == 0 ? s.A : s.B);
            bool aWins = forced != null ? forced == s.A : rng.NextDouble() < pA;
            int win = rng.Next(35, 71), lose = rng.Next(win / 3, win);
            g.ScoreA = aWins ? win : lose;
            g.ScoreB = aWins ? lose : win;
            g.Winner = aWins ? s.A : s.B;
            SimStats(g, s.A, s.B);
            s.Maps.Add(g);
            if (aWins) winsA++; else winsB++;
        }
        s.Winner = winsA == need ? s.A : s.B;
    }

    // TDM de 4 minutos: as kills do time = placar do time, as mortes = placar do adversario,
    // divididas entre os 5 jogadores pelo Skill (com sorte no meio).
    static void SimStats(MapGame g, string a, string b)
    {
        g.Stats = new List<PlayerStat>();
        AddTeamStats(g, a, g.ScoreA, g.ScoreB);
        AddTeamStats(g, b, g.ScoreB, g.ScoreA);
        FillRatings(g);
    }

    static void AddTeamStats(MapGame g, string team, int kills, int deaths)
    {
        Team t = Data.Find(team);
        if (t == null || t.Players == null || t.Players.Count == 0) return; // time sem elenco: sem estatistica
        List<Player> ps = t.Players.Take(5).ToList();
        int[] k = Split(kills, ps.Select(p => p.Skill * (0.6 + rng.NextDouble() * 0.8)).ToArray());
        int[] d = Split(deaths, ps.Select(p => (2.2 - p.Skill) * (0.7 + rng.NextDouble() * 0.6)).ToArray());
        for (int i = 0; i < ps.Count; i++)
            g.Stats.Add(new PlayerStat { Nick = ps[i].Nick, Team = team, Kills = k[i], Deaths = d[i], Maps = 1 });
    }

    // Divide total proporcional aos pesos; a sobra do arredondamento vai um a um do primeiro em diante.
    static int[] Split(int total, double[] w)
    {
        double sum = w.Sum();
        int[] r = new int[w.Length];
        int left = total;
        for (int i = 0; i < w.Length; i++) { r[i] = (int)(total * w[i] / sum); left -= r[i]; }
        for (int i = 0; left > 0; i = (i + 1) % w.Length, left--) r[i]++;
        return r;
    }

    // Rating (estilo HLTV, simplificado): 0.30 + 0.35 * KD + 0.35 * participacao
    //   KD = kills / mortes (limitado a 3), participacao = kills / media de kills por jogador no mapa.
    //   Jogador medio (KD 1, participacao 1) = 1.00; faixa tipica 0.6..1.8.
    static double RatingOf(int kills, int deaths, double avgKills)
    {
        double kd = Math.Min(3.0, kills / (double)Math.Max(deaths, 1));
        double share = avgKills > 0 ? kills / avgKills : 1.0;
        return Math.Round(0.30 + 0.35 * kd + 0.35 * share, 2);
    }

    // Calcula o Rating de quem veio com 0 (ex.: estatistica do jogo real).
    static void FillRatings(MapGame m)
    {
        List<PlayerStat> st = m.Stats.Where(p => p != null).ToList();
        if (st.Count == 0) return;
        double avg = st.Sum(p => p.Kills) / (double)st.Count;
        foreach (PlayerStat p in st)
        {
            if (p.Maps <= 0) p.Maps = 1;
            if (p.Rating == 0) p.Rating = RatingOf(p.Kills, p.Deaths, avg);
        }
    }

    static int Rating(string id)
    {
        Team t = Data.Find(id);
        return t == null ? 50 : t.Rating;
    }

    static string TeamName(string id)
    {
        Team t = Data.Find(id);
        return t == null ? id : t.Name;
    }

    static string RankLine(CareerState c)
    {
        List<KeyValuePair<string, double>> rank = Ranking(c);
        int i = rank.FindIndex(kv => kv.Key == c.MyTeam);
        double pts = i < 0 ? 0 : rank[i].Value;
        return "Ranking HLTV: #" + (i + 1) + " de " + rank.Count + " - " + TeamName(c.MyTeam) + " (" + Math.Round(pts) + " pts)";
    }

    static string MyResult(EventState ev, string me)
    {
        if (ev.Champion == me) return "CAMPE\u00c3O";
        SeriesState third = ev.Playoffs.FirstOrDefault(s => s.Stage == "third" && s.Winner != null && (s.A == me || s.B == me));
        if (third != null) return third.Winner == me ? "3\u00ba lugar" : "4\u00ba lugar";
        SeriesState lost = ev.Playoffs.LastOrDefault(s => (s.A == me || s.B == me) && s.Winner != null && s.Winner != me);
        if (lost != null)
        {
            switch (lost.Stage)
            {
                case "final": return "vice-campe\u00e3o";
                case "sf": return "semifinal";
                case "qf": return "quartas de final";
                default: return "oitavas de final";
            }
        }
        int[] r = ev.Record[me];
        return "eliminado no su\u00ed\u00e7o (" + r[0] + "-" + r[1] + ")";
    }

    // ---------------------------------------------------------------- JSON

    static string ToJson(CareerState c)
    {
        JavaScriptSerializer js = new JavaScriptSerializer();
        js.MaxJsonLength = int.MaxValue;
        return js.Serialize(c);
    }

    static CareerState FromJson(string json)
    {
        JavaScriptSerializer js = new JavaScriptSerializer();
        js.MaxJsonLength = int.MaxValue;
        return js.Deserialize<CareerState>(json);
    }

    // ---------------------------------------------------------------- SelfTest

    // Retorna o numero de falhas. Usa sementes fixas e nao toca no save real (slots num diretorio temporario).
    public static int SelfTest()
    {
        Random saved = rng;
        List<string> fails = new List<string>();
        // sorteio de nivel: 20000 series por fase e tier, cada % dentro de 2 pontos do pedido
        rng = new Random(42);
        foreach (var exp in new[] { new { St = "swiss-1", P = new[] { 70, 25, 5 } }, new { St = "qf", P = new[] { 40, 40, 20 } },
                                    new { St = "third", P = new[] { 40, 40, 20 } }, new { St = "final", P = new[] { 0, 80, 20 } } })
        {
            for (int tier = 1; tier <= 3; tier++)
            {
                EventState fake = new EventState();
                fake.Tier = tier;
                int shift = tier == 1 ? -1 : tier == 3 ? 1 : 0;
                double[] want = new double[6];
                for (int b = 0; b < 3; b++) want[2 + b + shift] = exp.P[b]; // facil 2, medio 3, dificil 4
                int[] n = new int[6];
                for (int i = 0; i < 20000; i++) n[DrawBotLevel(fake, exp.St)]++;
                for (int l = 0; l <= 5; l++)
                    if (Math.Abs(n[l] * 100.0 / 20000 - want[l]) > 2) fails.Add("nivel dos bots fora do pedido em " + exp.St + " tier " + tier + " nivel " + l);
            }
        }
        foreach (string[] want in new[] { new[] { "furia", "KSCERATO", "molodoy" }, new[] { "falcons", "NiKo", "m0NESY" } })
        {
            Team t = Data.Find(want[0]);
            if (t != null && (t.Players.Count != 5 || !t.Players.Any(p => p.Nick == want[1]) || !t.Players.Any(p => p.Nick == want[2]) || t.Country == null))
                fails.Add("elenco padrao de " + want[0]);
        }
        try
        {
            List<Team> byRating = Data.Teams.OrderBy(t => t.Rating).ToList();
            string weak = byRating[0].Id, strong = byRating[byRating.Count - 1].Id;
            int eliminations = 0, thirdsPlayed = 0;
            // mode 0 = minhas series simuladas, 1 = sempre perco, 2 = sempre ganho, 3 = perco so a semi (vou ao 3o lugar)
            for (int seed = 1; seed <= 6; seed++)
            {
                for (int mode = 0; mode < 4; mode++)
                {
                    rng = new Random(seed * 7 + mode);
                    string me = mode == 1 ? strong : weak;
                    CareerState c = NewCareer(me, "teste");
                    CheckSeason(c, fails);
                    int guard = 0;
                    double lastSum = 0;
                    do
                    {
                        SeriesState s;
                        while ((s = NextMySeries(c)) != null)
                        {
                            if (s.A != me || s.Maps.Count != 0 || s.Winner != null) fails.Add("NextMySeries invalida");
                            if (s.Stage == "third") thirdsPlayed++;
                            SimSeries(s, mode == 0 ? null : (mode == 1 || (mode == 3 && s.Stage == "sf") ? s.B : s.A));
                            s.Winner = null;
                            if (seed == 1 && mode == 0) // copia via JSON: simula a UI devolvendo outro objeto, sem Rating
                            {
                                s = new JavaScriptSerializer().Deserialize<SeriesState>(new JavaScriptSerializer().Serialize(s));
                                foreach (MapGame m in s.Maps) foreach (PlayerStat p in m.Stats) p.Rating = 0;
                            }
                            ReportMySeries(c, s);
                            if (s.Maps.Any(m => m.Stats.Count == 0 || m.Stats.Any(p => p.Rating <= 0))) fails.Add("ReportMySeries nao calculou o Rating");
                        }
                        EventState ev = CurrentEvent(c);
                        if (ev.MyEliminated) eliminations++;
                        if (mode == 2 && !EventFinished(c)) fails.Add("ganhando tudo o evento deveria acabar");
                        FinishEvent(c);
                        CheckEvent(ev, me, fails);
                        if (mode == 1 && !(ev.MyEliminated && ev.Record[me][1] == 3)) fails.Add("perdendo tudo deveria cair no suico");
                        if (mode == 2 && ev.Champion != me) fails.Add("ganhando tudo deveria ser campeao");
                        if (mode == 3 && (ev.Placement[me] != 3 || MyResult(ev, me) != "3\u00ba lugar")) fails.Add("perdendo so a semi deveria ficar em 3o");
                        double sum = c.RankPoints.Values.Sum();
                        if (sum <= lastSum) fails.Add("ranking nao cresceu depois de " + ev.Name);
                        lastSum = sum;
                        if (seed == 2 && c.EventIndex == 3)
                        {
                            CareerState back = FromJson(ToJson(c));
                            // Compara a arvore e nao o texto: o JavaScriptSerializer pode mudar a ordem
                            // dos campos entre chamadas no mesmo processo (cache de reflexao).
                            if (!SameJson(c, back)) fails.Add("save/load nao preserva o estado");
                        }
                    } while (NextEvent(c) && ++guard < 100);
                    if (c.History.Count != EventsPerSeason + 1) fails.Add("History deveria ter 15 linhas: " + c.History.Count);
                    if (!c.History[EventsPerSeason].Contains("Ranking HLTV: #")) fails.Add("History sem ranking final");
                    string[] sum1 = SeasonSummary(c);
                    if (sum1.Length != EventsPerSeason + 3) fails.Add("SeasonSummary tamanho");
                    if (mode == 2 && !sum1[EventsPerSeason + 1].Contains("14")) fails.Add("SeasonSummary titulos");
                    List<KeyValuePair<string, double>> rank = Ranking(c);
                    if (rank.Count != Data.Teams.Count || rank.Zip(rank.Skip(1), (x, y) => x.Value >= y.Value).Contains(false)) fails.Add("Ranking ordem/tamanho");
                    if (mode == 2 && rank[0].Key != me) fails.Add("campeao de tudo deveria ser #1 no ranking");
                    List<PlayerStat> mine = PlayerTotals(c, me);
                    if (mine.Count != 5 || mine.Any(p => p.Team != me || p.Maps <= 0) || PlayerTotals(c, null).Count <= mine.Count) fails.Add("PlayerTotals");
                    NewSeason(c);
                    if (c.Season != 2 || c.EventIndex != 0) fails.Add("NewSeason");
                    if (c.RankPoints.Count != 0 || Ranking(c).Any(kv => kv.Value != 0)) fails.Add("NewSeason deveria zerar o ranking");
                    if (c.Events[6].Name == "PGL Major Copenhagen") fails.Add("Major deveria mudar de nome na temporada 2");
                    CheckSeason(c, fails);
                }
            }
            if (eliminations == 0) fails.Add("nenhuma eliminacao testada");
            if (thirdsPlayed == 0) fails.Add("nenhuma disputa de 3o jogada pelo meu time");
            TestSlots(fails);
        }
        catch (Exception e) { fails.Add("excecao: " + e); }
        finally { rng = saved; }
        foreach (string f in fails) Console.WriteLine("FALHA: " + f);
        return fails.Count;
    }

    static bool SameJson(CareerState a, CareerState b)
    {
        JavaScriptSerializer js = new JavaScriptSerializer();
        js.MaxJsonLength = int.MaxValue;
        return SameTree(js.DeserializeObject(ToJson(a)), js.DeserializeObject(ToJson(b)));
    }

    // Slots e migracao num diretorio temporario (Data.KontraDir/SavesDir trocados e restaurados).
    static void TestSlots(List<string> fails)
    {
        string oldKontra = Data.KontraDir, oldSaves = Data.SavesDir;
        string tmp = Path.Combine(Path.GetTempPath(), "kontra-teste-" + Guid.NewGuid().ToString("N"));
        try
        {
            Data.KontraDir = tmp;
            Data.SavesDir = Path.Combine(tmp, "saves");
            Directory.CreateDirectory(Data.SavesDir);
            string team = Data.Teams[0].Id;

            // save.json antigo: nomes velhos, sem Slot/Brand/Tier/Placement/Mvp/Evps/RankPoints, nivel 1..3
            rng = new Random(5);
            CareerState old = NewCareer(team, "x");
            FinishEvent(old);
            old.Events[1].Swiss.Add(MakeSeries(team, old.Events[1].Teams[1], 1, "swiss-1"));
            old.Events[1].Swiss[0].BotLevel = 1;
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> raw = (Dictionary<string, object>)js.DeserializeObject(ToJson(old));
            raw.Remove("Slot"); raw.Remove("RankPoints");
            int idx = 0;
            foreach (Dictionary<string, object> ev in (object[])raw["Events"])
            {
                foreach (string k in new[] { "Brand", "Tier", "Placement", "Mvp", "Evps" }) ev.Remove(k);
                ev["Name"] = idx == 6 || idx == 13 ? "Otan Major " + (idx == 6 ? 1 : 2) : "Campeonato " + (idx < 6 ? idx + 1 : idx);
                idx++;
            }
            File.WriteAllText(Data.SavePath, js.Serialize(raw));
            List<string> slots = ListSlots();
            if (slots.Count != 1 || slots[0] != "Carreira 1" || File.Exists(Data.SavePath) || !File.Exists(Data.SavePath + ".migrado"))
                fails.Add("migracao do save.json antigo: " + string.Join(",", slots));
            CareerState m = Load("Carreira 1");
            if (m == null || m.Slot != "Carreira 1" || m.Events[6].Brand != "MAJOR" || m.Events[6].Tier != 3 || m.Events[0].Name != Calendar[0][0]
                || m.Events[1].Tier != 1 || m.Events[0].Placement.Count != 16 || m.Events[0].Mvp == null || m.Events[1].Swiss[0].BotLevel != 2
                || m.RankPoints.Values.Sum() <= 0)
                fails.Add("migracao: campos novos");
            if (ListSlots().Count != 1) fails.Add("migracao deveria acontecer uma vez so");

            CareerState a = NewCareer(team, "Teste: 1/2");
            Save(a);
            CareerState b = NewCareer(team, "Teste: 1/2");
            Save(b);
            if (a.Slot != "Teste_ 1_2" || b.Slot != "Teste_ 1_2 (2)") fails.Add("nome do slot: " + a.Slot + " / " + b.Slot);
            File.SetLastWriteTimeUtc(SlotPath("Carreira 1"), DateTime.UtcNow.AddMinutes(-2));
            File.SetLastWriteTimeUtc(SlotPath(a.Slot), DateTime.UtcNow.AddMinutes(-1));
            slots = ListSlots();
            if (string.Join("|", slots) != b.Slot + "|" + a.Slot + "|Carreira 1") fails.Add("ListSlots ordem: " + string.Join("|", slots));
            CareerState back = Load(a.Slot);
            if (back == null || !SameJson(a, back)) fails.Add("slot save/load nao preserva o estado");
            DeleteSlot(b.Slot);
            if (ListSlots().Count != 2 || Load(b.Slot) != null) fails.Add("DeleteSlot");
            if (Load("nao existe") != null) fails.Add("Load de slot inexistente deveria ser null");
            if (Sanitize("con") != "_con" || Sanitize("  ") != "Carreira") fails.Add("Sanitize");
        }
        finally
        {
            Data.KontraDir = oldKontra;
            Data.SavesDir = oldSaves;
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    static bool SameTree(object a, object b)
    {
        IDictionary<string, object> da = a as IDictionary<string, object>, db = b as IDictionary<string, object>;
        if (da != null) return db != null && da.Count == db.Count && da.All(kv => db.ContainsKey(kv.Key) && SameTree(kv.Value, db[kv.Key]));
        System.Collections.IList la = a as System.Collections.IList, lb = b as System.Collections.IList;
        if (la == null) return Equals(a, b);
        if (lb == null || la.Count != lb.Count) return false;
        for (int i = 0; i < la.Count; i++) if (!SameTree(la[i], lb[i])) return false;
        return true;
    }

    static void CheckSeason(CareerState c, List<string> fails)
    {
        if (c.Events.Count != EventsPerSeason) fails.Add("temporada sem 14 eventos");
        for (int i = 0; i < c.Events.Count; i++)
        {
            EventState ev = c.Events[i];
            bool major = i == 6 || i == 13;
            if (ev.IsMajor != major || ev.Teams.Count != (major ? 32 : 16)) fails.Add("evento " + i + " tamanho/tipo errado");
            if (!ev.Teams.Contains(c.MyTeam) || ev.Teams.Distinct().Count() != ev.Teams.Count) fails.Add("evento " + i + " participantes");
            if (major != (ev.Brand == "MAJOR") || (major && !ev.Name.Contains("Major")) || ev.Brand == null || ev.Name == null) fails.Add("evento " + i + " marca/nome");
            int tier = ev.Brand == "THUNDERPICK" || ev.Brand == "RIVALS" ? 1 : ev.Brand == "EWC" || ev.Brand == "MAJOR" ? 3 : 2;
            if (ev.Tier != tier) fails.Add("evento " + i + " tier");
        }
        if (c.Events.Select(e => e.Name).Distinct().Count() != EventsPerSeason) fails.Add("nomes dos eventos repetidos");
        if (c.Events[0].Name != "IEM Katowice" || c.Events[7].Brand != "EWC") fails.Add("calendario");
    }

    static void CheckEvent(EventState ev, string me, List<string> fails)
    {
        string tag = ev.Name + ": ";
        // Reexecuta o suico rodada a rodada conferindo campanha igual e ausencia de revanche.
        Dictionary<string, int[]> rec = ev.Teams.ToDictionary(t => t, t => new int[] { 0, 0 });
        HashSet<string> played = new HashSet<string>();
        foreach (var round in ev.Swiss.GroupBy(s => s.Stage))
        {
            int r = int.Parse(round.Key.Substring(6));
            if (r > 5) fails.Add(tag + "mais de 5 rodadas");
            List<string[]> results = new List<string[]>();
            HashSet<string> inRound = new HashSet<string>();
            foreach (SeriesState s in round)
            {
                if (rec[s.A][0] != rec[s.B][0] || rec[s.A][1] != rec[s.B][1]) fails.Add(tag + "pareou campanhas diferentes");
                if (!played.Add(Key(s.A, s.B))) fails.Add(tag + "revanche no suico");
                if (!inRound.Add(s.A) || !inRound.Add(s.B)) fails.Add(tag + "time duas vezes na rodada");
                if (s.Bo != 1 || s.Maps.Count != 1) fails.Add(tag + "suico deveria ser Bo1");
                results.Add(new string[] { s.Winner, s.Winner == s.A ? s.B : s.A });
            }
            foreach (string[] wl in results) { rec[wl[0]][0]++; rec[wl[1]][1]++; }
        }
        int qualified = 0;
        foreach (string t in ev.Teams)
        {
            int[] x = ev.Record[t];
            if (!((x[0] == 3 && x[1] < 3) || (x[1] == 3 && x[0] < 3))) fails.Add(tag + "campanha final invalida " + t);
            if (x[0] != rec[t][0] || x[1] != rec[t][1]) fails.Add(tag + "Record diverge das series");
            if (x[0] == 3) qualified++;
        }
        int n = ev.IsMajor ? 16 : 8;
        if (qualified != n) fails.Add(tag + "classificados " + qualified);
        List<string> stages = new List<string>();
        for (int q = n; q >= 2; q /= 2) stages.Add(StageFor(q));
        stages.Insert(stages.Count - 1, "third");
        int k = 0;
        foreach (string st in stages)
        {
            int want = st == "third" ? 1 : n / 2;
            int count = ev.Playoffs.Count(s => s.Stage == st);
            if (count != want) fails.Add(tag + st + " com " + count + " series");
            for (int i = 0; i < count && k < ev.Playoffs.Count; i++, k++)
                if (ev.Playoffs[k].Stage != st) fails.Add(tag + "ordem dos playoffs");
            if (st != "third") n /= 2;
        }
        foreach (SeriesState s in ev.Playoffs)
        {
            int wa = s.Maps.Count(m => m.Winner == s.A), wb = s.Maps.Count(m => m.Winner == s.B);
            if (s.Bo != 3 || Math.Max(wa, wb) != 2 || Math.Min(wa, wb) > 1 || wa + wb != s.Maps.Count) fails.Add(tag + "Bo3 invalida");
            if (s.Maps.Select(m => m.Map).Distinct().Count() != s.Maps.Count) fails.Add(tag + "mapa repetido na serie");
            if (s.Winner != (wa == 2 ? s.A : s.B)) fails.Add(tag + "vencedor da serie");
        }
        SeriesState f = ev.Playoffs.LastOrDefault();
        if (f == null || f.Stage != "final" || ev.Champion != f.Winner) fails.Add(tag + "campeao");
        bool iLost = ev.Record[me][1] == 3 || ev.Playoffs.Any(s => (s.A == me || s.B == me) && s.Winner != me);
        if (iLost != ev.MyEliminated) fails.Add(tag + "MyEliminated incoerente");

        // disputa de 3o entre os perdedores das semis; colocacao 1..N sem buraco
        SeriesState third = ev.Playoffs.FirstOrDefault(s => s.Stage == "third");
        List<string> sfLosers = ev.Playoffs.Where(s => s.Stage == "sf").Select(Loser).OrderBy(x => x).ToList();
        if (third == null || !new[] { third.A, third.B }.OrderBy(x => x).SequenceEqual(sfLosers)) fails.Add(tag + "disputa de 3o com os times errados");
        if (!ev.Placement.Values.OrderBy(x => x).SequenceEqual(Enumerable.Range(1, ev.Teams.Count)) || !ev.Teams.All(ev.Placement.ContainsKey))
            fails.Add(tag + "colocacao nao e permutacao 1..N");
        else if (ev.Placement[ev.Champion] != 1 || ev.Placement[Loser(f)] != 2 || (third != null && (ev.Placement[third.Winner] != 3 || ev.Placement[Loser(third)] != 4)))
            fails.Add(tag + "colocacao do topo");
        if (ev.Mvp == null || ev.Evps.Count < 5 || ev.Evps.Count > 7 || ev.Evps.Contains(ev.Mvp)) fails.Add(tag + "MVP/EVPs");
        foreach (MapGame m in ev.Swiss.Concat(ev.Playoffs).SelectMany(s => s.Maps))
        {
            if (m.Stats.Count != 10) { fails.Add(tag + "mapa sem os 10 jogadores"); break; }
            SeriesState s = ev.Swiss.Concat(ev.Playoffs).First(x => x.Maps.Contains(m));
            if (m.Stats.Where(p => p.Team == s.A).Sum(p => p.Kills) != m.ScoreA || m.Stats.Where(p => p.Team == s.A).Sum(p => p.Deaths) != m.ScoreB)
            { fails.Add(tag + "kills do time diferente do placar"); break; }
        }
    }
}
