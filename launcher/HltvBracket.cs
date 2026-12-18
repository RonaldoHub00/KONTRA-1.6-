// KONTRA 1.6 - chave do evento no estilo HLTV: fase suica (grafico do Major) e playoffs.
// C# 5 (csc do .NET Framework 4). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

public class BracketView : Grid
{
    readonly EventState ev;
    readonly string me;
    readonly StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border body = new Border { Margin = new Thickness(0, 42, 0, 0) };

    public BracketView(EventState ev, string me)
    {
        this.ev = ev; this.me = me;
        Children.Add(tabs);
        Children.Add(body);
        SetTab(ev.Playoffs.Count > 0);
    }

    void SetTab(bool po)
    {
        tabs.Children.Clear();
        tabs.Children.Add(CareerKit.Tab("Fase suíça", !po, () => SetTab(false)));
        tabs.Children.Add(CareerKit.Tab("Playoffs", po, () => SetTab(true)));
        var v = new Viewbox { StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Child = po ? Playoffs() : Swiss() };
        body.Child = v;
        Ui.AnimateIn(v, 0);
    }

    // ---- fase suica ---------------------------------------------------------------
    // Colunas de partidas por campanha; os quadros 3:x / x:3 ficam a direita, como no grafico da HLTV
    static readonly string[][] Columns = {
        new[] { "0:0" }, new[] { "1:0", "0:1" }, new[] { "2:0", "1:1", "0:2" }, new[] { "2:1", "1:2" }, new[] { "2:2" },
    };

    static readonly Brush WinLine = CareerKit.Argb(200, 98, 196, 96);
    static readonly Brush LoseLine = CareerKit.Argb(200, 222, 82, 74);

    // Times esperados com a campanha w:l num suico de n times (cada rodada divide cada grupo ao meio)
    static int Expected(int n, int w, int l)
    {
        if (w == 3) return Expected(n, 2, l) / 2;
        if (l == 3) return Expected(n, w, 2) / 2;
        int k = w + l, comb = 1;
        for (int i = 1; i <= w; i++) comb = comb * (k - w + i) / i;
        return n * comb >> k;
    }

    UIElement Swiss()
    {
        int n = ev.Teams.Count;
        bool big = n > 16;
        double rowH = big ? 26 : 34, boxW = big ? 128 : 150, gapX = big ? 38 : 46, gapY = 12, termW = big ? 124 : 136;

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

        // monta os blocos e mede (as posicoes saem dos tamanhos reais)
        var el = new Dictionary<string, FrameworkElement>();
        foreach (var col in Columns) foreach (var key in col) {
            List<SeriesState> list;
            if (!groups.TryGetValue(key, out list)) list = new List<SeriesState>();
            el[key] = Group(key, list, Math.Max(list.Count, Math.Max(1, Expected(n, key[0] - '0', key[2] - '0') / 2)), boxW, rowH);
        }
        double wide = 2 * boxW + gapX;
        el["3:0"] = Term(new[] { "3:0" }, rec, n, true, true, wide, rowH);
        el["0:3"] = Term(new[] { "0:3" }, rec, n, false, true, wide, rowH);
        el["3:x"] = Term(new[] { "3:1", "3:2" }, rec, n, true, false, termW, rowH);
        el["x:3"] = Term(new[] { "1:3", "2:3" }, rec, n, false, false, termW, rowH);
        foreach (var e in el.Values) e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Func<string, double> h = k => el[k].DesiredSize.Height;
        Func<string[], double> stack = ks => ks.Sum(k => h(k)) + gapY * (ks.Length - 1);

        double H = 0;
        for (int c = 0; c < Columns.Length; c++) H = Math.Max(H, stack(Columns[c]) + (c == 3 ? h("3:0") + h("0:3") + 2 * gapY : 0));
        H = Math.Max(H, h("3:x") + h("x:3") + 3 * gapY);
        double x5 = Columns.Length * (boxW + gapX);
        var cv = new Canvas { Width = x5 + el["3:x"].DesiredSize.Width, Height = H };

        var pos = new Dictionary<string, Rect>();
        Action<string, double, double> put = (k, x, y) => pos[k] = new Rect(x, y, el[k].DesiredSize.Width, h(k));
        for (int c = 0; c < Columns.Length; c++) {
            double x = c * (boxW + gapX);
            double y = c == 3 ? h("3:0") + gapY + (H - h("3:0") - h("0:3") - 2 * gapY - stack(Columns[c])) / 2 : (H - stack(Columns[c])) / 2;
            foreach (var k in Columns[c]) { put(k, x, y); y += h(k) + gapY; }
        }
        put("3:0", 3 * (boxW + gapX), 0);
        put("0:3", 3 * (boxW + gapX), H - h("0:3"));
        put("3:x", x5, 0);
        put("x:3", x5, H - h("x:3"));

        // conexoes pontilhadas: verde = caminho do vencedor, vermelho = do perdedor
        Func<string, double, Point> entry = (k, f) => new Point(pos[k].Left, pos[k].Top + pos[k].Height * f);
        foreach (var col in Columns) foreach (var k in col) {
            int w = k[0] - '0', l = k[2] - '0';
            var r = pos[k];
            Point pw = new Point(r.Right, r.Top + r.Height * 0.35), pl = new Point(r.Right, r.Top + r.Height * 0.65);
            string tw = (w + 1) + ":" + l, tl = w + ":" + (l + 1);
            Point ew = w + 1 < 3 ? entry(tw, 0.5) : l == 0 ? entry("3:0", 0.5) : entry("3:x", l == 1 ? 0.3 : 0.7);
            Point el2 = l + 1 < 3 ? entry(tl, 0.5) : w == 0 ? entry("0:3", 0.5) : entry("x:3", w == 1 ? 0.7 : 0.3);
            Dotted(cv, pw, ew, WinLine);
            Dotted(cv, pl, el2, LoseLine);
        }
        foreach (var kv in pos) {
            Canvas.SetLeft(el[kv.Key], kv.Value.Left);
            Canvas.SetTop(el[kv.Key], kv.Value.Top);
            cv.Children.Add(el[kv.Key]);
        }
        return cv;
    }

    static void Dotted(Canvas cv, Point a, Point b, Brush br)
    {
        cv.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = br, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 0.5, 2.5 }, StrokeDashCap = PenLineCap.Round });
    }

    static int[] Rec(Dictionary<string, int[]> rec, string id)
    {
        int[] r;
        if (!rec.TryGetValue(id, out r)) rec[id] = r = new int[2];
        return r;
    }

    // Grupo de uma campanha: rotulo pequeno em cima + caixa escura com as partidas "logo vs logo"
    FrameworkElement Group(string key, List<SeriesState> list, int slots, double w, double rowH)
    {
        var p = new StackPanel { Width = w };
        p.Children.Add(CareerKit.Center(CareerKit.T(key, 15, CareerKit.Gray(200))));
        var sp = new StackPanel();
        for (int i = 0; i < slots; i++) {
            FrameworkElement row = i < list.Count ? Match(list[i], rowH) : Empty(rowH);
            if (i > 0) row.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(row);
        }
        p.Children.Add(new Border { CornerRadius = new CornerRadius(7), Background = CareerKit.Box, BorderBrush = CareerKit.Argb(90, 255, 255, 255), BorderThickness = new Thickness(1), Padding = new Thickness(4), Child = sp });
        return p;
    }

    FrameworkElement Match(SeriesState s, double rowH)
    {
        var vs = CareerKit.Center(CareerKit.T("vs", rowH * 0.45, CareerKit.Gray(140)));
        var a = Side(s, s.A, rowH - 8); a.HorizontalAlignment = HorizontalAlignment.Right;
        var b = Side(s, s.B, rowH - 8); b.HorizontalAlignment = HorizontalAlignment.Left;
        var g = CareerKit.Cols(new double[] { -1, rowH * 1.1, -1 }, a, vs, b);
        bool mine = s.A == me || s.B == me;
        return new Border {
            Height = rowH, CornerRadius = new CornerRadius(4), Child = g, ToolTip = CareerKit.Tip(s),
            Background = mine ? CareerKit.Argb(235, 66, 60, 40) : CareerKit.Row,
            BorderBrush = mine ? CareerKit.Gold : Brushes.Transparent, BorderThickness = new Thickness(1)
        };
    }

    // Logo do lado: vencedor com traco verde embaixo, perdedor apagado
    static FrameworkElement Side(SeriesState s, string id, double logo)
    {
        var l = CareerKit.Logo(id, logo);
        var b = new Border { Child = l, BorderThickness = new Thickness(0, 0, 0, 2), BorderBrush = Brushes.Transparent, Padding = new Thickness(0, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center };
        if (s.Winner != null) {
            if (s.Winner == id) b.BorderBrush = CareerKit.Win; else b.Opacity = 0.28;
        }
        return b;
    }

    static FrameworkElement Empty(double rowH)
    {
        return new Border { Height = rowH, CornerRadius = new CornerRadius(4), Background = CareerKit.Argb(120, 40, 46, 56), Child = CareerKit.Center(CareerKit.T("a definir", 12, CareerKit.Gray(110))) };
    }

    // Quadro verde (classificados) ou vermelho (eliminados); varias campanhas = varias subcolunas
    FrameworkElement Term(string[] keys, Dictionary<string, int[]> rec, int n, bool win, bool row, double w, double rowH)
    {
        var cols = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var key in keys) {
            int kw = key[0] - '0', kl = key[2] - '0';
            var teams = rec.Where(kv => kv.Value[0] == kw && kv.Value[1] == kl).Select(kv => kv.Key).ToList();
            int slots = Math.Max(teams.Count, Expected(n, kw, kl));
            var p = new StackPanel { Width = w, Margin = new Thickness(key == keys[0] ? 0 : 8, 0, 0, 0) };
            p.Children.Add(CareerKit.Center(CareerKit.T(key + (row ? (win ? "   CLASSIFICADOS" : "   ELIMINADOS") : ""), row ? 17 : 16, Brushes.White)));
            Panel list = row ? (Panel)new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) } : new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            for (int i = 0; i < slots; i++) {
                string id = i < teams.Count ? teams[i] : null;
                if (row) {
                    list.Children.Add(CareerKit.M(id == null ? Hole(rowH) : CareerKit.Logo(id, rowH), 5, 2, 5, 2));
                } else {
                    var line = CareerKit.Cols(new double[] { rowH, -1 }, id == null ? Hole(rowH - 6) : CareerKit.Logo(id, rowH - 6),
                        CareerKit.M(CareerKit.T(id == null ? "—" : CareerKit.Name(id), 14, id == me ? CareerKit.Gold : Brushes.White), 6, 0, 0, 0));
                    list.Children.Add(new Border { Height = rowH, Margin = new Thickness(0, i == 0 ? 0 : 3, 0, 0), CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, 4, 0), Background = CareerKit.Argb(70, 0, 0, 0), Child = line });
                }
            }
            p.Children.Add(list);
            cols.Children.Add(p);
        }
        return new Border {
            CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 4, 7, 7), Child = cols, BorderThickness = new Thickness(1.5),
            Background = win ? CareerKit.Argb(215, 30, 96, 46) : CareerKit.Argb(215, 118, 32, 32),
            BorderBrush = win ? CareerKit.Win : CareerKit.Lose
        };
    }

    static FrameworkElement Hole(double size)
    {
        return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = CareerKit.Argb(50, 255, 255, 255), VerticalAlignment = VerticalAlignment.Center };
    }

    // ---- playoffs -----------------------------------------------------------------
    UIElement Playoffs()
    {
        var stages = ev.IsMajor ? new[] { "r16", "qf", "sf", "final" } : new[] { "qf", "sf", "final" };
        int first = ev.IsMajor ? 8 : 4;
        double boxW = 236, rowH = 28, sH = rowH * 2 + 3, colW = boxW + 58, top = 34;
        double H = Math.Max(450, top + first * (sH + 20));
        var cv = new Canvas { Width = stages.Length * colW - 58, Height = H };
        double fy = 0, fx = 0;
        for (int r = 0; r < stages.Length; r++) {
            // a lista do motor ja esta na ordem da chave: series 2i e 2i+1 se cruzam na rodada seguinte
            var list = ev.Playoffs.Where(p => p.Stage == stages[r]).ToList();
            int cnt = first >> r;
            double x = r * colW;
            var head = CareerKit.T(CareerKit.Stage(stages[r]).ToUpper() + "  ·  MD3", 15, CareerKit.Gray(170));
            Canvas.SetLeft(head, x); Canvas.SetTop(head, 0);
            cv.Children.Add(head);
            for (int i = 0; i < cnt; i++) {
                double y = top + (i + 0.5) * (H - top) / cnt;
                if (r > 0) {
                    double px = x - colW + boxW, mx = px + (x - px) / 2;
                    double y1 = top + (2 * i + 0.5) * (H - top) / (2 * cnt), y2 = top + (2 * i + 1.5) * (H - top) / (2 * cnt);
                    cv.Children.Add(new Polyline { Stroke = CareerKit.LineBr, StrokeThickness = 2, Points = new PointCollection { new Point(px, y1), new Point(mx, y1), new Point(mx, y2), new Point(px, y2) } });
                    cv.Children.Add(new Line { Stroke = CareerKit.LineBr, StrokeThickness = 2, X1 = mx, Y1 = y, X2 = x, Y2 = y });
                }
                Place(cv, Series(i < list.Count ? list[i] : null, boxW, rowH), x, y - sH / 2);
                fy = y; fx = x;
            }
        }

        // campeao acima da final
        string champ = ev.Champion;
        var cp = CareerKit.HRow(CareerKit.Trophy(38, 1), CareerKit.M(CareerKit.Logo(champ, 38), 10, 0, 10, 0),
            new StackPanel { Children = { CareerKit.T("CAMPEÃO", 14, CareerKit.Gold), CareerKit.T(champ == null ? "A definir" : CareerKit.Name(champ), 22, Brushes.White) } });
        var cb = new Border { Width = boxW, CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 10, 8), Background = CareerKit.Argb(230, 58, 50, 28), BorderBrush = CareerKit.Gold, BorderThickness = new Thickness(1), Child = cp };
        Place(cv, cb, fx, fy - sH / 2 - 86);

        // disputa de 3o lugar embaixo da final
        var third = ev.Playoffs.FirstOrDefault(p => p.Stage == "third");
        double ty = fy + sH / 2 + 36;
        cv.Children.Add(new Rectangle { Width = boxW, Height = 1, Fill = CareerKit.LineBr });
        Canvas.SetLeft(cv.Children[cv.Children.Count - 1], fx); Canvas.SetTop(cv.Children[cv.Children.Count - 1], ty - 8);
        Place(cv, CareerKit.T("DISPUTA DE 3º LUGAR  ·  MD3", 15, CareerKit.Gray(170)), fx, ty);
        Place(cv, Series(third, boxW, rowH), fx, ty + 24);
        return cv;
    }

    static void Place(Canvas cv, UIElement e, double x, double y)
    {
        Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
        cv.Children.Add(e);
    }

    // Serie de playoff: duas linhas (barra verde/vermelha, logo, nome, mapas vencidos)
    FrameworkElement Series(SeriesState s, double w, double rowH)
    {
        int[] wins = s == null ? new[] { 0, 0 } : CareerKit.Wins(s);
        bool done = s != null && s.Winner != null;
        var sp = new StackPanel();
        for (int k = 0; k < 2; k++) {
            string id = s == null ? null : (k == 0 ? s.A : s.B);
            bool won = done && s.Winner == id;
            var bar = new Rectangle { Fill = !done ? CareerKit.Gray(80) : won ? CareerKit.Win : CareerKit.Lose };
            var logo = CareerKit.M(CareerKit.Logo(id, rowH - 8), 7, 0, 7, 0);
            var name = CareerKit.T(id == null ? "A definir" : CareerKit.Name(id), 17, id == null ? CareerKit.Gray(120) : id == me ? CareerKit.Gold : Brushes.White);
            var sc = new Border {
                Background = CareerKit.Argb(110, 0, 0, 0),
                Child = CareerKit.Center(CareerKit.T(s == null || s.Maps.Count == 0 ? "-" : wins[k].ToString(), 18, done && !won ? CareerKit.Gray(140) : Brushes.White))
            };
            if (done && !won) { logo.Opacity = 0.45; name.Opacity = 0.5; }
            sp.Children.Add(new Border { Height = rowH, Child = CareerKit.Cols(new double[] { 4, 0, -1, 34 }, bar, logo, name, sc) });
            if (k == 0) sp.Children.Add(new Rectangle { Height = 1, Fill = CareerKit.Argb(120, 0, 0, 0) });
        }
        bool mine = s != null && (s.A == me || s.B == me);
        var b = new Border { Width = w, Background = CareerKit.Row, Child = sp, BorderThickness = new Thickness(1), BorderBrush = mine ? CareerKit.Gold : CareerKit.Argb(70, 255, 255, 255) };
        if (s != null && s.Maps.Count > 0) b.ToolTip = CareerKit.Tip(s);
        return b;
    }
}
