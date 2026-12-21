// KONTRA 1.6 - pagina do evento estilo HLTV: classificacao, premios, MVP/EVPs, chave completa e todas as series.
// Funciona para evento terminado, em andamento e futuro. C# 5 (csc do .NET Framework 4). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

public class HltvEventPage : Grid
{
    readonly EventState ev;
    readonly CareerState c;
    readonly StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(30, 192, 0, 0), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border holder = new Border { Margin = new Thickness(30, 238, 30, 16) };

    public HltvEventPage(EventState ev, CareerState c)
    {
        this.ev = ev; this.c = c;
        var prev = Nav.Current;
        Ui.Decorate(this, null, null);
        var back = Ui.Button("Voltar", 20, () => { if (prev != null) Nav.Go(prev); else Nav.Home(); });
        back.MinWidth = 120;
        var top = CareerKit.HRow(back, CareerKit.M(CareerKit.T("EVENTO", 30, Brushes.White), 18, 0, 0, 0));
        top.Margin = new Thickness(30, 18, 0, 0); top.HorizontalAlignment = HorizontalAlignment.Left; top.VerticalAlignment = VerticalAlignment.Top;
        var head = Header();
        head.Margin = new Thickness(30, 76, 30, 0); head.VerticalAlignment = VerticalAlignment.Top; head.Height = 104;
        Ui.AnimateIn(head, 0);
        Children.Add(top); Children.Add(head); Children.Add(tabs); Children.Add(holder);
        Show("geral");
    }

    string me { get { return c == null ? null : c.MyTeam; } }
    bool Started { get { return ev.Swiss.Any(s => s.Winner != null) || ev.Playoffs.Count > 0; } }
    bool Finished { get { return ev.Champion != null && ev.Placement.Count > 0; } }

    void Show(string key)
    {
        tabs.Children.Clear();
        foreach (var t in new[] { new[] { "geral", "Visão geral" }, new[] { "chave", "Chave" }, new[] { "partidas", "Partidas" } }) {
            string k = t[0];
            tabs.Children.Add(CareerKit.Tab(t[1], k == key, () => Show(k)));
        }
        FrameworkElement body;
        if (key == "chave") body = Started ? (FrameworkElement)new BracketView(ev, me) : NotStarted();
        else if (key == "partidas") body = Matches();
        else body = Overview();
        holder.Child = body;
        Ui.AnimateIn(body, 1);
    }

    // ---- cabecalho: selo, nome, tier, situacao | minha colocacao, premio, campeao
    FrameworkElement Header()
    {
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(CareerKit.T(ev.Name.ToUpper(), 40, ev.IsMajor ? CareerKit.Gold : Brushes.White));
        string tier = CareerKit.TierText(ev);
        string state = Finished ? "Encerrado" : Started ? "Em andamento" : "Ainda não começou";
        title.Children.Add(CareerKit.T((tier.Length > 0 ? tier + "   ·   " : "") + ev.Teams.Count + " times   ·   " + state, 17, CareerKit.Gray(170)));
        var tiles = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        int place = 0;
        if (me != null) ev.Placement.TryGetValue(me, out place);
        if (me != null && ev.Teams.Contains(me)) {
            tiles.Children.Add(Tile("Sua colocação", place > 0 ? CareerKit.Placement(place) : "—", place == 1 ? CareerKit.Gold : Brushes.White));
            tiles.Children.Add(Tile("Seu prêmio", place > 0 ? CareerKit.Money(CareerEngine.PrizeFor(ev, place)) : "—", place > 0 ? CareerKit.Gold : Brushes.White));
        }
        var champ = new StackPanel { Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        champ.Children.Add(CareerKit.T("CAMPEÃO", 13, CareerKit.Gray(150)));
        champ.Children.Add(ev.Champion == null ? (UIElement)CareerKit.T("A definir", 24, CareerKit.Gray(160))
            : CareerKit.HRow(CareerKit.Trophy(26, 1), CareerKit.M(CareerKit.Logo(ev.Champion, 30), 6, 0, 6, 0), CareerKit.T(CareerKit.Name(ev.Champion), 24, Brushes.White)));
        tiles.Children.Add(champ);
        return Ui.Glass(CareerKit.Cols(new double[] { 0, -1, 0 }, CareerKit.M(CareerKit.Brand(CareerKit.BrandOf(ev), 54), 0, 0, 18, 0), title, tiles));
    }

    static FrameworkElement Tile(string label, string value, Brush color)
    {
        var sp = new StackPanel { Margin = new Thickness(22, 0, 4, 0), MinWidth = 110 };
        sp.Children.Add(CareerKit.Center(CareerKit.T(label.ToUpper(), 13, CareerKit.Gray(150))));
        sp.Children.Add(CareerKit.Center(CareerKit.T(value, 26, color)));
        return sp;
    }

    FrameworkElement NotStarted()
    {
        var g = Ui.Glass(CareerKit.Center(CareerKit.T("O evento ainda não começou.", 26, CareerKit.Gray(190))));
        g.VerticalAlignment = VerticalAlignment.Top;
        return g;
    }

    // ---- visao geral: classificacao (ou campanhas / participantes) + MVP e EVPs
    FrameworkElement Overview()
    {
        var left = new DockPanel();
        string title = Finished ? "Classificação final" : Started ? "Campanhas na fase suíça" : "Times participantes";
        var head = CareerKit.Section(title);
        DockPanel.SetDock(head, Dock.Top);
        left.Children.Add(head);

        // ordem: colocacao final; senao vitorias-derrotas; senao forca
        List<string> order;
        if (Finished) order = ev.Teams.OrderBy(t => ev.Placement.ContainsKey(t) ? ev.Placement[t] : 999).ToList();
        else if (Started) order = ev.Teams.OrderByDescending(t => Rec(t)[0] - Rec(t)[1]).ThenByDescending(t => Rec(t)[0]).ToList();
        else order = ev.Teams.OrderByDescending(t => { var x = Data.Find(t); return x == null ? 0 : x.Rating; }).ToList();

        var cols = new Grid();
        int ncol = order.Count > 16 ? 2 : 1, per = (order.Count + ncol - 1) / Math.Max(1, ncol);
        for (int k = 0; k < ncol; k++) {
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            if (k < ncol - 1) cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            var sp = new StackPanel();
            Grid.SetColumn(sp, k * 2);
            cols.Children.Add(sp);
            for (int i = k * per; i < Math.Min(order.Count, (k + 1) * per); i++) sp.Children.Add(TeamRow(order[i], i));
        }
        left.Children.Add(new ScrollViewer { Content = cols, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

        var right = new StackPanel();
        right.Children.Add(CareerKit.Section("MVP e EVPs"));
        if (ev.Mvp == null) {
            var t = CareerKit.T(Started ? "Anunciados quando o evento acabar." : "O evento ainda não começou.", 18, CareerKit.Gray(170));
            t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
            right.Children.Add(t);
        } else {
            var totals = CareerEngine.EventTotals(ev) ?? new List<PlayerStat>();
            right.Children.Add(HltvPages.Card(HltvPages.Find(totals, ev.Mvp), true, c));
            var ug = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
            foreach (var n in ev.Evps.Take(6)) ug.Children.Add(HltvPages.Card(HltvPages.Find(totals, n), false, c));
            right.Children.Add(ug);
        }
        var lp = Ui.Glass(left);
        var rp = Ui.Glass(new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        rp.VerticalAlignment = VerticalAlignment.Top;
        return CareerKit.Cols(new double[] { -1.35, 16, -1 }, lp, null, rp);
    }

    int[] Rec(string id)
    {
        int[] r;
        return ev.Record.TryGetValue(id, out r) && r != null ? r : new int[2];
    }

    FrameworkElement TeamRow(string id, int i)
    {
        bool mine = id == me;
        FrameworkElement place, right;
        if (Finished) {
            int p = ev.Placement.ContainsKey(id) ? ev.Placement[id] : 0;
            place = p >= 1 && p <= 3 ? CareerKit.Trophy(18, p) : CareerKit.T(p > 0 ? p + "º" : "—", 15, CareerKit.Gray(170));
            right = CareerKit.T(p > 0 ? CareerKit.Money(CareerEngine.PrizeFor(ev, p)) : "", 15, p == 1 ? CareerKit.Gold : CareerKit.Gray(200));
        } else {
            place = CareerKit.T((i + 1).ToString(), 15, CareerKit.Gray(170));
            var r = Rec(id);
            right = CareerKit.T(Started ? r[0] + "-" + r[1] : "", 15, r[0] >= 3 ? CareerKit.Win : r[1] >= 3 ? CareerKit.Lose : CareerKit.Gray(200));
        }
        place.HorizontalAlignment = HorizontalAlignment.Center;
        right.HorizontalAlignment = HorizontalAlignment.Right;
        var row = CareerKit.Cols(new double[] { 34, 28, -1, 110 }, place, CareerKit.Logo(id, 20),
            CareerKit.M(CareerKit.T(CareerKit.Name(id), 16, mine ? CareerKit.Gold : Brushes.White), 6, 0, 6, 0), CareerKit.M(right, 0, 0, 8, 0));
        var b = new Border {
            Height = 24, Margin = new Thickness(0, 0, 0, 1), Child = row, CornerRadius = new CornerRadius(3),
            Background = mine ? CareerKit.Argb(235, 70, 62, 38) : i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt,
            BorderBrush = mine ? CareerKit.Gold : Brushes.Transparent, BorderThickness = new Thickness(3, 0, 0, 0)
        };
        string tid = id;
        CareerKit.Click(b, () => Nav.Go(new TeamProfilePage(tid, c)));
        return b;
    }

    // ---- todas as series, por fase, com o placar de cada mapa
    FrameworkElement Matches()
    {
        var sp = new StackPanel();
        var all = ev.Swiss.Concat(ev.Playoffs).ToList();
        if (all.Count == 0) return NotStarted();
        int i = 0;
        foreach (var grp in all.GroupBy(s => s.Stage)) {
            sp.Children.Add(CareerKit.M(CareerKit.T(CareerKit.Stage(grp.Key).ToUpper() + "  ·  " + CareerKit.Bo(grp.First()), 16, CareerKit.Gray(170)), 4, i == 0 ? 0 : 10, 0, 4));
            int k = 0;
            foreach (var s in grp) { sp.Children.Add(SeriesRow(s, k++)); i++; }
        }
        var g = Ui.Glass(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        return g;
    }

    FrameworkElement SeriesRow(SeriesState s, int i)
    {
        bool done = s.Winner != null;
        string score = CareerKit.Score(s, s.A);
        var maps = string.Join("   ·   ", s.Maps.Where(m => m.Winner != null).Select(m => Data.MapName(m.Map) + " " + m.ScoreA + "-" + m.ScoreB));
        var na = CareerKit.T(CareerKit.Name(s.A), 17, Side(s, s.A)); na.HorizontalAlignment = HorizontalAlignment.Right; na.TextAlignment = TextAlignment.Right;
        var nb = CareerKit.T(CareerKit.Name(s.B), 17, Side(s, s.B));
        var row = CareerKit.Cols(new double[] { -1, 30, 70, 30, -1, -1.6 },
            CareerKit.M(na, 0, 0, 6, 0), CareerKit.Logo(s.A, 22), CareerKit.Center(CareerKit.T(score, 18, Brushes.White)), CareerKit.Logo(s.B, 22),
            CareerKit.M(nb, 6, 0, 0, 0), CareerKit.M(CareerKit.T(done ? maps : "a jogar", 14, CareerKit.Gray(done ? (byte)175 : (byte)120)), 14, 0, 6, 0));
        bool mine = s.A == me || s.B == me;
        return new Border {
            Height = 28, Margin = new Thickness(0, 0, 0, 1), Child = row, ToolTip = CareerKit.Tip(s), CornerRadius = new CornerRadius(3),
            Background = mine ? CareerKit.Argb(235, 70, 62, 38) : i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt,
            BorderBrush = mine ? CareerKit.Gold : Brushes.Transparent, BorderThickness = new Thickness(3, 0, 0, 0)
        };
    }

    Brush Side(SeriesState s, string id)
    {
        if (s.Winner == null) return id == me ? CareerKit.Gold : Brushes.White;
        return s.Winner == id ? CareerKit.Win : CareerKit.Gray(140);
    }
}
