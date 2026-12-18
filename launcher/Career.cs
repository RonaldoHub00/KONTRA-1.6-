// KONTRA 1.6 - motor da carreira (temporadas, suico, playoffs, simulacao, save).
// So logica: a UI joga as minhas series e devolve via ReportMySeries.
// C# 5 (csc do .NET Framework 4). Textos com acento usam \u para nao depender do codepage do csc.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public static class CareerEngine
{
    const int EventsPerSeason = 14;
    static Random rng = new Random();

    // ---------------------------------------------------------------- API publica

    public static CareerState NewCareer(string myTeamId)
    {
        CareerState c = new CareerState();
        c.MyTeam = myTeamId;
        c.Season = 1;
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
            if (ev.Champion != null || ev.MyEliminated) return null;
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
        }
        if (winsA != need && winsB != need) throw new InvalidOperationException("Serie incompleta: " + winsA + "-" + winsB);
        real.Winner = winsA == need ? real.A : real.B;
        Apply(ev, real, c.MyTeam);
        SimulateOpen(ev, c.MyTeam, real.Stage, true);
    }

    public static bool EventFinished(CareerState c)
    {
        return CurrentEvent(c).Champion != null;
    }

    public static void FinishEvent(CareerState c)
    {
        EventState ev = CurrentEvent(c);
        while (ev.Champion == null)
        {
            // Se eu ainda estiver vivo, minhas series tambem sao simuladas (= "simular resto").
            if (Open(ev).Count > 0) SimulateOpen(ev, c.MyTeam, null, false);
            else CreateNextRound(ev);
        }
        string line = "T" + c.Season + " " + ev.Name + ": campe\u00e3o " + TeamName(ev.Champion) + " | meu time: " + MyResult(ev, c.MyTeam);
        if (c.History.Count == 0 || c.History[c.History.Count - 1] != line) c.History.Add(line);
    }

    public static bool NextEvent(CareerState c)
    {
        if (!EventFinished(c)) FinishEvent(c);
        if (c.EventIndex >= EventsPerSeason - 1) return false;
        c.EventIndex++;
        return true;
    }

    public static void NewSeason(CareerState c)
    {
        c.Season++;
        FillSeason(c);
    }

    public static string[] SeasonSummary(CareerState c)
    {
        List<string> lines = new List<string>();
        lines.Add("Temporada " + c.Season + " - " + TeamName(c.MyTeam));
        int titles = 0, majors = 0;
        foreach (EventState ev in c.Events)
        {
            lines.Add(ev.Name + ": " + (ev.Champion == null ? "n\u00e3o disputado" : MyResult(ev, c.MyTeam)));
            if (ev.Champion == c.MyTeam) { titles++; if (ev.IsMajor) majors++; }
        }
        lines.Add("T\u00edtulos na temporada: " + titles + " (Majors: " + majors + ")");
        return lines.ToArray();
    }

    public static void Save(CareerState c)
    {
        string path = Data.SavePath;
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        // Grava num .tmp e troca, para um crash no meio nao destruir o save anterior.
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, ToJson(c));
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    public static CareerState Load()
    {
        if (!File.Exists(Data.SavePath)) return null;
        return FromJson(File.ReadAllText(Data.SavePath));
    }

    // ---------------------------------------------------------------- temporada / evento

    static void FillSeason(CareerState c)
    {
        c.EventIndex = 0;
        c.Events = new List<EventState>();
        int regular = 0, major = 0;
        for (int i = 0; i < EventsPerSeason; i++)
        {
            bool isMajor = i == 6 || i == 13;
            string name = isMajor ? "Otan Major " + (++major) : "Campeonato " + (++regular);
            c.Events.Add(CreateEvent(name, isMajor, c.MyTeam));
        }
    }

    static EventState CreateEvent(string name, bool isMajor, string me)
    {
        EventState ev = new EventState();
        ev.Name = name;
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

    static void Apply(EventState ev, SeriesState s, string me)
    {
        string loser = s.Winner == s.A ? s.B : s.A;
        if (s.Stage.StartsWith("swiss"))
        {
            ev.Record[s.Winner][0]++;
            ev.Record[loser][1]++;
        }
        else if (s.Stage == "final") ev.Champion = s.Winner;
        if (loser == me && (!s.Stage.StartsWith("swiss") || ev.Record[me][1] >= 3)) ev.MyEliminated = true;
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
            s.Maps.Add(g);
            if (aWins) winsA++; else winsB++;
        }
        s.Winner = winsA == need ? s.A : s.B;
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

    static string MyResult(EventState ev, string me)
    {
        if (ev.Champion == me) return "CAMPE\u00c3O";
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

    // Retorna o numero de falhas. Usa sementes fixas e nao toca no save real.
    // Nivel dos bots da serie: suico 70% facil / 25% medio / 5% dificil,
    // playoffs 40/40/20, final 80% medio / 20% dificil. 1 facil, 2 medio, 3 dificil.
    public static int DrawBotLevel(string stage)
    {
        int r = rng.Next(100);
        int easy, medium;
        if (stage != null && stage.StartsWith("swiss")) { easy = 70; medium = 25; }
        else if (stage == "final") { easy = 0; medium = 80; }
        else { easy = 40; medium = 40; }
        return r < easy ? 1 : r < easy + medium ? 2 : 3;
    }

    public static int SelfTest()
    {
        Random saved = rng;
        List<string> fails = new List<string>();
        // sorteio de nivel: 20000 series por fase, cada % dentro de 2 pontos do pedido
        rng = new Random(42);
        foreach (var exp in new[] { new { St = "swiss-1", P = new[] { 70, 25, 5 } }, new { St = "qf", P = new[] { 40, 40, 20 } }, new { St = "final", P = new[] { 0, 80, 20 } } })
        {
            int[] n = new int[4];
            for (int i = 0; i < 20000; i++) n[DrawBotLevel(exp.St)]++;
            for (int l = 1; l <= 3; l++)
                if (Math.Abs(n[l] * 100.0 / 20000 - exp.P[l - 1]) > 2) fails.Add("nivel dos bots fora do pedido em " + exp.St);
        }
        try
        {
            List<Team> byRating = Data.Teams.OrderBy(t => t.Rating).ToList();
            string weak = byRating[0].Id, strong = byRating[byRating.Count - 1].Id;
            int eliminations = 0;
            // mode 0 = minhas series simuladas, 1 = sempre perco, 2 = sempre ganho
            for (int seed = 1; seed <= 6; seed++)
            {
                for (int mode = 0; mode < 3; mode++)
                {
                    rng = new Random(seed * 7 + mode);
                    string me = mode == 1 ? strong : weak;
                    CareerState c = NewCareer(me);
                    CheckSeason(c, fails);
                    int guard = 0;
                    do
                    {
                        SeriesState s;
                        while ((s = NextMySeries(c)) != null)
                        {
                            if (s.A != me || s.Maps.Count != 0 || s.Winner != null) fails.Add("NextMySeries invalida");
                            SimSeries(s, mode == 0 ? null : (mode == 1 ? s.B : s.A));
                            s.Winner = null;
                            if (seed == 1 && mode == 0) // copia via JSON: simula a UI devolvendo outro objeto
                                s = new JavaScriptSerializer().Deserialize<SeriesState>(new JavaScriptSerializer().Serialize(s));
                            ReportMySeries(c, s);
                        }
                        EventState ev = CurrentEvent(c);
                        if (ev.MyEliminated) eliminations++;
                        if (mode == 2 && !EventFinished(c)) fails.Add("ganhando tudo o evento deveria acabar");
                        FinishEvent(c);
                        CheckEvent(ev, me, fails);
                        if (mode == 1 && !(ev.MyEliminated && ev.Record[me][1] == 3)) fails.Add("perdendo tudo deveria cair no suico");
                        if (mode == 2 && ev.Champion != me) fails.Add("ganhando tudo deveria ser campeao");
                        if (seed == 2 && c.EventIndex == 3)
                        {
                            CareerState back = FromJson(ToJson(c));
                            // Compara a arvore e nao o texto: o JavaScriptSerializer pode mudar a ordem
                            // dos campos entre chamadas no mesmo processo (cache de reflexao).
                            JavaScriptSerializer js = new JavaScriptSerializer();
                            js.MaxJsonLength = int.MaxValue;
                            if (!SameTree(js.DeserializeObject(ToJson(c)), js.DeserializeObject(ToJson(back)))) fails.Add("save/load nao preserva o estado");
                        }
                    } while (NextEvent(c) && ++guard < 100);
                    if (c.History.Count != EventsPerSeason) fails.Add("History deveria ter 14 linhas: " + c.History.Count);
                    if (SeasonSummary(c).Length != EventsPerSeason + 2) fails.Add("SeasonSummary tamanho");
                    if (mode == 2 && !SeasonSummary(c)[EventsPerSeason + 1].Contains("14")) fails.Add("SeasonSummary titulos");
                    NewSeason(c);
                    if (c.Season != 2 || c.EventIndex != 0) fails.Add("NewSeason");
                    CheckSeason(c, fails);
                }
            }
            if (eliminations == 0) fails.Add("nenhuma eliminacao testada");
        }
        catch (Exception e) { fails.Add("excecao: " + e); }
        finally { rng = saved; }
        foreach (string f in fails) Console.WriteLine("FALHA: " + f);
        return fails.Count;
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
        }
        if (c.Events[6].Name != "Otan Major 1" || c.Events[13].Name != "Otan Major 2" || c.Events[0].Name != "Campeonato 1" || c.Events[12].Name != "Campeonato 12") fails.Add("nomes dos eventos");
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
        string[] stages = ev.IsMajor ? new string[] { "r16", "qf", "sf", "final" } : new string[] { "qf", "sf", "final" };
        int k = 0;
        foreach (string st in stages)
        {
            int count = ev.Playoffs.Count(s => s.Stage == st);
            if (count != n / 2) fails.Add(tag + st + " com " + count + " series");
            for (int i = 0; i < count && k < ev.Playoffs.Count; i++, k++)
                if (ev.Playoffs[k].Stage != st) fails.Add(tag + "ordem dos playoffs");
            n /= 2;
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
    }
}
