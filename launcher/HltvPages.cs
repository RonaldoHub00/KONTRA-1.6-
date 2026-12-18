// KONTRA 1.6 - paginas estilo HLTV da carreira: ranking mundial, MVP/EVPs + estatisticas,
// calendario da temporada e perfil do time (TeamProfilePage, abre de qualquer tela).
// C# 5 (csc do .NET Framework 4). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

static class HltvPages
{
    // ---- ranking mundial (duas colunas, meu time destacado) ---------------------
    public static FrameworkElement Ranking(CareerState c, Action<string> open)
    {
        var r = CareerEngine.Ranking(c) ?? new List<KeyValuePair<string, double>>();
        bool zero = r.All(kv => kv.Value <= 0);
        var head = CareerKit.HRow(CareerKit.Section("Ranking mundial — Temporada " + c.Season),
            CareerKit.M(CareerKit.T(zero ? "Começa zerado: os pontos vêm das colocações nos campeonatos." : "Pontos pelas colocações nos campeonatos da temporada. Clique num time para ver o perfil.", 15, CareerKit.Gray(160)), 16, 0, 0, 10));
        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        int half = (r.Count + 1) / 2;
        for (int k = 0; k < 2; k++) {
            var sp = new StackPanel();
            Grid.SetColumn(sp, k * 2);
            cols.Children.Add(sp);
            for (int i = k * half; i < Math.Min(r.Count, (k + 1) * half); i++) sp.Children.Add(RankRow(i, r[i], c.MyTeam, zero, open));
        }
        var root = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);
        root.Children.Add(new ScrollViewer { Content = cols, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        return root;
    }

    static FrameworkElement RankRow(int i, KeyValuePair<string, double> kv, string me, bool zero, Action<string> open)
    {
        var t = Data.Find(kv.Key);
        bool mine = kv.Key == me;
        var row = CareerKit.Cols(new double[] { 54, 34, -1, 0, 96, 28 },
            CareerKit.M(CareerKit.T("#" + (i + 1), 20, zero ? CareerKit.Gray(140) : Brushes.White), 10, 0, 0, 0),
            CareerKit.Logo(kv.Key, 22),
            CareerKit.M(CareerKit.T(CareerKit.Name(kv.Key), 18, mine ? CareerKit.Gold : Brushes.White), 6, 0, 6, 0),
            CareerKit.Flag(t == null ? null : t.Country, 16),
            CareerKit.M(CareerKit.T(kv.Value.ToString("0") + " pts", 16, kv.Value > 0 ? CareerKit.Gray(220) : CareerKit.Gray(120)), 0, 0, 10, 0),
            !zero && i < 3 && kv.Value > 0 ? CareerKit.Trophy(18, i + 1) : null);
        ((FrameworkElement)row.Children[4]).HorizontalAlignment = HorizontalAlignment.Right;
        var b = new Border {
            Height = 24, Margin = new Thickness(0, 0, 0, 1), Child = row, CornerRadius = new CornerRadius(3),
            Background = mine ? CareerKit.Argb(235, 70, 62, 38) : i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt,
            BorderBrush = mine ? CareerKit.Gold : Brushes.Transparent, BorderThickness = new Thickness(3, 0, 0, 0)
        };
        string id = kv.Key;
        CareerKit.Click(b, () => open(id));
        Ui.AnimateIn(b, i);
        return b;
    }

    // ---- MVP + EVPs do evento e tabela de melhores jogadores --------------------
    public static FrameworkElement Stats(CareerState c, EventState ev)
    {
        var totals = CareerEngine.EventTotals(ev) ?? new List<PlayerStat>();
        var left = new StackPanel();
        left.Children.Add(CareerKit.Section("MVP e EVPs"));
        if (ev.Mvp == null) {
            var t = CareerKit.T("O MVP e os EVPs (jogadores de destaque) são anunciados quando o evento acaba.", 19, CareerKit.Gray(170));
            t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
            left.Children.Add(t);
        } else {
            left.Children.Add(Card(Find(totals, ev.Mvp), true));
            var ug = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
            int i = 1;
            foreach (var n in ev.Evps.Take(6)) {
                var card = Card(Find(totals, n), false);
                ug.Children.Add(card);
                Ui.AnimateIn(card, i++);
            }
            left.Children.Add(ug);
        }

        var holder = new Border();
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        Action<bool> show = null;
        show = season => {
            tabs.Children.Clear();
            tabs.Children.Add(CareerKit.Tab("Evento", !season, () => show(false)));
            tabs.Children.Add(CareerKit.Tab("Temporada", season, () => show(true)));
            holder.Child = Table(season ? CareerEngine.PlayerTotals(c, null) : totals, 14, c.MyTeam);
        };
        show(false);
        var right = new StackPanel();
        right.Children.Add(CareerKit.HRow(CareerKit.Section("Melhores jogadores"), CareerKit.M(tabs, 14, 0, 0, 10)));
        right.Children.Add(holder);

        var lp = Ui.Glass(left); var rp = Ui.Glass(right);
        lp.VerticalAlignment = VerticalAlignment.Top; rp.VerticalAlignment = VerticalAlignment.Top;
        Ui.AnimateIn(lp, 0); Ui.AnimateIn(rp, 1);
        return CareerKit.Cols(new double[] { 470, 18, -1 }, lp, null, rp);
    }

    static PlayerStat Find(List<PlayerStat> totals, string nick)
    {
        return totals.FirstOrDefault(p => p.Nick == nick) ?? new PlayerStat { Nick = nick };
    }

    // Cartao de jogador estilo HLTV: avatar, nick grande, nome real, pais, time e rating
    static FrameworkElement Card(PlayerStat st, bool mvp)
    {
        var pl = CareerKit.FindPlayer(st.Nick, st.Team);
        string team = st.Team ?? (pl == null ? null : Data.Teams.Where(t => t.Players != null && t.Players.Contains(pl)).Select(t => t.Id).FirstOrDefault());
        var meta = CareerKit.HRow(CareerKit.Flag(pl == null ? null : pl.Country, mvp ? 18 : 14), CareerKit.M(CareerKit.Logo(team, mvp ? 22 : 16), 6, 0, 4, 0),
            CareerKit.T(mvp ? CareerKit.Name(team) : "", 16, CareerKit.Gray(190)));
        var rating = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        rating.Children.Add(CareerKit.Center(CareerKit.T(st.Maps > 0 ? st.Rating.ToString("0.00") : "—", mvp ? 50 : 26, Brushes.White)));
        rating.Children.Add(CareerKit.Center(CareerKit.T("RATING", mvp ? 13 : 11, CareerKit.Gray(150))));
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(mvp ? 16 : 8, 0, 8, 0) };
        info.Children.Add(mvp ? (UIElement)CareerKit.HRow(CareerKit.Trophy(20, 1), CareerKit.M(CareerKit.T("MVP", 18, CareerKit.Gold), 6, 0, 0, 0)) : CareerKit.T("EVP", 12, CareerKit.Gold));
        info.Children.Add(CareerKit.T(st.Nick ?? "?", mvp ? 40 : 21, Brushes.White));
        if (mvp) info.Children.Add(CareerKit.T(pl == null ? "" : pl.Name, 16, CareerKit.Gray(170)));
        info.Children.Add(CareerKit.M(meta, 0, mvp ? 6 : 2, 0, 0));
        var g = CareerKit.Cols(new double[] { 0, -1, 0 }, CareerKit.Avatar(st.Nick, mvp ? 96 : 44), info, rating);
        g.ToolTip = (pl == null ? st.Nick : pl.Nick + " — " + pl.Name) + (st.Maps > 0 ? "\n" + st.Maps + " mapas · " + st.Kills + "-" + st.Deaths : "");
        return new Border {
            Child = g, CornerRadius = new CornerRadius(mvp ? 10 : 7), Padding = new Thickness(mvp ? 14 : 8), Margin = new Thickness(0, 0, mvp ? 0 : 8, 8),
            Background = mvp ? (Brush)new LinearGradientBrush(Color.FromArgb(235, 74, 62, 30), Color.FromArgb(235, 30, 34, 42), 0) : CareerKit.Row,
            BorderBrush = mvp ? CareerKit.Gold : CareerKit.Argb(60, 255, 255, 255), BorderThickness = new Thickness(mvp ? 2 : 1)
        };
    }

    static readonly double[] TableCols = { 34, -1, 150, 54, 78, 54, 66 };

    static FrameworkElement Table(List<PlayerStat> list, int max, string me)
    {
        var sp = new StackPanel();
        var h = new[] { "#", "JOGADOR", "TIME", "MAPAS", "K-D", "+/-", "RATING" }.Select(x => (UIElement)CareerKit.T(x, 13, CareerKit.Gray(150))).ToArray();
        sp.Children.Add(new Border { Height = 24, Padding = new Thickness(6, 0, 6, 0), Child = CareerKit.Cols(TableCols, h) });
        var rows = (list ?? new List<PlayerStat>()).Where(p => p.Maps > 0).OrderByDescending(p => p.Rating).Take(max).ToList();
        if (rows.Count == 0) sp.Children.Add(CareerKit.M(CareerKit.T("Nenhum mapa jogado ainda.", 19, CareerKit.Gray(150)), 6, 8, 0, 0));
        for (int i = 0; i < rows.Count; i++) {
            var p = rows[i];
            var pl = CareerKit.FindPlayer(p.Nick, p.Team);
            int diff = p.Kills - p.Deaths;
            var row = CareerKit.Cols(TableCols,
                CareerKit.T((i + 1).ToString(), 16, CareerKit.Gray(160)),
                CareerKit.HRow(CareerKit.Flag(pl == null ? null : pl.Country, 15), CareerKit.M(CareerKit.T(p.Nick, 18, p.Team == me ? CareerKit.Gold : Brushes.White), 7, 0, 0, 0)),
                CareerKit.HRow(CareerKit.Logo(p.Team, 18), CareerKit.M(CareerKit.T(CareerKit.Name(p.Team), 15, CareerKit.Gray(190)), 6, 0, 0, 0)),
                CareerKit.T(p.Maps.ToString(), 16, CareerKit.Gray(200)),
                CareerKit.T(p.Kills + "-" + p.Deaths, 16, CareerKit.Gray(200)),
                CareerKit.T((diff > 0 ? "+" : "") + diff, 16, diff > 0 ? CareerKit.Win : diff < 0 ? CareerKit.Lose : CareerKit.Gray(200)),
                CareerKit.T(p.Rating.ToString("0.00"), 18, CareerKit.RatingBrush(p.Rating)));
            var b = new Border { Height = 28, Margin = new Thickness(0, 0, 0, 1), Padding = new Thickness(6, 0, 6, 0), Background = i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt, Child = row };
            sp.Children.Add(b);
            Ui.AnimateIn(b, i);
        }
        return sp;
    }

    // ---- calendario da temporada --------------------------------------------------
    public static FrameworkElement Calendar(CareerState c)
    {
        var sp = new StackPanel();
        sp.Children.Add(CareerKit.Section("Calendário — Temporada " + c.Season));
        for (int i = 0; i < c.Events.Count; i++) {
            var ev = c.Events[i];
            bool cur = i == c.EventIndex, done = ev.Champion != null && ev.Placement.Count > 0;
            FrameworkElement status;
            if (done) {
                int p;
                ev.Placement.TryGetValue(c.MyTeam, out p);
                var mine = CareerKit.HRow(CareerKit.T("Você: " + (p > 0 ? CareerKit.Placement(p) : "—"), 16, p == 1 ? CareerKit.Gold : p > 0 && p <= 4 ? Brushes.White : CareerKit.Gray(170)));
                if (p >= 1 && p <= 3) mine.Children.Insert(0, CareerKit.M(CareerKit.Trophy(18, p), 0, 0, 6, 0));
                status = CareerKit.Cols(new double[] { -1, 150 },
                    CareerKit.HRow(CareerKit.Logo(ev.Champion, 20), CareerKit.M(CareerKit.T("Campeão: " + CareerKit.Name(ev.Champion), 16, CareerKit.Gray(210)), 6, 0, 0, 0)), mine);
            } else status = CareerKit.T(cur ? "EM ANDAMENTO" : i < c.EventIndex ? "—" : "A disputar", 16, cur ? CareerKit.Gold : CareerKit.Gray(130));
            var row = CareerKit.Cols(new double[] { 40, 170, -1, 200, 380 },
                CareerKit.M(CareerKit.T((i + 1).ToString(), 18, CareerKit.Gray(150)), 10, 0, 0, 0),
                CareerKit.Brand(CareerKit.BrandOf(ev), 22),
                CareerKit.T(ev.Name, 20, ev.IsMajor ? CareerKit.Gold : Brushes.White),
                CareerKit.T(CareerKit.TierText(ev) + "  ·  " + ev.Teams.Count + " times", 15, CareerKit.Gray(160)),
                status);
            var b = new Border {
                Height = 32, Margin = new Thickness(0, 0, 0, 2), CornerRadius = new CornerRadius(3), Child = row,
                Background = cur ? CareerKit.Argb(235, 70, 62, 38) : i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt,
                BorderBrush = cur ? CareerKit.Gold : Brushes.Transparent, BorderThickness = new Thickness(3, 0, 0, 0)
            };
            if (i > c.EventIndex) row.Opacity = 0.75;
            sp.Children.Add(b);
            Ui.AnimateIn(b, i);
        }
        return new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    }
}

// ---- perfil do time estilo HLTV (c = null fora da carreira: sem ranking/resultados)
public class TeamProfilePage : Grid
{
    public TeamProfilePage(string teamId, CareerState c)
    {
        var prev = Nav.Current; // "Voltar" devolve a tela que abriu o perfil
        Ui.Decorate(this, null, null);
        var body = Body(teamId, c);
        body.Margin = new Thickness(30, 76, 30, 18);
        Children.Add(body);
        var back = Ui.Button("Voltar", 20, () => { if (prev != null) Nav.Go(prev); else Nav.Home(); });
        back.MinWidth = 120;
        var top = CareerKit.HRow(back, CareerKit.M(CareerKit.T("PERFIL DO TIME", 30, Brushes.White), 18, 0, 0, 0));
        top.Margin = new Thickness(30, 18, 0, 0); top.HorizontalAlignment = HorizontalAlignment.Left; top.VerticalAlignment = VerticalAlignment.Top;
        Children.Add(top);
    }

    internal static FrameworkElement Body(string id, CareerState c)
    {
        var t = Data.Find(id);
        var players = t == null || t.Players == null ? new List<Player>() : t.Players;

        // cabecalho: logo, nome, pais e numeros da temporada
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };
        info.Children.Add(CareerKit.T(CareerKit.Name(id), 46, Brushes.White));
        info.Children.Add(CareerKit.HRow(CareerKit.Flag(t == null ? null : t.Country, 22), CareerKit.M(CareerKit.T(CareerKit.CountryName(t == null ? null : t.Country), 19, CareerKit.Gray(190)), 8, 0, 0, 0)));
        var tiles = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (c != null) {
            double pts;
            int pos = CareerKit.RankOf(c, id, out pts);
            int titles = c.Events.Count(e => e.Champion == id);
            tiles.Children.Add(Tile("Ranking mundial", pos > 0 ? "#" + pos : "—"));
            tiles.Children.Add(Tile("Pontos", pts.ToString("0")));
            tiles.Children.Add(Tile("Títulos (T" + c.Season + ")", titles.ToString()));
        }
        tiles.Children.Add(Tile("Força", t == null ? "—" : t.Rating.ToString()));
        var header = Ui.Glass(CareerKit.Cols(new double[] { 0, -1, 0 }, CareerKit.Logo(id, 96), info, tiles));

        // elenco: cartoes com avatar, nick, nome, pais e rating da temporada
        var stats = c == null ? new List<PlayerStat>() : (CareerEngine.PlayerTotals(c, id) ?? new List<PlayerStat>());
        var roster = new UniformGrid { Columns = 5, Margin = new Thickness(0, 12, 0, 0) };
        int i = 0;
        foreach (var p in players) {
            var st = stats.FirstOrDefault(x => string.Equals(x.Nick, p.Nick, StringComparison.OrdinalIgnoreCase));
            var sp = new StackPanel();
            var av = CareerKit.Avatar(p.Nick, 62); av.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(av);
            sp.Children.Add(CareerKit.Center(CareerKit.T(p.Nick, 24, Brushes.White)));
            sp.Children.Add(CareerKit.Center(CareerKit.T(p.Name, 14, CareerKit.Gray(165))));
            bool has = st != null && st.Maps > 0;
            var meta = CareerKit.HRow(CareerKit.Flag(p.Country, 16), CareerKit.M(CareerKit.T(has ? "Rating " + st.Rating.ToString("0.00") : "Rating —", 16, has ? CareerKit.RatingBrush(st.Rating) : CareerKit.Gray(140)), 7, 0, 0, 0));
            meta.HorizontalAlignment = HorizontalAlignment.Center; meta.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(meta);
            var card = new Border { Child = sp, CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 10, 8, 10), Margin = new Thickness(i == 0 ? 0 : 6, 0, i == 4 ? 0 : 6, 0), Background = CareerKit.Row, BorderBrush = CareerKit.Argb(60, 255, 255, 255), BorderThickness = new Thickness(1) };
            if (has) card.ToolTip = st.Maps + " mapas · " + st.Kills + "-" + st.Deaths;
            roster.Children.Add(card);
            Ui.AnimateIn(card, ++i);
        }
        FrameworkElement rosterEl = roster;
        if (players.Count == 0) rosterEl = CareerKit.M(CareerKit.T("Elenco não cadastrado (kontra\\teams.json).", 18, CareerKit.Gray(160)), 0, 12, 0, 0);

        // conquistas e resultados recentes (so dentro de uma carreira)
        var ach = new StackPanel();
        var res = new StackPanel();
        if (c == null) {
            ach.Children.Add(CareerKit.Section("Conquistas"));
            ach.Children.Add(CareerKit.T("Abra pelo modo carreira para ver ranking, conquistas e resultados.", 17, CareerKit.Gray(160)));
        } else {
            ach.Children.Add(CareerKit.Section("Conquistas — Temporada " + c.Season));
            var won = c.Events.Where(e => e.Placement.ContainsKey(id)).OrderBy(e => e.Placement[id]).Take(5).ToList();
            if (won.Count == 0) ach.Children.Add(CareerKit.T("Nenhum evento concluído ainda.", 17, CareerKit.Gray(160)));
            int k = 0;
            foreach (var e in won) {
                int p = e.Placement[id];
                var row = CareerKit.Cols(new double[] { 28, 0, -1, 0 },
                    p <= 3 ? CareerKit.Trophy(20, p) : null,
                    CareerKit.M(CareerKit.Brand(CareerKit.BrandOf(e), 20), 0, 0, 10, 0),
                    CareerKit.T(e.Name, 17, Brushes.White),
                    CareerKit.M(CareerKit.T(CareerKit.Placement(p), 17, p == 1 ? CareerKit.Gold : CareerKit.Gray(200)), 8, 0, 8, 0));
                ach.Children.Add(new Border { Height = 30, Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(4, 0, 0, 0), Background = k++ % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt, Child = row });
            }
            res.Children.Add(CareerKit.Section("Resultados recentes"));
            var recent = new List<FrameworkElement>();
            foreach (var e in c.Events)
                foreach (var s in e.Swiss.Concat(e.Playoffs).Where(s => s.Winner != null && (s.A == id || s.B == id)))
                    recent.Add(CareerKit.ResultRow(s, id, e.Name, 0));
            recent.Reverse();
            for (int j = 0; j < Math.Min(5, recent.Count); j++) {
                ((Border)recent[j]).Background = j % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt;
                res.Children.Add(recent[j]);
            }
            if (recent.Count == 0) res.Children.Add(CareerKit.T("Nenhuma partida jogada ainda.", 17, CareerKit.Gray(160)));
        }
        var ap = Ui.Glass(ach);
        if (c == null) ap.VerticalAlignment = VerticalAlignment.Top;
        var bottom = c == null ? CareerKit.Cols(new double[] { -1 }, ap) : CareerKit.Cols(new double[] { -1, 14, -1 }, ap, null, Ui.Glass(res));
        bottom.Margin = new Thickness(0, 12, 0, 0);

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top); DockPanel.SetDock(rosterEl, Dock.Top);
        root.Children.Add(header); root.Children.Add(rosterEl); root.Children.Add(bottom);
        Ui.AnimateIn(header, 0); Ui.AnimateIn(bottom, 6);
        return root;
    }

    static FrameworkElement Tile(string label, string value)
    {
        var sp = new StackPanel { Margin = new Thickness(26, 0, 6, 0), MinWidth = 90 };
        sp.Children.Add(CareerKit.Center(CareerKit.T(label.ToUpper(), 13, CareerKit.Gray(150))));
        sp.Children.Add(CareerKit.Center(CareerKit.T(value, 34, Brushes.White)));
        return sp;
    }
}
