// KONTRA 1.6 - telas da carreira: escolha de time, hub, veto, partida, resumo e chave.
// A logica fica no CareerEngine (Career.cs); aqui so desenho e fluxo de telas.
// C# 5 (csc do .NET Framework 4: sem $"", sem ?., sem =>-membros). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

// ---- estilo das telas da carreira (mesma linguagem visual do Loadout) -------
static class CareerKit
{
    public static readonly Random Rng = new Random();
    public static readonly Brush Gold = new SolidColorBrush(Color.FromRgb(232, 186, 74));
    public static readonly Brush Win = new SolidColorBrush(Color.FromRgb(96, 210, 120));
    public static readonly Brush Lose = new SolidColorBrush(Color.FromRgb(230, 90, 80));
    public static readonly Brush CardBg = new SolidColorBrush(Color.FromArgb(215, 22, 22, 22));

    public static Brush Gray(byte v) { return new SolidColorBrush(Color.FromRgb(v, v, v)); }

    // Parede de tijolos + foco de luz + vinheta
    public static void Background(Panel p)
    {
        p.Children.Add(new Rectangle { Fill = Ui.BrickBrush() });
        p.Children.Add(new Rectangle { Fill = Ui.Radial(0.5, 0.45, 0.42, Color.FromArgb(110, 255, 244, 225), Color.FromArgb(0, 255, 244, 225)) });
        p.Children.Add(new Rectangle { Fill = Ui.Radial(0.5, 0.5, 0.75, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(235, 0, 0, 0)) });
    }

    public static FrameworkElement Title(string t, string sub)
    {
        var title = new StackPanel { Margin = new Thickness(36, 22, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new Rectangle { Width = 8, Height = 54, Fill = Brushes.White, Margin = new Thickness(0, 6, 12, 0) });
        row.Children.Add(Ui.Text(t, 64, Brushes.White));
        title.Children.Add(row);
        var s = Ui.Text(sub, 18, Gray(170));
        s.FontStyle = FontStyles.Italic; s.Margin = new Thickness(4, -6, 0, 0);
        title.Children.Add(s);
        return title;
    }

    public static Border Card(UIElement child, Brush accent)
    {
        return new Border { Background = CardBg, BorderBrush = accent ?? Brushes.White, BorderThickness = new Thickness(4, 0, 0, 0), Padding = new Thickness(20, 14, 20, 16), Child = child };
    }

    public static Border Button(string text, bool primary, Action click)
    {
        var b = new Border {
            Padding = new Thickness(22, 9, 22, 9), Margin = new Thickness(0, 0, 12, 0), Cursor = Cursors.Hand,
            Background = primary ? Brushes.White : CardBg, BorderBrush = Brushes.White, BorderThickness = new Thickness(primary ? 0 : 4, 0, 0, 0),
            Child = Ui.Text(text.ToUpper(), 24, primary ? Brushes.Black : Brushes.White)
        };
        b.MouseEnter += (s, e) => b.Opacity = 0.8;
        b.MouseLeave += (s, e) => b.Opacity = 1;
        b.MouseLeftButtonUp += (s, e) => click();
        return b;
    }

    // Linha de botoes no canto de baixo
    public static StackPanel Buttons(params Border[] bs)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(40, 0, 0, 34) };
        foreach (var b in bs) row.Children.Add(b);
        return row;
    }

    public static TextBlock Center(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; return t; }

    // Logo colorido do time; sem PNG vira uma caixa com as iniciais
    public static FrameworkElement Logo(string id, double size)
    {
        var t = id == null ? null : Data.Find(id);
        var src = t == null ? null : Data.Logo(t);
        FrameworkElement e;
        if (src != null) {
            var img = new Image { Source = src, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            e = img;
        } else {
            string s = t == null ? "?" : new string(t.Name.Where(char.IsLetterOrDigit).Take(3).ToArray()).ToUpper();
            var tb = Ui.Text(s, size * 0.36, t == null ? Gray(110) : Brushes.White);
            tb.HorizontalAlignment = HorizontalAlignment.Center; tb.VerticalAlignment = VerticalAlignment.Center;
            e = new Border { Background = Gray(t == null ? (byte)35 : (byte)60), Child = tb };
        }
        e.Width = size; e.Height = size;
        e.VerticalAlignment = VerticalAlignment.Center;
        if (t != null) e.ToolTip = t.Name;
        return e;
    }

    public static string Name(string id)
    {
        var t = id == null ? null : Data.Find(id);
        return t != null ? t.Name : (id ?? "A definir");
    }

    public static string Stage(string st)
    {
        if (st.StartsWith("swiss-")) return "Fase suíça · rodada " + st.Substring(6);
        switch (st) {
            case "r16": return "Oitavas de final";
            case "qf": return "Quartas de final";
            case "sf": return "Semifinal";
            default: return "Final";
        }
    }

    public static string Bo(SeriesState s) { return s.Bo == 3 ? "MD3" : "MD1"; }

    // Mapas vencidos por A e por B
    public static int[] Wins(SeriesState s)
    {
        return new[] { s.Maps.Count(m => m.Winner != null && m.Winner == s.A), s.Maps.Count(m => m.Winner != null && m.Winner == s.B) };
    }

    public static string Picked(SeriesState s, MapGame g, string me)
    {
        if (g.PickedBy == "decider") return s.Bo == 1 ? "Sorteado" : "Decisivo";
        return g.PickedBy == me ? "Sua escolha" : "Escolha de " + Name(g.PickedBy);
    }

    // Um mapa: cartao fixo cujo texto gira (rapido -> devagar) ate parar no sorteado
    public static void Spin(TextBlock target, List<string> cand, Action<string> done)
    {
        string result = cand[Rng.Next(cand.Count)];
        double ms = 45;
        int last = -1;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (s, e) => {
            ms *= 1.13; // ~2,9 s no total
            if (ms > 420) {
                t.Stop();
                target.Text = Data.MapName(result).ToUpper();
                target.Foreground = Brushes.White;
                After(700, () => done(result));
                return;
            }
            int k = Rng.Next(cand.Count);
            if (cand.Count > 1 && k == last) k = (k + 1) % cand.Count;
            last = k;
            target.Text = Data.MapName(cand[k]).ToUpper();
            target.Foreground = Gray(140);
            t.Interval = TimeSpan.FromMilliseconds(ms);
        };
        t.Start();
    }

    public static void After(int ms, Action a)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (s, e) => { t.Stop(); a(); };
        t.Start();
    }
}

// ---- carreira: todas as telas sao desenhadas dentro desta pagina ------------
public class CareerPage : Grid
{
    CareerState c;

    public CareerPage()
    {
        Width = 1280; Height = 720; ClipToBounds = true;
        c = CareerEngine.Load();
        if (c == null) Picker(); else Hub();
    }

    void Screen(params UIElement[] els)
    {
        Children.Clear();
        CareerKit.Background(this);
        foreach (var e in els) Children.Add(e);
    }

    void Save() { CareerEngine.Save(c); }

    // ---- 1. escolha do time --------------------------------------------------
    void Picker()
    {
        var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var t in Data.Teams.OrderByDescending(x => x.Rating)) {
            var p = new StackPanel();
            var logo = CareerKit.Logo(t.Id, 56);
            logo.HorizontalAlignment = HorizontalAlignment.Center; logo.Margin = new Thickness(0, 0, 0, 6);
            p.Children.Add(logo);
            var n = CareerKit.Center(Ui.Text(t.Name, 16, Brushes.White));
            n.TextTrimming = TextTrimming.CharacterEllipsis;
            p.Children.Add(n);
            p.Children.Add(CareerKit.Center(Ui.Text("Força " + t.Rating, 13, CareerKit.Gray(150))));
            var card = new Border { Width = 110, Height = 112, Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(6, 8, 6, 6), Background = CareerKit.CardBg, BorderBrush = CareerKit.Gray(120), BorderThickness = new Thickness(3, 0, 0, 0), Child = p, Cursor = Cursors.Hand };
            card.MouseEnter += (s, e) => { card.BorderBrush = Brushes.White; card.Background = new SolidColorBrush(Color.FromArgb(235, 48, 48, 48)); };
            card.MouseLeave += (s, e) => { card.BorderBrush = CareerKit.Gray(120); card.Background = CareerKit.CardBg; };
            string id = t.Id;
            card.MouseLeftButtonUp += (s, e) => { c = CareerEngine.NewCareer(id); Save(); Hub(); };
            wrap.Children.Add(card);
        }
        // shortcut: barra de rolagem escondida (roda do mouse rola); 40 times cabem sem rolar
        var sv = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Margin = new Thickness(40, 132, 40, 94) };
        if (Data.Teams.Count == 0) sv.Content = CareerKit.Center(Ui.Text("Nenhum time encontrado. Confira a pasta de logos em kontra\\settings.json.", 24, Brushes.White));
        Screen(CareerKit.Title("CARREIRA", "ESCOLHA SEU TIME"), sv, CareerKit.Buttons(CareerKit.Button("Menu", false, Nav.Home)));
    }

    // ---- 2. hub ----------------------------------------------------------------
    void Hub()
    {
        var ev = CareerEngine.CurrentEvent(c);
        var s = CareerEngine.NextMySeries(c);
        if (s == null && !CareerEngine.EventFinished(c)) CareerEngine.FinishEvent(c); // eliminado: simula o resto
        Save();
        string me = c.MyTeam;
        var my = Data.Find(me);

        // esquerda: evento + meu time
        var left = new StackPanel();
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(Ui.Text(ev.Name.ToUpper(), 42, ev.IsMajor ? CareerKit.Gold : Brushes.White));
        if (ev.IsMajor) nameRow.Children.Add(new Border { Background = CareerKit.Gold, Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Ui.Text("MAJOR", 18, Brushes.Black) });
        left.Children.Add(nameRow);
        left.Children.Add(Ui.Text(ev.Teams.Count + " times  ·  fase suíça MD1  ·  playoffs MD3", 18, CareerKit.Gray(160)));
        var teamRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 26, 0, 0) };
        var logo = CareerKit.Logo(me, 130); logo.Margin = new Thickness(0, 0, 22, 0);
        teamRow.Children.Add(logo);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(Ui.Text(CareerKit.Name(me), 40, Brushes.White));
        if (my != null) info.Children.Add(Ui.Text("Força " + my.Rating, 18, CareerKit.Gray(160)));
        var st = Ui.Text(Status(ev, me), 22, CareerKit.Gray(225));
        st.Margin = new Thickness(0, 10, 0, 0);
        info.Children.Add(st);
        teamRow.Children.Add(info);
        left.Children.Add(teamRow);

        // direita: proxima partida ou resultado do evento
        var right = new StackPanel();
        Border main;
        if (s != null) {
            right.Children.Add(Ui.Text("PRÓXIMA PARTIDA", 20, CareerKit.Gray(160)));
            right.Children.Add(Ui.Text(CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), 30, Brushes.White));
            right.Children.Add(Versus(s.A, s.B, 100));
            var t = Data.Find(s.B);
            if (t != null) right.Children.Add(CareerKit.Center(Ui.Text("Força do adversário: " + t.Rating, 18, CareerKit.Gray(160))));
            main = CareerKit.Button("Jogar próxima partida", true, () => Veto(s));
        } else {
            right.Children.Add(Ui.Text("RESULTADO", 20, CareerKit.Gray(160)));
            bool champ = ev.Champion == me;
            right.Children.Add(Ui.Text(champ ? "CAMPEÕES!" : "ELIMINADO", 54, champ ? CareerKit.Gold : CareerKit.Lose));
            if (!champ && ev.Champion != null) {
                right.Children.Add(Ui.Text("Campeão do evento", 20, CareerKit.Gray(160)));
                var cr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                var cl = CareerKit.Logo(ev.Champion, 64); cl.Margin = new Thickness(0, 0, 14, 0);
                cr.Children.Add(cl);
                var cn = Ui.Text(CareerKit.Name(ev.Champion), 34, Brushes.White); cn.VerticalAlignment = VerticalAlignment.Center;
                cr.Children.Add(cn);
                right.Children.Add(cr);
            }
            main = CareerKit.Button("Próximo evento", true, () => {
                bool more = CareerEngine.NextEvent(c);
                Save();
                if (more) Hub(); else Summary();
            });
        }

        var cards = new Grid { Margin = new Thickness(40, 150, 40, 110) };
        cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var lc = CareerKit.Card(left, ev.IsMajor ? CareerKit.Gold : null);
        var rc = CareerKit.Card(right, null);
        Grid.SetColumn(rc, 2);
        cards.Children.Add(lc); cards.Children.Add(rc);

        Screen(CareerKit.Title("CARREIRA", "TEMPORADA " + c.Season + "  ·  EVENTO " + (c.EventIndex + 1) + " DE " + c.Events.Count),
            cards,
            CareerKit.Buttons(main, CareerKit.Button("Ver chave", false, () => Screen(new BracketView(ev, me, Hub))), CareerKit.Button("Menu", false, Nav.Home)));
    }

    static string Status(EventState ev, string me)
    {
        var lines = new List<string>();
        int[] r;
        if (ev.Record.TryGetValue(me, out r))
            lines.Add("Fase suíça: " + r[0] + "-" + r[1] + (r[0] >= 3 ? " (classificado)" : r[1] >= 3 ? " (eliminado)" : ""));
        var last = ev.Playoffs.LastOrDefault(p => p.A == me || p.B == me);
        if (last != null)
            lines.Add(CareerKit.Stage(last.Stage) + (last.Winner == null ? "" : last.Winner == me ? ": vitória" : ": derrota"));
        return string.Join("\n", lines);
    }

    // Logo A  VS  logo B, com os nomes embaixo
    static UIElement Versus(string a, string b, double size)
    {
        var g = new Grid { Margin = new Thickness(0, 18, 0, 12) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        int col = 0;
        foreach (var id in new[] { a, null, b }) {
            FrameworkElement e;
            if (id == null && col == 1) {
                var vs = Ui.Text("VS", 40, CareerKit.Gray(170)); vs.Margin = new Thickness(18, size * 0.3, 18, 0);
                e = vs;
            } else {
                var p = new StackPanel();
                var l = CareerKit.Logo(id, size); l.HorizontalAlignment = HorizontalAlignment.Center;
                p.Children.Add(l);
                p.Children.Add(CareerKit.Center(Ui.Text(CareerKit.Name(id), 24, Brushes.White)));
                e = p;
            }
            Grid.SetColumn(e, col++);
            g.Children.Add(e);
        }
        return g;
    }

    // ---- fim da temporada --------------------------------------------------------
    void Summary()
    {
        var p = new StackPanel();
        foreach (var line in CareerEngine.SeasonSummary(c)) {
            var t = Ui.Text(line, 18, Brushes.White);
            t.Margin = new Thickness(0, 0, 0, 2);
            p.Children.Add(t);
        }
        var card = CareerKit.Card(new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, CareerKit.Gold);
        card.Margin = new Thickness(40, 150, 40, 110);
        Screen(CareerKit.Title("FIM DA TEMPORADA", "TEMPORADA " + c.Season), card,
            CareerKit.Buttons(CareerKit.Button("Nova temporada", true, () => { CareerEngine.NewSeason(c); Save(); Hub(); }), CareerKit.Button("Menu", false, Nav.Home)));
    }

    // ---- 3. veto / sorteio de mapas ------------------------------------------------
    void Veto(SeriesState s)
    {
        if (s.Maps.Count > 0) { Play(s); return; } // veto ja feito (carreira retomada no meio da serie)
        string me = c.MyTeam, opp = s.B;
        var pool = Data.Maps.Select(m => m.File).ToList();
        int n = s.Bo == 3 ? 3 : 1;
        var picked = new List<MapGame>();
        var names = new TextBlock[n];
        var who = new TextBlock[n];

        var slots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        for (int i = 0; i < n; i++) {
            var p = new StackPanel();
            p.Children.Add(Ui.Text("MAPA " + (i + 1), 20, CareerKit.Gray(160)));
            names[i] = Ui.Text("—", 52, CareerKit.Gray(110));
            p.Children.Add(names[i]);
            who[i] = Ui.Text(" ", 20, CareerKit.Gray(200));
            p.Children.Add(who[i]);
            var card = CareerKit.Card(p, null);
            card.Width = 330; card.Margin = new Thickness(i == 0 ? 0 : 18, 0, 0, 0);
            slots.Children.Add(card);
        }
        var hint = CareerKit.Center(Ui.Text(" ", 30, Brushes.White));
        hint.Margin = new Thickness(0, 30, 0, 16);
        var poolPanel = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 1100 };
        var go = CareerKit.Buttons();

        var body = new StackPanel { Margin = new Thickness(40, 170, 40, 0) };
        body.Children.Add(slots);
        body.Children.Add(hint);
        body.Children.Add(poolPanel);
        Screen(CareerKit.Title("MAPAS", CareerKit.Name(me).ToUpper() + " VS " + CareerKit.Name(opp).ToUpper() + "  ·  " + CareerKit.Stage(s.Stage).ToUpper() + "  ·  " + CareerKit.Bo(s)), body, go);

        Action<int, string, Action> draw = (i, by, next) => {
            var cand = pool.Where(m => !picked.Any(g => g.Map == m)).ToList();
            CareerKit.Spin(names[i], cand, m => {
                var g = new MapGame { Map = m, PickedBy = by };
                picked.Add(g);
                who[i].Text = CareerKit.Picked(s, g, me);
                next();
            });
        };
        Action finish = () => {
            s.Maps.AddRange(picked);
            Save();
            hint.Text = "Mapas definidos!";
            go.Children.Add(CareerKit.Button("Ir para a partida", true, () => Play(s)));
        };

        if (n == 1) {
            hint.Text = "Sorteando o mapa...";
            draw(0, "decider", finish);
            return;
        }
        hint.Text = CareerKit.Name(opp) + " escolhe o mapa 1...";
        draw(0, opp, () => {
            hint.Text = "Sua vez: escolha o mapa 2";
            foreach (var m in pool.Where(f => !picked.Any(g => g.Map == f))) {
                var t = Ui.Text(Data.MapName(m), 24, Brushes.White);
                var b = new Border { Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 10, 10), Background = CareerKit.CardBg, BorderBrush = CareerKit.Gray(120), BorderThickness = new Thickness(3, 0, 0, 0), Child = t, Cursor = Cursors.Hand };
                b.MouseEnter += (x, e) => b.BorderBrush = Brushes.White;
                b.MouseLeave += (x, e) => b.BorderBrush = CareerKit.Gray(120);
                string map = m;
                b.MouseLeftButtonUp += (x, e) => {
                    poolPanel.Children.Clear();
                    var g = new MapGame { Map = map, PickedBy = me };
                    picked.Add(g);
                    names[1].Text = Data.MapName(map).ToUpper(); names[1].Foreground = Brushes.White;
                    who[1].Text = CareerKit.Picked(s, g, me);
                    hint.Text = "Sorteando o mapa decisivo...";
                    draw(2, "decider", finish);
                };
                poolPanel.Children.Add(b);
            }
        });
    }

    // ---- 4. partida ---------------------------------------------------------------
    void Play(SeriesState s)
    {
        int need = s.Bo == 3 ? 2 : 1;
        var w = CareerKit.Wins(s);
        var next = s.Maps.FirstOrDefault(m => m.Winner == null);
        if (w[0] >= need || w[1] >= need || next == null) {
            // o motor conta mapa sem vencedor como jogado: tira o decisivo que sobrou
            s.Maps.RemoveAll(m => m.Winner == null);
            CareerEngine.ReportMySeries(c, s);
            Save();
            SeriesResult(s);
            return;
        }
        // partida jogada mas nao registrada (launcher fechado ou aberto duas vezes): registra agora
        var pending = MatchRunner.TakePendingResult(s.A, s.B, next.Map);
        if (pending != null) { Record(s, next, pending); return; }
        int idx = s.Maps.IndexOf(next) + 1;
        var p = SeriesBody(s);
        var line = Ui.Text("Mapa " + idx + ": " + Data.MapName(next.Map) + " — " + CareerKit.Name(s.A) + " vs " + CareerKit.Name(s.B), 30, Brushes.White);
        line.Margin = new Thickness(0, 22, 0, 2);
        p.Children.Add(line);
        p.Children.Add(Ui.Text("Seu time joga de Terrorista.", 18, CareerKit.Gray(170)));
        // nivel dos bots: sorteado uma vez por serie (vale para todos os mapas dela)
        if (s.BotLevel == 0) { s.BotLevel = CareerEngine.DrawBotLevel(s.Stage); Save(); }
        p.Children.Add(Ui.Text("Bots: " + new[] { "", "Fácil", "Médio", "Difícil" }[s.BotLevel], 22, s.BotLevel == 3 ? new SolidColorBrush(Color.FromRgb(230, 90, 80)) : CareerKit.Gray(220)));
        Screen(CareerKit.Title("PARTIDA", CareerKit.Stage(s.Stage).ToUpper() + "  ·  " + CareerKit.Bo(s)), Framed(p),
            CareerKit.Buttons(CareerKit.Button("Jogar", true, () => Launch(s, next)), CareerKit.Button("Menu", false, Nav.Home)));
    }

    void Launch(SeriesState s, MapGame g)
    {
        var p = new StackPanel();
        p.Children.Add(Ui.Text("JOGO EM ANDAMENTO", 44, Brushes.White));
        p.Children.Add(Ui.Text(Data.MapName(g.Map) + " — " + CareerKit.Name(s.A) + " vs " + CareerKit.Name(s.B), 26, CareerKit.Gray(220)));
        p.Children.Add(Ui.Text("Quando a partida acabar, feche o jogo para voltar aqui.", 20, CareerKit.Gray(170)));
        Screen(CareerKit.Title("PARTIDA", CareerKit.Stage(s.Stage).ToUpper() + "  ·  " + CareerKit.Bo(s)), Framed(p));
        MatchRunner.BotLevel = s.BotLevel;
        MatchRunner.Play(Data.Find(s.A), Data.Find(s.B), g.Map, r => {
            if (r == null || r.Aborted) { Aborted(s, g); return; }
            Record(s, g, r);
        });
    }

    void Record(SeriesState s, MapGame g, MatchResult r)
    {
        g.ScoreA = r.ScoreT; g.ScoreB = r.ScoreCT; // meu time e sempre o lado T
        g.Winner = r.Winner == "T" ? s.A : s.B;
        Save();
        Play(s);
    }

    void Aborted(SeriesState s, MapGame g)
    {
        var p = new StackPanel();
        p.Children.Add(Ui.Text("A PARTIDA NÃO FOI CONCLUÍDA", 44, CareerKit.Lose));
        p.Children.Add(Ui.Text("O jogo foi fechado antes do fim. Nenhum resultado foi registrado.", 22, CareerKit.Gray(220)));
        Screen(CareerKit.Title("PARTIDA", CareerKit.Stage(s.Stage).ToUpper() + "  ·  " + CareerKit.Bo(s)), Framed(p),
            CareerKit.Buttons(CareerKit.Button("Jogar de novo", true, () => Launch(s, g)), CareerKit.Button("Menu", false, Nav.Home)));
    }

    void SeriesResult(SeriesState s)
    {
        var w = CareerKit.Wins(s);
        bool won = w[0] > w[1];
        var p = SeriesBody(s);
        p.Children.Insert(0, Ui.Text(won ? "VITÓRIA" : "DERROTA", 54, won ? CareerKit.Win : CareerKit.Lose));
        Screen(CareerKit.Title("RESULTADO", CareerKit.Stage(s.Stage).ToUpper() + "  ·  " + CareerKit.Bo(s)), Framed(p),
            CareerKit.Buttons(CareerKit.Button("Continuar", true, Hub)));
    }

    // Placar da serie (logos + mapas vencidos) e a lista de mapas
    StackPanel SeriesBody(SeriesState s)
    {
        var w = CareerKit.Wins(s);
        var p = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        var la = CareerKit.Logo(s.A, 80); var lb = CareerKit.Logo(s.B, 80);
        var na = Ui.Text(CareerKit.Name(s.A), 34, Brushes.White); var nb = Ui.Text(CareerKit.Name(s.B), 34, Brushes.White);
        var sc = Ui.Text(w[0] + " : " + w[1], 60, Brushes.White);
        na.Margin = new Thickness(16, 0, 26, 0); nb.Margin = new Thickness(26, 0, 16, 0);
        foreach (var e in new FrameworkElement[] { la, na, sc, nb, lb }) { e.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(e); }
        p.Children.Add(head);
        for (int i = 0; i < s.Maps.Count; i++) {
            var g = s.Maps[i];
            string score = g.Winner == null ? "—" : g.ScoreA + " - " + g.ScoreB;
            var t = Ui.Text("Mapa " + (i + 1) + "   " + Data.MapName(g.Map) + "   (" + CareerKit.Picked(s, g, c.MyTeam) + ")   " + score, 22,
                g.Winner == null ? CareerKit.Gray(150) : g.Winner == s.A ? CareerKit.Win : CareerKit.Lose);
            t.Margin = new Thickness(0, i == 0 ? 14 : 2, 0, 0);
            p.Children.Add(t);
        }
        return p;
    }

    static Border Framed(UIElement child)
    {
        var card = CareerKit.Card(child, null);
        card.Margin = new Thickness(40, 160, 40, 0);
        card.VerticalAlignment = VerticalAlignment.Top; card.HorizontalAlignment = HorizontalAlignment.Left;
        card.MinWidth = 760;
        return card;
    }
}

// ---- 5. chave do evento: fase suica (estilo Major) e playoffs -----------------
public class BracketView : Grid
{
    readonly EventState ev;
    readonly string me;
    readonly TextBlock tabSwiss, tabPo;
    readonly Border body = new Border { Margin = new Thickness(30, 128, 30, 18) };

    public BracketView(EventState ev, string me, Action back)
    {
        this.ev = ev; this.me = me;
        Width = 1280; Height = 720;
        Children.Add(CareerKit.Title("CHAVE", ev.Name.ToUpper() + (ev.IsMajor ? "  ·  MAJOR  ·  " : "  ·  ") + ev.Teams.Count + " TIMES"));
        var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 46, 40, 0) };
        tabSwiss = Ui.Text("", 18, Brushes.White); tabPo = Ui.Text("", 18, Brushes.White);
        foreach (var t in new[] { tabSwiss, tabPo }) { t.Margin = new Thickness(0, 0, 22, 0); t.Cursor = Cursors.Hand; t.VerticalAlignment = VerticalAlignment.Bottom; top.Children.Add(t); }
        tabSwiss.MouseLeftButtonUp += (s, e) => SetTab(false);
        tabPo.MouseLeftButtonUp += (s, e) => SetTab(true);
        if (back != null) top.Children.Add(CareerKit.Button("Voltar", false, back));
        Children.Add(top);
        Children.Add(body);
        SetTab(ev.Playoffs.Count > 0);
    }

    void SetTab(bool po)
    {
        tabSwiss.Text = "Fase suíça"; tabPo.Text = "Playoffs";
        tabSwiss.FontSize = po ? 20 : 30; tabPo.FontSize = po ? 30 : 20;
        tabSwiss.Foreground = po ? CareerKit.Gray(150) : Brushes.White;
        tabPo.Foreground = po ? Brushes.White : CareerKit.Gray(150);
        body.Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Top, Child = po ? Playoffs() : Swiss() };
    }

    // Colunas por campanha, como no grafico do Major
    static readonly string[][] Columns = {
        new[] { "0:0" },
        new[] { "1:0", "0:1" },
        new[] { "2:0", "1:1", "0:2" },
        new[] { "3:0", "2:1", "1:2", "0:3" },
        new[] { "3:1", "2:2", "1:3" },
        new[] { "3:2", "2:3" },
    };

    UIElement Swiss()
    {
        double logo = ev.Teams.Count > 16 ? 20 : 30;
        // refaz o suico na ordem: o grupo de cada serie e a campanha ANTES dela
        var rec = new Dictionary<string, int[]>();
        foreach (var t in ev.Teams) rec[t] = new int[2];
        var groups = new Dictionary<string, List<SeriesState>>();
        foreach (var s in ev.Swiss) {
            int[] ra = Rec(rec, s.A);
            string key = ra[0] + ":" + ra[1];
            if (!groups.ContainsKey(key)) groups[key] = new List<SeriesState>();
            groups[key].Add(s);
            if (s.Winner == null) continue;
            Rec(rec, s.Winner)[0]++;
            Rec(rec, s.Winner == s.A ? s.B : s.A)[1]++;
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var col in Columns) {
            var sp = new StackPanel { Width = 194, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            foreach (var key in col) {
                int w = key[0] - '0', l = key[2] - '0';
                var p = new StackPanel();
                Brush bg = CareerKit.CardBg;
                if (w == 3 || l == 3) {
                    bg = new SolidColorBrush(w == 3 ? Color.FromArgb(220, 34, 110, 52) : Color.FromArgb(220, 130, 34, 34));
                    var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
                    foreach (var t in rec.Where(kv => kv.Value[0] == w && kv.Value[1] == l).Select(kv => kv.Key)) {
                        var lg = CareerKit.Logo(t, logo); lg.Margin = new Thickness(3);
                        wrap.Children.Add(lg);
                    }
                    if (wrap.Children.Count == 0) wrap.Children.Add(Ui.Text("—", 18, CareerKit.Gray(200)));
                    p.Children.Add(wrap);
                } else {
                    List<SeriesState> list;
                    if (groups.TryGetValue(key, out list)) foreach (var s in list) p.Children.Add(Row(s, logo));
                    else p.Children.Add(CareerKit.Center(Ui.Text("a definir", 16, CareerKit.Gray(120))));
                }
                p.Children.Insert(0, CareerKit.Center(Ui.Text(key, 20, Brushes.White)));
                sp.Children.Add(new Border { Background = bg, Padding = new Thickness(6, 2, 6, 6), Margin = new Thickness(0, 0, 0, 10), Child = p });
            }
            row.Children.Add(sp);
        }
        return row;
    }

    static int[] Rec(Dictionary<string, int[]> rec, string id)
    {
        int[] r;
        if (!rec.TryGetValue(id, out r)) rec[id] = r = new int[2];
        return r;
    }

    // logo A  vs  logo B (vencedor sublinhado em verde, perdedor apagado)
    UIElement Row(SeriesState s, double logo)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        var vs = Ui.Text("vs", logo * 0.55, CareerKit.Gray(150));
        vs.Margin = new Thickness(12, 0, 12, 0); vs.VerticalAlignment = VerticalAlignment.Center;
        sp.Children.Add(Side(s, s.A, logo));
        sp.Children.Add(vs);
        sp.Children.Add(Side(s, s.B, logo));
        var b = new Border { Child = sp, Padding = new Thickness(0, 2, 0, 1), Margin = new Thickness(0, 1, 0, 0) };
        if (s.A == me || s.B == me) b.Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
        string tip = CareerKit.Name(s.A) + " vs " + CareerKit.Name(s.B);
        foreach (var g in s.Maps) if (g.Winner != null) tip += "\n" + Data.MapName(g.Map) + "  " + g.ScoreA + " - " + g.ScoreB;
        b.ToolTip = tip;
        return b;
    }

    static FrameworkElement Side(SeriesState s, string id, double logo)
    {
        var l = CareerKit.Logo(id, logo);
        l.ToolTip = null;
        var b = new Border { Child = l, BorderThickness = new Thickness(0, 0, 0, 2), BorderBrush = Brushes.Transparent, Padding = new Thickness(0, 0, 0, 1) };
        if (s.Winner != null) {
            if (s.Winner == id) b.BorderBrush = CareerKit.Win; else b.Opacity = 0.25;
        }
        return b;
    }

    UIElement Playoffs()
    {
        var stages = ev.IsMajor ? new[] { "r16", "qf", "sf", "final" } : new[] { "qf", "sf", "final" };
        int first = ev.IsMajor ? 8 : 4;
        double W = 1216, H = 570, colW = W / (stages.Length + 1), boxW = colW - 46, boxH = 60;
        var cv = new Canvas { Width = W, Height = H };
        var line = CareerKit.Gray(150);
        double cy = H / 2;
        for (int r = 0; r < stages.Length; r++) {
            // a lista do motor ja esta na ordem da chave: series 2i e 2i+1 se cruzam na rodada seguinte
            var list = ev.Playoffs.Where(p => p.Stage == stages[r]).ToList();
            int n = first >> r;
            double x = r * colW;
            var head = Ui.Text(CareerKit.Stage(stages[r]).ToUpper(), 18, CareerKit.Gray(170));
            Canvas.SetLeft(head, x); Canvas.SetTop(head, -4);
            cv.Children.Add(head);
            for (int i = 0; i < n; i++) {
                double y = 22 + (i + 0.5) * (H - 22) / n;
                var box = Match(i < list.Count ? list[i] : null, boxW, boxH);
                Canvas.SetLeft(box, x); Canvas.SetTop(box, y - boxH / 2);
                cv.Children.Add(box);
                if (r > 0) {
                    double px = x - colW + boxW, mx = px + (x - px) / 2;
                    double y1 = 22 + (2 * i + 0.5) * (H - 22) / (2 * n), y2 = 22 + (2 * i + 1.5) * (H - 22) / (2 * n);
                    cv.Children.Add(new Polyline { Stroke = line, StrokeThickness = 2, Points = new PointCollection { new Point(px, y1), new Point(mx, y1), new Point(mx, y2), new Point(px, y2) } });
                    cv.Children.Add(new Line { Stroke = line, StrokeThickness = 2, X1 = mx, Y1 = y, X2 = x, Y2 = y });
                }
                cy = y;
            }
        }

        // campeao no fim
        double cx = stages.Length * colW;
        cv.Children.Add(new Line { Stroke = line, StrokeThickness = 2, X1 = cx - colW + boxW, Y1 = cy, X2 = cx, Y2 = cy });
        string champ = ev.Champion;
        var cp = new StackPanel();
        cp.Children.Add(CareerKit.Center(Ui.Text("CAMPEÃO", 22, CareerKit.Gold)));
        var cl = CareerKit.Logo(champ, 96); cl.HorizontalAlignment = HorizontalAlignment.Center; cl.Margin = new Thickness(0, 6, 0, 6);
        cp.Children.Add(cl);
        cp.Children.Add(CareerKit.Center(Ui.Text(champ == null ? "A definir" : CareerKit.Name(champ), 22, Brushes.White)));
        var cb = new Border { Width = boxW, Background = CareerKit.CardBg, BorderBrush = CareerKit.Gold, BorderThickness = new Thickness(0, 3, 0, 0), Padding = new Thickness(8), Child = cp };
        cb.Measure(new Size(boxW, double.PositiveInfinity));
        Canvas.SetLeft(cb, cx); Canvas.SetTop(cb, cy - cb.DesiredSize.Height / 2);
        cv.Children.Add(cb);
        return cv;
    }

    // Caixa de uma serie de playoff: duas linhas (logo, nome, mapas vencidos)
    FrameworkElement Match(SeriesState s, double w, double h)
    {
        var p = new StackPanel();
        int[] wins = s == null ? new[] { 0, 0 } : CareerKit.Wins(s);
        for (int k = 0; k < 2; k++) {
            string id = s == null ? null : (k == 0 ? s.A : s.B);
            var d = new DockPanel { Height = h / 2 - 1, LastChildFill = true };
            var lg = CareerKit.Logo(id, h / 2 - 6); lg.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(lg, Dock.Left);
            d.Children.Add(lg);
            var sc = Ui.Text(s == null || s.Maps.Count == 0 ? "" : wins[k].ToString(), 20, Brushes.White);
            sc.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(sc, Dock.Right);
            d.Children.Add(sc);
            var nm = Ui.Text(id == null ? "A definir" : CareerKit.Name(id), 17, id == null ? CareerKit.Gray(120) : Brushes.White);
            nm.VerticalAlignment = VerticalAlignment.Center; nm.TextTrimming = TextTrimming.CharacterEllipsis;
            d.Children.Add(nm);
            if (s != null && s.Winner != null && s.Winner != id) d.Opacity = 0.35;
            p.Children.Add(d);
        }
        var b = new Border { Width = w, Height = h, Background = CareerKit.CardBg, Padding = new Thickness(6, 0, 8, 0), Child = p,
            BorderBrush = s != null && (s.A == me || s.B == me) ? CareerKit.Gold : Brushes.White, BorderThickness = new Thickness(3, 0, 0, 0) };
        if (s != null && s.Maps.Count > 0) {
            string tip = CareerKit.Name(s.A) + " vs " + CareerKit.Name(s.B);
            foreach (var g in s.Maps) if (g.Winner != null) tip += "\n" + Data.MapName(g.Map) + "  " + g.ScoreA + " - " + g.ScoreB;
            b.ToolTip = tip;
        }
        return b;
    }
}
