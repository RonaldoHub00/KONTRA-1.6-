// KONTRA 1.6 - abas "Mercado" (contratar jogadores de outros times) e "Amistosos" (convidar times) da carreira.
// C# 5 (csc do .NET Framework 4). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

static class HltvMarket
{
    static readonly double[] MarketCols = { 40, -1.2, -1.2, 70, 70, 130, 130 };

    // ---- mercado: lista com filtro; comprar pergunta quem sai, confirma e chama CareerEngine.Buy
    public static FrameworkElement Market(CareerState c, Action changed)
    {
        var root = new Grid();
        var overlay = new Border { Background = CareerKit.Argb(170, 0, 0, 0), Visibility = Visibility.Collapsed };
        var entries = CareerEngine.Market(c) ?? new List<MarketEntry>();

        var filter = new TextBox {
            FontFamily = Ui.Font, FontSize = 20, Width = 300, Foreground = Brushes.White, Background = CareerKit.Box, CaretBrush = Brushes.White,
            BorderBrush = CareerKit.LineBr, BorderThickness = new Thickness(1), Padding = new Thickness(8, 2, 8, 2), VerticalContentAlignment = VerticalAlignment.Center
        };
        var cash = CareerKit.HRow(CareerKit.T("CAIXA  ", 15, CareerKit.Gray(150)), CareerKit.T(CareerKit.Money(c.Money), 26, c.Money < 0 ? CareerKit.Lose : CareerKit.Gold));
        var top = CareerKit.Cols(new double[] { 0, 0, -1, 0 }, CareerKit.Section("Mercado de transferências"),
            CareerKit.M(CareerKit.HRow(CareerKit.T("Buscar (nick ou time)  ", 15, CareerKit.Gray(160)), filter), 16, 0, 0, 10), null, CareerKit.M(cash, 0, 0, 6, 10));

        var head = new[] { "", "JOGADOR", "TIME", "FUNÇÃO", "RATING", "PREÇO", "" }.Select(x => (UIElement)CareerKit.T(x, 13, CareerKit.Gray(150))).ToArray();
        var list = new StackPanel();
        Action fill = () => {
            list.Children.Clear();
            string q = (filter.Text ?? "").Trim();
            var rows = entries.Where(e => q.Length == 0 || Has(e.Nick, q) || Has(e.Name, q) || Has(CareerKit.Name(e.TeamId), q)).ToList();
            for (int i = 0; i < rows.Count; i++) {
                var e = rows[i];
                var b = MarketRow(e, i, c, () => Pick(overlay, c, e, changed));
                list.Children.Add(b);
                if (i < 20) Ui.AnimateIn(b, i);
            }
            if (rows.Count == 0) list.Children.Add(CareerKit.M(CareerKit.T(entries.Count == 0 ? "Nenhum jogador no mercado." : "Nenhum jogador encontrado.", 19, CareerKit.Gray(150)), 6, 8, 0, 0));
        };
        filter.TextChanged += (s, x) => fill();
        fill();

        var dock = new DockPanel();
        var hb = new Border { Height = 24, Padding = new Thickness(6, 0, 6, 0), Child = CareerKit.Cols(MarketCols, head) };
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(hb, Dock.Top);
        dock.Children.Add(top); dock.Children.Add(hb);
        dock.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        var panel = Ui.Glass(dock);
        Ui.AnimateIn(panel, 0);
        root.Children.Add(panel);
        root.Children.Add(overlay);
        return root;
    }

    static bool Has(string s, string q) { return s != null && s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0; }

    static FrameworkElement MarketRow(MarketEntry e, int i, CareerState c, Action buy)
    {
        bool awp = string.Equals(e.Role, "AWP", StringComparison.OrdinalIgnoreCase);
        var nick = CareerKit.T(e.Nick, 19, Brushes.White);
        var who = CareerKit.HRow(CareerKit.Flag(e.Country, 15), CareerKit.M(nick, 7, 0, 0, 0), CareerKit.M(CareerKit.T(e.Name ?? "", 14, CareerKit.Gray(150)), 8, 0, 0, 0));
        who.Background = Brushes.Transparent;
        string n = e.Nick;
        CareerKit.Click(who, () => CareerKit.OpenPlayer(n, c));
        var btn = Ui.Button("Contratar", 17, buy);
        btn.Padding = new Thickness(8, 1, 8, 1); btn.Margin = new Thickness(6, 2, 0, 2);
        var row = CareerKit.Cols(MarketCols,
            CareerKit.Avatar(e.Nick, 28, e.TeamId), CareerKit.M(who, 6, 0, 6, 0),
            CareerKit.HRow(CareerKit.Logo(e.TeamId, 20), CareerKit.M(CareerKit.T(CareerKit.Name(e.TeamId), 15, CareerKit.Gray(200)), 6, 0, 0, 0)),
            awp ? CareerKit.AwpBadge(18) : (FrameworkElement)CareerKit.T("Rifler", 14, CareerKit.Gray(160)),
            CareerKit.T(e.Rating.ToString("0.00"), 18, CareerKit.RatingBrush(e.Rating)),
            CareerKit.T(CareerKit.Money(e.Price), 17, e.Price > c.Money ? CareerKit.Lose : CareerKit.Gold),
            btn);
        ((FrameworkElement)row.Children[3]).HorizontalAlignment = HorizontalAlignment.Left;
        return new Border { Height = 34, Margin = new Thickness(0, 0, 0, 1), Padding = new Thickness(6, 0, 6, 0), Background = i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt, Child = row };
    }

    // Janela no meio da aba (passo 1: quem sai; passo 2: confirmar; passo 3: mensagem do motor)
    static void Dialog(Border overlay, UIElement content)
    {
        var g = Ui.Glass(content);
        g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; g.MinWidth = 560; g.MaxWidth = 860;
        overlay.Child = g;
        overlay.Visibility = Visibility.Visible;
        Ui.AnimateIn(g, 0);
    }

    static TextBlock Wrap(string s, double size, Brush b)
    {
        var t = CareerKit.T(s, size, b);
        t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
        return t;
    }

    static void Pick(Border overlay, CareerState c, MarketEntry e, Action changed)
    {
        var p = new StackPanel();
        p.Children.Add(CareerKit.T("CONTRATAR " + e.Nick.ToUpper(), 32, Brushes.White));
        p.Children.Add(CareerKit.M(CareerKit.T(CareerKit.Name(e.TeamId) + "  ·  " + CareerKit.Money(e.Price), 18, CareerKit.Gold), 0, 0, 0, 12));
        p.Children.Add(CareerKit.T("Quem sai do seu time?", 20, CareerKit.Gray(200)));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 14) };
        // os 4 bots do meu time; o 5º (o humano) nao pode ser vendido
        foreach (var pl in CareerKit.Roster(c.MyTeam, c).Where(x => !CareerKit.IsHuman(x.Nick)).Take(4)) {
            var sp = new StackPanel { Width = 112 };
            var av = CareerKit.Avatar(pl.Nick, 56, c.MyTeam); av.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(av);
            sp.Children.Add(CareerKit.Center(CareerKit.T(pl.Nick, 19, Brushes.White)));
            sp.Children.Add(CareerKit.Center(CareerKit.T(CareerKit.IsAwp(pl) ? "AWP" : "Rifler", 13, CareerKit.Gray(150))));
            var card = new Border { Child = sp, CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 8, 6, 8), Margin = new Thickness(0, 0, 8, 0), Background = CareerKit.Row, BorderBrush = CareerKit.Argb(60, 255, 255, 255), BorderThickness = new Thickness(1) };
            string out1 = pl.Nick;
            CareerKit.Click(card, () => Confirm(overlay, c, e, out1, changed));
            row.Children.Add(card);
        }
        p.Children.Add(row);
        p.Children.Add(CareerKit.HRow(Ui.Button("Cancelar", 20, () => overlay.Visibility = Visibility.Collapsed)));
        Dialog(overlay, p);
    }

    static void Confirm(Border overlay, CareerState c, MarketEntry e, string outNick, Action changed)
    {
        var p = new StackPanel();
        p.Children.Add(CareerKit.T("CONFIRMAR TRANSFERÊNCIA", 30, Brushes.White));
        p.Children.Add(CareerKit.M(CareerKit.HRow(CareerKit.Avatar(e.Nick, 48, e.TeamId), CareerKit.M(CareerKit.T(e.Nick + " entra", 24, CareerKit.Win), 10, 0, 26, 0),
            CareerKit.Avatar(outNick, 48, c.MyTeam), CareerKit.M(CareerKit.T(outNick + " sai", 24, CareerKit.Lose), 10, 0, 0, 0)), 0, 10, 0, 10));
        long after = c.Money - e.Price;
        p.Children.Add(CareerKit.T("Custo: " + CareerKit.Money(e.Price) + "   ·   Saldo depois: " + CareerKit.Money(after), 19, after < 0 ? CareerKit.Lose : CareerKit.Gray(210)));
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
        CareerKit.AddButton(btns, Ui.Button("Sim, contratar", 22, () => {
            string msg;
            bool ok = CareerEngine.Buy(c, e.Nick, outNick, out msg);
            Result(overlay, ok, msg, ok ? changed : null);
        }));
        CareerKit.AddButton(btns, Ui.Button("Não", 22, () => overlay.Visibility = Visibility.Collapsed));
        p.Children.Add(btns);
        Dialog(overlay, p);
    }

    static void Result(Border overlay, bool ok, string msg, Action changed)
    {
        var p = new StackPanel();
        p.Children.Add(CareerKit.T(ok ? "CONTRATADO!" : "NÃO DEU", 34, ok ? CareerKit.Win : CareerKit.Lose));
        p.Children.Add(CareerKit.M(Wrap(msg ?? "", 20, Brushes.White), 0, 6, 0, 14));
        p.Children.Add(CareerKit.HRow(Ui.Button("OK", 22, () => { overlay.Visibility = Visibility.Collapsed; if (changed != null) changed(); })));
        Dialog(overlay, p);
    }

    // ---- amistosos: convidar times (podem recusar) + amistosos ja jogados
    public static FrameworkElement Friendlies(CareerState c, Action<SeriesState> play)
    {
        var status = CareerKit.T("Convide um time para um amistoso MD1. Não vale pontos no ranking.", 17, CareerKit.Gray(170));
        status.TextWrapping = TextWrapping.Wrap; status.TextTrimming = TextTrimming.None;
        var wrap = new WrapPanel();
        var rank = CareerEngine.Ranking(c) ?? new List<KeyValuePair<string, double>>();
        int i = 0;
        foreach (var kv in rank) {
            if (kv.Key == c.MyTeam) { i++; continue; }
            var t = Data.Find(kv.Key);
            if (t == null) { i++; continue; }
            int pos = kv.Value > 0 ? i + 1 : 0;
            string id = t.Id;
            var sp = new StackPanel();
            var logo = CareerKit.Logo(id, 46); logo.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(logo);
            sp.Children.Add(CareerKit.Center(CareerKit.T(t.Name, 16, Brushes.White)));
            sp.Children.Add(CareerKit.Center(CareerKit.T((pos > 0 ? "#" + pos + "  ·  " : "") + "Força " + t.Rating, 13, CareerKit.Gray(160))));
            double chance = CareerEngine.FriendlyChance(c, id);
            sp.Children.Add(CareerKit.Center(CareerKit.T("Chance de aceitar: " + (chance * 100).ToString("0") + "%", 13, chance >= 0.5 ? CareerKit.Win : chance >= 0.25 ? CareerKit.Gold : CareerKit.Lose)));
            var btn = Ui.Button("Convidar", 16, () => {
                string msg;
                var s = CareerEngine.InviteFriendly(c, id, out msg);
                if (s == null) {
                    status.Text = string.IsNullOrEmpty(msg) ? CareerKit.Name(id) + " recusou o convite." : msg;
                    status.Foreground = CareerKit.Lose;
                    return;
                }
                play(s);
            });
            btn.Padding = new Thickness(6, 1, 6, 1); btn.Margin = new Thickness(0, 5, 0, 0);
            sp.Children.Add(btn);
            var card = new Border { Width = 128, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(6, 8, 6, 8), Background = CareerKit.Row, CornerRadius = new CornerRadius(8), Child = sp };
            wrap.Children.Add(card);
            Ui.AnimateIn(card, i++);
        }
        var left = new DockPanel();
        var lh = new StackPanel();
        lh.Children.Add(CareerKit.Section("Convidar para amistoso"));
        lh.Children.Add(CareerKit.M(status, 0, 0, 0, 10));
        DockPanel.SetDock(lh, Dock.Top);
        left.Children.Add(lh);
        left.Children.Add(new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

        var right = new DockPanel();
        var rh = CareerKit.Section("Amistosos jogados");
        DockPanel.SetDock(rh, Dock.Top);
        right.Children.Add(rh);
        var list = new StackPanel();
        var mine = (c.Friendlies ?? new List<SeriesState>()).AsEnumerable().Reverse().ToList();
        int k = 0;
        foreach (var s in mine) {
            var row = (Border)CareerKit.ResultRow(s, c.MyTeam, s.Winner == null ? "não terminado · continuar" : "Amistoso · " + CareerKit.Bo(s), k++);
            var ss = s;
            if (s.Winner == null) CareerKit.Click(row, () => play(ss)); // amistoso interrompido: retoma
            list.Children.Add(row);
        }
        if (mine.Count == 0) list.Children.Add(CareerKit.T("Nenhum amistoso ainda.", 17, CareerKit.Gray(160)));
        right.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

        var lp = Ui.Glass(left); var rp = Ui.Glass(right);
        Ui.AnimateIn(lp, 0); Ui.AnimateIn(rp, 1);
        return CareerKit.Cols(new double[] { -1.6, 16, -1 }, lp, null, rp);
    }
}
