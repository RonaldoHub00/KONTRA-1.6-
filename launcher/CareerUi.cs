// KONTRA 1.6 - telas da carreira no estilo HLTV: saves, hub com abas, veto, partida e resumo.
// A logica fica no CareerEngine (Career.cs); aqui so desenho e fluxo de telas.
// Chave (suico + playoffs) em HltvBracket.cs; ranking, estatisticas, calendario e perfil do time em HltvPages.cs.
// C# 5 (csc do .NET Framework 4: sem $"", sem ?., sem =>-membros). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

// ---- pecas visuais das telas da carreira (linhas compactas estilo HLTV) ------
static class CareerKit
{
    public static readonly Random Rng = new Random();
    public static readonly Brush Gold = Rgb(232, 186, 74);
    public static readonly Brush Win = Rgb(98, 196, 96);
    public static readonly Brush Lose = Rgb(222, 82, 74);
    public static readonly Brush Row = Argb(235, 40, 46, 56);
    public static readonly Brush RowAlt = Argb(235, 32, 37, 46);
    public static readonly Brush Box = Argb(225, 22, 26, 33);
    public static readonly Brush LineBr = Rgb(84, 96, 112);

    public static Brush Rgb(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }
    public static Brush Argb(byte a, byte r, byte g, byte b) { return new SolidColorBrush(Color.FromArgb(a, r, g, b)); }
    public static Brush Gray(byte v) { return Rgb(v, v, v); }

    // Texto de linha: centrado na vertical e cortado com "..." se faltar espaco
    public static TextBlock T(string s, double size, Brush b)
    {
        var t = Ui.Text(s, size, b);
        t.VerticalAlignment = VerticalAlignment.Center;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        return t;
    }

    public static TextBlock Center(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; return t; }

    public static E M<E>(E e, double l, double t, double r, double b) where E : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }

    public static StackPanel HRow(params UIElement[] els)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var e in els) {
            var f = e as FrameworkElement;
            if (f != null) f.VerticalAlignment = VerticalAlignment.Center;
            p.Children.Add(e);
        }
        return p;
    }

    // Grid de uma linha: largura > 0 fixa, 0 = Auto, < 0 = proporcional (*)
    public static Grid Cols(double[] w, params UIElement[] cells)
    {
        var g = new Grid();
        foreach (var x in w)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = x > 0 ? new GridLength(x) : x == 0 ? GridLength.Auto : new GridLength(-x, GridUnitType.Star) });
        for (int i = 0; i < cells.Length; i++) {
            if (cells[i] == null) continue;
            Grid.SetColumn(cells[i], i);
            g.Children.Add(cells[i]);
        }
        return g;
    }

    public static E Click<E>(E e, Action a) where E : FrameworkElement
    {
        e.Cursor = Cursors.Hand;
        e.MouseLeftButtonUp += (s, x) => a();
        Ui.Hover(e);
        return e;
    }

    // Titulo de painel (pilula com trofeus)
    public static FrameworkElement Section(string title)
    {
        return new Border { Child = Ui.GlassHeader(title), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
    }

    public static FrameworkElement Trophy(double size, int place)
    {
        return new Border { Child = Ui.Trophy(size, place), VerticalAlignment = VerticalAlignment.Center };
    }

    // Aba de navegacao estilo HLTV: ativa = branca com barra dourada embaixo
    public static Border Tab(string text, bool active, Action click)
    {
        var t = Ui.Text(text.ToUpper(), 19, active ? Brushes.White : Gray(150));
        var b = new Border { Padding = new Thickness(14, 5, 14, 5), BorderThickness = new Thickness(0, 0, 0, 3), BorderBrush = active ? Gold : Brushes.Transparent, Background = Brushes.Transparent, Child = t, Cursor = Cursors.Hand };
        b.MouseEnter += (s, e) => { if (!active) t.Foreground = Brushes.White; };
        b.MouseLeave += (s, e) => { if (!active) t.Foreground = Gray(150); };
        b.MouseLeftButtonUp += (s, e) => click();
        return b;
    }

    // Linha de botoes no canto de baixo
    public static StackPanel Buttons(params FrameworkElement[] bs)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(40, 0, 0, 30) };
        foreach (var b in bs) AddButton(row, b);
        return row;
    }

    public static void AddButton(Panel row, FrameworkElement b)
    {
        b.Margin = new Thickness(0, 0, 12, 0);
        b.MinWidth = 150;
        row.Children.Add(b);
    }

    // Logo colorido do time; sem PNG vira uma caixa com as iniciais
    public static FrameworkElement Logo(string id, double size)
    {
        var t = id == null ? null : Data.Find(id);
        var e = Ui.TeamLogo(t, size);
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
            case "third": return "Disputa de 3º lugar";
            case "friendly": return "Amistoso";
            default: return "Grande final";
        }
    }

    public static string ShortStage(string st)
    {
        return st.StartsWith("swiss-") ? "Suíço · R" + st.Substring(6) : Stage(st);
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

    // Placar da serie do ponto de vista de "team": MD1 = rounds do mapa, MD3 = mapas
    public static string Score(SeriesState s, string team)
    {
        var played = s.Maps.Where(m => m.Winner != null).ToList();
        if (played.Count == 0) return "—";
        bool a = s.A == team;
        if (s.Bo == 1) { var g = played[played.Count - 1]; return a ? g.ScoreA + " - " + g.ScoreB : g.ScoreB + " - " + g.ScoreA; }
        var w = Wins(s);
        return a ? w[0] + " - " + w[1] : w[1] + " - " + w[0];
    }

    public static string Tip(SeriesState s)
    {
        string tip = Name(s.A) + " vs " + Name(s.B);
        foreach (var g in s.Maps) if (g.Winner != null) tip += "\n" + Data.MapName(g.Map) + "  " + g.ScoreA + " - " + g.ScoreB;
        return tip;
    }

    // Uma linha de resultado (barra verde/vermelha, adversario, placar, observacao)
    public static FrameworkElement ResultRow(SeriesState s, string team, string note, int i)
    {
        string opp = s.A == team ? s.B : s.A;
        bool done = s.Winner != null, won = s.Winner == team;
        Brush c = !done ? Gray(150) : won ? Win : Lose;
        var row = Cols(new double[] { 4, 36, -1, 74, 190 },
            new Rectangle { Fill = !done ? Gray(80) : c },
            M(Logo(opp, 22), 7, 0, 7, 0),
            T(Name(opp), 18, Brushes.White),
            Center(T(Score(s, team), 18, c)),
            M(T(note, 14, Gray(150)), 8, 0, 6, 0));
        var b = new Border { Background = i % 2 == 0 ? Row : RowAlt, Height = 30, Child = row, Margin = new Thickness(0, 0, 0, 2), ToolTip = Tip(s) };
        return b;
    }

    public static string BotText(int level)
    {
        return new[] { "a sortear", "Muito fácil", "Fácil", "Médio", "Difícil", "Muito difícil" }[Math.Max(0, Math.Min(5, level))];
    }

    public static Brush BotBrush(int level)
    {
        switch (level) {
            case 1: return Rgb(120, 210, 140);
            case 2: return Rgb(170, 215, 110);
            case 3: return Rgb(240, 200, 90);
            case 4: return Rgb(240, 140, 70);
            case 5: return Rgb(235, 80, 70);
            default: return Gray(170);
        }
    }

    // Colocacao final: 1-4 exata, depois faixas (5º-8º, 9º-16º, 17º-32º)
    public static string Placement(int p)
    {
        if (p == 1) return "Campeão";
        if (p == 2) return "Vice-campeão";
        if (p <= 4) return p + "º lugar";
        if (p <= 8) return "5º-8º";
        if (p <= 16) return "9º-16º";
        return "17º-32º";
    }

    public static string TierText(EventState ev)
    {
        if (ev.Tier <= 0) return ev.IsMajor ? "Major" : "Amador  ☆☆☆";
        int t = Math.Min(3, ev.Tier);
        return "Tier " + t + "  " + new string('★', t) + new string('☆', 3 - t);
    }

    // Posicao do time no ranking (0 = ainda sem pontos)
    public static int RankOf(CareerState c, string id, out double pts)
    {
        pts = 0;
        var r = CareerEngine.Ranking(c);
        if (r == null) return 0;
        int i = r.FindIndex(kv => kv.Key == id);
        if (i < 0) return 0;
        pts = r[i].Value;
        return pts > 0 ? i + 1 : 0;
    }

    // ---- marcas dos eventos: selo desenhado (cor + simbolo + texto), sem logos reais
    public static string BrandOf(EventState ev)
    {
        if (!string.IsNullOrEmpty(ev.Brand)) return ev.Brand.ToUpper();
        return ev.IsMajor ? "MAJOR" : "KONTRA";
    }

    public static FrameworkElement Brand(string brand, double h)
    {
        Color top, bottom;
        string glyph;
        bool dark = false;
        switch (brand) {
            case "PGL": top = Color.FromRgb(214, 40, 52); bottom = Color.FromRgb(120, 12, 24); glyph = "M5,0 L10,10 L0,10 Z"; break;
            case "IEM": top = Color.FromRgb(46, 122, 230); bottom = Color.FromRgb(16, 58, 136); glyph = "M5,0 L10,5 L5,10 L0,5 Z"; break;
            case "BLAST": top = Color.FromRgb(255, 128, 30); bottom = Color.FromRgb(176, 62, 0); glyph = "F0 M0,5 A5,5 0 1 1 10,5 A5,5 0 1 1 0,5 Z M3,5 A2,2 0 1 0 7,5 A2,2 0 1 0 3,5 Z"; break;
            case "EWC": top = Color.FromRgb(0, 178, 128); bottom = Color.FromRgb(0, 92, 72); glyph = "M2.5,0 H7.5 L10,5 L7.5,10 H2.5 L0,5 Z"; break;
            case "THUNDERPICK": top = Color.FromRgb(138, 78, 236); bottom = Color.FromRgb(62, 26, 134); glyph = "M6,0 L1,6 H4.5 L3.5,10 L9,4 H5.5 Z"; break;
            case "RIVALS": top = Color.FromRgb(232, 30, 108); bottom = Color.FromRgb(124, 0, 54); glyph = "M0,0 H4 L9,5 L4,10 H0 L5,5 Z"; break;
            case "MAJOR": top = Color.FromRgb(255, 222, 120); bottom = Color.FromRgb(190, 136, 30); glyph = "M5,0 L6.2,3.6 L10,3.8 L7,6.1 L8.1,9.8 L5,7.6 L1.9,9.8 L3,6.1 L0,3.8 L3.8,3.6 Z"; dark = true; break;
            case "FACEIT": top = Color.FromRgb(255, 106, 20); bottom = Color.FromRgb(168, 50, 0); glyph = "M10,0 L0,4.5 L5.5,5 L4,10 Z"; break;
            case "GAMERSCLUB": top = Color.FromRgb(30, 150, 220); bottom = Color.FromRgb(16, 150, 96); glyph = "M5,0 L10,2 V5.5 C10,8 7.5,9.4 5,10 C2.5,9.4 0,8 0,5.5 V2 Z"; break;
            default: top = Color.FromRgb(96, 104, 116); bottom = Color.FromRgb(48, 54, 64); glyph = "M1,1 H9 V9 H1 Z"; break;
        }
        Brush ink = dark ? (Brush)new SolidColorBrush(Color.FromRgb(40, 28, 6)) : Brushes.White;
        var icon = new Path { Data = Geometry.Parse(glyph), Fill = ink, Stretch = Stretch.Uniform, Width = h * 0.42, Height = h * 0.42, Margin = new Thickness(0, 0, h * 0.18, 0) };
        var txt = Ui.Text(brand == "GAMERSCLUB" ? "GAMERS CLUB" : brand, h * 0.5, ink);
        var b = new Border {
            Height = h, CornerRadius = new CornerRadius(h * 0.24), Padding = new Thickness(h * 0.3, 0, h * 0.32, 0),
            Background = new LinearGradientBrush(top, bottom, 90), BorderBrush = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), BorderThickness = new Thickness(1),
            Child = HRow(icon, txt), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left
        };
        if (brand == "MAJOR") b.Effect = new DropShadowEffect { Color = Color.FromRgb(255, 200, 80), BlurRadius = h * 0.5, ShadowDepth = 0, Opacity = 0.75 };
        return b;
    }

    // ---- pais: selo com o codigo ISO (sem bandeiras em imagem)
    static readonly Dictionary<string, string> Countries = new Dictionary<string, string> {
        { "BR", "Brasil" }, { "AR", "Argentina" }, { "CL", "Chile" }, { "UY", "Uruguai" }, { "MX", "México" }, { "US", "Estados Unidos" },
        { "CA", "Canadá" }, { "PT", "Portugal" }, { "ES", "Espanha" }, { "FR", "França" }, { "DE", "Alemanha" }, { "GB", "Reino Unido" },
        { "DK", "Dinamarca" }, { "SE", "Suécia" }, { "NO", "Noruega" }, { "FI", "Finlândia" }, { "EE", "Estônia" }, { "LV", "Letônia" },
        { "LT", "Lituânia" }, { "PL", "Polônia" }, { "CZ", "Tchéquia" }, { "SK", "Eslováquia" }, { "HU", "Hungria" }, { "RO", "Romênia" },
        { "BG", "Bulgária" }, { "RS", "Sérvia" }, { "BA", "Bósnia" }, { "HR", "Croácia" }, { "MK", "Macedônia do Norte" }, { "UA", "Ucrânia" },
        { "RU", "Rússia" }, { "BY", "Belarus" }, { "KZ", "Cazaquistão" }, { "UZ", "Uzbequistão" }, { "TR", "Turquia" }, { "IL", "Israel" },
        { "MN", "Mongólia" }, { "CN", "China" }, { "AU", "Austrália" }, { "NZ", "Nova Zelândia" }, { "NL", "Holanda" }, { "BE", "Bélgica" },
        { "IT", "Itália" }, { "CH", "Suíça" }, { "AT", "Áustria" }, { "JO", "Jordânia" }, { "SA", "Arábia Saudita" }, { "AE", "Emirados Árabes" },
        { "EU", "Europa" }, { "WORLD", "Internacional" },
    };

    public static string CountryName(string code)
    {
        string n;
        return code != null && Countries.TryGetValue(code.ToUpper(), out n) ? n : (code ?? "—");
    }

    public static FrameworkElement Flag(string code, double h)
    {
        string c = string.IsNullOrEmpty(code) ? "—" : code.ToUpper();
        if (c == "WORLD") c = "INT";
        var t = Center(Ui.Text(c, h * 0.66, Brushes.White));
        t.VerticalAlignment = VerticalAlignment.Center;
        return new Border {
            Height = h, MinWidth = h * 1.45, Padding = new Thickness(h * 0.2, 0, h * 0.2, 0), CornerRadius = new CornerRadius(3),
            Background = new LinearGradientBrush(Color.FromRgb(74, 88, 104), Color.FromRgb(46, 56, 68), 90), BorderBrush = Gray(120), BorderThickness = new Thickness(1),
            Child = t, VerticalAlignment = VerticalAlignment.Center, ToolTip = CountryName(code)
        };
    }

    // ---- jogadores: foto redonda (Data.PlayerPhoto) ou avatar com as iniciais
    static readonly Color[] AvatarColors = {
        Color.FromRgb(70, 110, 170), Color.FromRgb(150, 80, 70), Color.FromRgb(70, 140, 110), Color.FromRgb(130, 90, 160),
        Color.FromRgb(160, 120, 60), Color.FromRgb(60, 130, 150), Color.FromRgb(140, 70, 110),
    };

    public static FrameworkElement Avatar(string nick, double size, string teamId = null)
    {
        string n = nick ?? "?";
        var g = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        ImageSource photo = null;
        try { photo = Data.PlayerPhoto(teamId, n); } catch (Exception) { }
        if (photo != null) {
            g.Children.Add(new Ellipse {
                Fill = new ImageBrush(photo) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top },
                Stroke = new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), StrokeThickness = Math.Max(1, size / 32)
            });
            return g;
        }
        int hash = 0;
        foreach (char ch in n) hash = (hash * 31 + ch) & 0xffff;
        var col = AvatarColors[hash % AvatarColors.Length];
        g.Children.Add(new Ellipse {
            Fill = new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255, col.R + 50), (byte)Math.Min(255, col.G + 50), (byte)Math.Min(255, col.B + 50)), Color.FromRgb((byte)(col.R / 2), (byte)(col.G / 2), (byte)(col.B / 2)), 90),
            Stroke = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)), StrokeThickness = Math.Max(1, size / 32)
        });
        string ini = new string(n.Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpper();
        var t = Center(Ui.Text(ini.Length == 0 ? "?" : ini, size * 0.4, Brushes.White));
        t.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(t);
        return g;
    }

    // Jogador pelo nick (procura primeiro no time dado)
    public static Player FindPlayer(string nick, string teamId)
    {
        if (nick == null) return null;
        var t = teamId == null ? null : Data.Find(teamId);
        if (t != null && t.Players != null) {
            var p = t.Players.FirstOrDefault(x => string.Equals(x.Nick, nick, StringComparison.OrdinalIgnoreCase));
            if (p != null) return p;
        }
        return Data.Teams.Where(x => x.Players != null).SelectMany(x => x.Players).FirstOrDefault(x => string.Equals(x.Nick, nick, StringComparison.OrdinalIgnoreCase));
    }

    // Elenco atual do time (transferencias em c.Rosters); no meu time o 5º jogador vira o humano
    public static List<Player> Roster(string teamId, CareerState c)
    {
        var t = teamId == null ? null : Data.Find(teamId);
        List<string> nicks;
        List<Player> list;
        if (c != null && c.Rosters != null && c.Rosters.TryGetValue(teamId ?? "", out nicks))
            list = nicks.Select(n => FindPlayer(n, teamId) ?? new Player { Nick = n, Name = n }).ToList();
        else list = t == null || t.Players == null ? new List<Player>() : t.Players.ToList();
        if (c != null && teamId == c.MyTeam && !string.IsNullOrEmpty(Data.HumanNick)) {
            var me = new Player { Nick = Data.HumanNick, Name = "Você", Country = t == null ? null : t.Country, Role = "" };
            if (list.Count >= 5) list[4] = me; else list.Add(me);
        }
        return list;
    }

    public static bool IsHuman(string nick)
    {
        return nick != null && string.Equals(nick, Data.HumanNick, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAwp(Player p) { return p != null && string.Equals(p.Role, "AWP", StringComparison.OrdinalIgnoreCase); }

    // Selo pequeno "AWP"
    public static FrameworkElement AwpBadge(double h)
    {
        return new Border {
            Height = h, Padding = new Thickness(h * 0.3, 0, h * 0.3, 0), CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush(Color.FromRgb(120, 200, 90), Color.FromRgb(50, 120, 40), 90), ToolTip = "AWPer do time",
            Child = Center(Ui.Text("AWP", h * 0.7, Brushes.White))
        };
    }

    static readonly System.Globalization.CultureInfo PtBr = new System.Globalization.CultureInfo("pt-BR");
    public static string Money(long v) { return (v < 0 ? "-$ " : "$ ") + Math.Abs(v).ToString("#,0", PtBr); }

    public static void OpenPlayer(string nick, CareerState c) { if (c != null && nick != null) Nav.Go(new HltvPlayerPage(nick, c)); }

    public static void OpenEvent(EventState ev, CareerState c) { if (ev != null) Nav.Go(new HltvEventPage(ev, c)); }

    public static Brush RatingBrush(double r)
    {
        return r >= 1.1 ? Win : r > 0 && r < 0.9 ? Lose : Brushes.White;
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
    string tab = "partida";

    static readonly string[][] Tabs = {
        new[] { "partida", "Partida" }, new[] { "chave", "Chave" }, new[] { "ranking", "Ranking" },
        new[] { "stats", "Estatísticas" }, new[] { "time", "Meu time" }, new[] { "calendario", "Calendário" },
        new[] { "mercado", "Mercado" }, new[] { "amistosos", "Amistosos" },
    };

    public CareerPage() { Saves(); }

    void Screen(string title, string sub, params UIElement[] els)
    {
        Children.Clear();
        Ui.Decorate(this, title, sub);
        foreach (var e in els) Children.Add(e);
    }

    void Save() { CareerEngine.Save(c); }

    // ---- 1. saves (uma linha por carreira, como um leaderboard) ----------------
    void Saves()
    {
        var list = new StackPanel();
        var slots = CareerEngine.ListSlots();
        for (int i = 0; i < slots.Count; i++) {
            CareerState sc = null;
            try { sc = CareerEngine.Load(slots[i]); } catch (Exception) { } // save corrompido: ainda aparece para poder excluir
            var row = SaveRow(slots[i], sc);
            list.Children.Add(row);
            Ui.AnimateIn(row, i);
        }
        if (slots.Count == 0) list.Children.Add(CareerKit.T("Nenhuma carreira salva ainda. Clique em NOVA CARREIRA para começar.", 24, CareerKit.Gray(200)));
        var sv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(40, 150, 40, 96) };
        Screen("CARREIRAS", "Cada save tem seu time, seu ranking e seu histórico", sv,
            CareerKit.Buttons(Ui.Button("Nova carreira", 26, NewCareer), Ui.Button("Menu", 26, Nav.Home)));
    }

    FrameworkElement SaveRow(string slot, CareerState sc)
    {
        bool ok = sc != null && sc.Events != null && sc.Events.Count > 0;
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(CareerKit.T(slot, 30, Brushes.White));
        string rank = "—";
        if (!ok) info.Children.Add(CareerKit.T("Save ilegível", 17, CareerKit.Lose));
        else {
            var ev = sc.Events[Math.Min(sc.EventIndex, sc.Events.Count - 1)];
            info.Children.Add(CareerKit.T(CareerKit.Name(sc.MyTeam) + "  ·  Temporada " + sc.Season + "  ·  Evento " + (sc.EventIndex + 1) + " de " + sc.Events.Count + ": " + ev.Name, 17, CareerKit.Gray(170)));
            double pts;
            int pos = CareerKit.RankOf(sc, sc.MyTeam, out pts);
            if (pos > 0) rank = "#" + pos;
        }
        var rk = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 26, 0), MinWidth = 80 };
        rk.Children.Add(CareerKit.Center(CareerKit.T(rank, 34, rank == "—" ? CareerKit.Gray(150) : CareerKit.Gold)));
        rk.Children.Add(CareerKit.Center(CareerKit.T("RANKING", 12, CareerKit.Gray(150))));
        var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Action normal = null;
        normal = () => {
            btns.Children.Clear();
            if (ok) CareerKit.AddButton(btns, Ui.Button("Continuar", 22, () => {
                c = sc;
                if (c.Slot == null) c.Slot = slot;
                tab = "partida";
                Hub();
            }));
            CareerKit.AddButton(btns, Ui.Button("Excluir", 22, () => {
                btns.Children.Clear();
                btns.Children.Add(CareerKit.M(CareerKit.T("Excluir de vez?", 20, CareerKit.Lose), 0, 0, 12, 0));
                CareerKit.AddButton(btns, Ui.Button("Sim, excluir", 22, () => { CareerEngine.DeleteSlot(slot); Saves(); }));
                CareerKit.AddButton(btns, Ui.Button("Não", 22, normal));
            }));
        };
        normal();
        var row = Ui.Glass(CareerKit.Cols(new double[] { 0, -1, 0, 0 }, CareerKit.M(CareerKit.Logo(ok ? sc.MyTeam : null, 60), 0, 0, 18, 0), info, rk, btns));
        row.Margin = new Thickness(0, 0, 8, 10);
        return row;
    }

    // ---- 2. nova carreira: nome do save + time ----------------------------------
    void NewCareer()
    {
        var name = new TextBox {
            Text = "Carreira " + (CareerEngine.ListSlots().Count + 1), FontFamily = Ui.Font, FontSize = 26, Width = 420, MaxLength = 40,
            Foreground = Brushes.White, Background = CareerKit.Box, CaretBrush = Brushes.White, BorderBrush = CareerKit.LineBr,
            BorderThickness = new Thickness(1), Padding = new Thickness(10, 4, 10, 4), VerticalContentAlignment = VerticalAlignment.Center
        };
        name.Loaded += (s, e) => { name.Focus(); name.SelectAll(); };
        var top = CareerKit.HRow(CareerKit.M(CareerKit.T("NOME DO SAVE", 20, CareerKit.Gray(170)), 0, 0, 14, 0), name, CareerKit.M(CareerKit.T("e depois clique no seu time", 18, CareerKit.Gray(140)), 16, 0, 0, 0));
        top.Margin = new Thickness(40, 150, 0, 0); top.VerticalAlignment = VerticalAlignment.Top; top.HorizontalAlignment = HorizontalAlignment.Left;

        var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        int i = 0;
        foreach (var t in Data.Teams.OrderByDescending(x => x.Rating)) {
            var p = new StackPanel();
            var logo = CareerKit.M(CareerKit.Logo(t.Id, 48), 0, 0, 0, 4);
            logo.HorizontalAlignment = HorizontalAlignment.Center;
            p.Children.Add(logo);
            p.Children.Add(CareerKit.Center(CareerKit.T(t.Name, 15, Brushes.White)));
            var meta = CareerKit.HRow(CareerKit.Flag(t.Country, 14), CareerKit.M(CareerKit.T("Força " + t.Rating, 13, CareerKit.Gray(150)), 5, 0, 0, 0));
            meta.HorizontalAlignment = HorizontalAlignment.Center;
            p.Children.Add(meta);
            var card = new Border { Width = 104, Height = 102, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(5, 7, 5, 5), Background = CareerKit.Row, CornerRadius = new CornerRadius(8), Child = p };
            string id = t.Id;
            CareerKit.Click(card, () => { c = CareerEngine.NewCareer(id, name.Text); Save(); tab = "partida"; Hub(); });
            wrap.Children.Add(card);
            Ui.AnimateIn(card, i++);
        }
        var sv = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(40, 206, 40, 90) };
        if (Data.Teams.Count == 0) sv.Content = CareerKit.Center(CareerKit.T("Nenhum time encontrado. Confira a pasta de logos em kontra\\settings.json.", 24, Brushes.White));
        Screen("NOVA CARREIRA", "Dê um nome ao save e escolha seu time", top, sv, CareerKit.Buttons(Ui.Button("Voltar", 26, Saves)));
    }

    // ---- 3. hub: cabecalho do evento + abas -----------------------------------
    void Hub()
    {
        var ev = CareerEngine.CurrentEvent(c);
        var s = CareerEngine.NextMySeries(c);
        if (s == null && !CareerEngine.EventFinished(c)) CareerEngine.FinishEvent(c); // eliminado: simula o resto
        // nivel dos bots: sorteado uma vez por serie (vale para todos os mapas dela)
        if (s != null && s.BotLevel == 0) s.BotLevel = CareerEngine.DrawBotLevel(ev, s.Stage);
        Save();
        string me = c.MyTeam;

        // cabecalho: selo da marca + nome do evento | meu time + botoes
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(CareerKit.T(ev.Name.ToUpper(), 38, ev.IsMajor ? CareerKit.Gold : Brushes.White));
        string tier = CareerKit.TierText(ev);
        title.Children.Add(CareerKit.T((tier.Length > 0 ? tier + "   ·   " : "") + ev.Teams.Count + " times   ·   Temporada " + c.Season + "   ·   Evento " + (c.EventIndex + 1) + " de " + c.Events.Count, 16, CareerKit.Gray(165)));
        var left = CareerKit.Cols(new double[] { 0, -1 }, CareerKit.M(CareerKit.Brand(CareerKit.BrandOf(ev), 50), 0, 0, 16, 0), title);
        var mine = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 18, 0) };
        mine.Children.Add(CareerKit.T(CareerKit.Name(me), 22, Brushes.White));
        mine.Children.Add(CareerKit.T(Status(ev, me), 15, CareerKit.Gray(165)));
        var cash = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 22, 0) };
        cash.Children.Add(CareerKit.T("CAIXA", 12, CareerKit.Gray(150)));
        cash.Children.Add(CareerKit.T(CareerKit.Money(c.Money), 24, c.Money < 0 ? CareerKit.Lose : CareerKit.Gold));
        var right = CareerKit.HRow(cash, CareerKit.Logo(me, 44), mine, CareerKit.M(Ui.Button("Carreiras", 18, Saves), 0, 0, 8, 0), Ui.Button("Menu", 18, Nav.Home));
        var head = CareerKit.Cols(new double[] { -1, 0 }, left, right);
        head.Margin = new Thickness(30, 18, 30, 0); head.Height = 80; head.VerticalAlignment = VerticalAlignment.Top;
        Ui.AnimateIn(head, 0);

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(30, 106, 0, 0), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var t in Tabs) {
            string key = t[0];
            tabs.Children.Add(CareerKit.Tab(t[1], key == tab, () => { tab = key; Hub(); }));
        }
        var line = new Rectangle { Height = 1, Fill = CareerKit.LineBr, Margin = new Thickness(30, 143, 30, 0), VerticalAlignment = VerticalAlignment.Top };

        FrameworkElement body;
        switch (tab) {
            case "chave": body = new BracketView(ev, me); break;
            case "ranking": body = HltvPages.Ranking(c, Profile); break;
            case "stats": body = HltvPages.Stats(c, ev); break;
            case "time": body = TeamProfilePage.Body(me, c); break;
            case "calendario": body = HltvPages.Calendar(c); break;
            case "mercado": body = HltvMarket.Market(c, () => { Save(); Hub(); }); break;
            case "amistosos": body = HltvMarket.Friendlies(c, Friendly); break;
            default: body = MatchTab(ev, s); break;
        }
        body.Margin = new Thickness(30, 156, 30, 16);
        Screen(null, null, line, head, tabs, body);
    }

    void Profile(string id) { Nav.Go(new TeamProfilePage(id, c)); }

    // Amistoso aceito: MD1 com bots medios, mesmo fluxo da partida normal (sorteio do mapa -> jogo -> resultado)
    void Friendly(SeriesState s)
    {
        s.BotLevel = 3;
        Save();
        Veto(s);
    }

    static string Status(EventState ev, string me)
    {
        var last = ev.Playoffs.LastOrDefault(p => p.A == me || p.B == me);
        if (last != null) return CareerKit.Stage(last.Stage) + (last.Winner == null ? "" : last.Winner == me ? ": vitória" : ": derrota");
        int[] r;
        if (!ev.Record.TryGetValue(me, out r)) return "";
        return "Fase suíça: " + r[0] + "-" + r[1] + (r[0] >= 3 ? " (classificado)" : r[1] >= 3 ? " (eliminado)" : "");
    }

    // Aba "Partida": proxima serie (ou resultado do evento) + minha campanha
    FrameworkElement MatchTab(EventState ev, SeriesState s)
    {
        string me = c.MyTeam;
        var left = new StackPanel();
        if (s != null) {
            left.Children.Add(CareerKit.Section("Próxima partida"));
            left.Children.Add(CareerKit.T(CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), 28, Brushes.White));
            left.Children.Add(Versus(s.A, s.B, 104));
            var opp = Data.Find(s.B);
            var bots = new Border {
                CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 16, 0),
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), BorderBrush = CareerKit.BotBrush(s.BotLevel), BorderThickness = new Thickness(1),
                Child = CareerKit.T("Bots: " + CareerKit.BotText(s.BotLevel), 22, CareerKit.BotBrush(s.BotLevel))
            };
            left.Children.Add(CareerKit.HRow(bots, CareerKit.T(opp == null ? "" : "Força do adversário: " + opp.Rating, 19, CareerKit.Gray(170))));
            var play = CareerKit.M(Ui.Button("Jogar próxima partida", 28, () => Veto(s)), 0, 20, 0, 0);
            play.HorizontalAlignment = HorizontalAlignment.Left; play.MinWidth = 340;
            left.Children.Add(play);
        } else {
            left.Children.Add(CareerKit.Section("Resultado do evento"));
            int place;
            ev.Placement.TryGetValue(me, out place);
            bool champ = ev.Champion == me;
            string text = champ ? "CAMPEÕES!" : place > 0 ? CareerKit.Placement(place).ToUpper() : "ELIMINADO";
            var res = CareerKit.HRow(CareerKit.T(text, 54, champ ? CareerKit.Gold : place > 0 && place <= 4 ? Brushes.White : CareerKit.Lose));
            if (place >= 1 && place <= 3) res.Children.Insert(0, CareerKit.M(CareerKit.Trophy(56, place), 0, 0, 14, 0));
            left.Children.Add(res);
            if (!champ && ev.Champion != null) {
                left.Children.Add(CareerKit.M(CareerKit.T("Campeão do evento", 18, CareerKit.Gray(160)), 0, 10, 0, 4));
                left.Children.Add(CareerKit.HRow(CareerKit.M(CareerKit.Logo(ev.Champion, 56), 0, 0, 14, 0), CareerKit.T(CareerKit.Name(ev.Champion), 32, Brushes.White)));
            }
            if (ev.Mvp != null) left.Children.Add(CareerKit.M(CareerKit.HRow(CareerKit.Trophy(22, 1), CareerKit.M(CareerKit.T("MVP do evento: " + ev.Mvp, 22, CareerKit.Gold), 8, 0, 0, 0)), 0, 14, 0, 0));
            var next = CareerKit.M(Ui.Button("Próximo evento", 28, () => {
                bool more = CareerEngine.NextEvent(c);
                Save();
                tab = "partida";
                if (more) Hub(); else Summary();
            }), 0, 22, 0, 0);
            next.HorizontalAlignment = HorizontalAlignment.Left; next.MinWidth = 300;
            left.Children.Add(next);
        }

        var right = new StackPanel();
        right.Children.Add(CareerKit.Section("Minha campanha"));
        right.Children.Add(CareerKit.M(CareerKit.T(Status(ev, me), 20, Brushes.White), 0, 0, 0, 8));
        int i = 0;
        foreach (var x in ev.Swiss.Concat(ev.Playoffs).Where(x => x.A == me || x.B == me))
            right.Children.Add(CareerKit.ResultRow(x, me, CareerKit.ShortStage(x.Stage) + (x.Winner == null ? " · próxima" : ""), i++));
        if (i == 0) right.Children.Add(CareerKit.T("Nenhuma partida ainda.", 18, CareerKit.Gray(150)));

        var lp = Ui.Glass(left);
        var rp = Ui.Glass(new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        Ui.AnimateIn(lp, 1); Ui.AnimateIn(rp, 2);
        var g = CareerKit.Cols(new double[] { -1.15, 20, -1 }, lp, null, rp);
        lp.VerticalAlignment = VerticalAlignment.Top; rp.VerticalAlignment = VerticalAlignment.Top;
        return g;
    }

    // Logo A  VS  logo B, com os nomes embaixo (clique abre o perfil do time)
    UIElement Versus(string a, string b, double size)
    {
        var g = new Grid { Margin = new Thickness(0, 14, 0, 14) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int col = 0; col < 3; col++) {
            FrameworkElement e;
            if (col == 1) {
                e = CareerKit.M(Ui.Text("VS", 40, CareerKit.Gray(170)), 18, size * 0.3, 18, 0);
            } else {
                string id = col == 0 ? a : b;
                var p = new StackPanel();
                var l = CareerKit.Logo(id, size); l.HorizontalAlignment = HorizontalAlignment.Center;
                p.Children.Add(l);
                p.Children.Add(CareerKit.Center(CareerKit.T(CareerKit.Name(id), 24, Brushes.White)));
                p.Background = Brushes.Transparent;
                e = CareerKit.Click(p, () => Profile(id));
            }
            Grid.SetColumn(e, col);
            g.Children.Add(e);
        }
        return g;
    }

    // ---- fim da temporada --------------------------------------------------------
    void Summary()
    {
        var p = new StackPanel();
        double pts;
        int pos = CareerKit.RankOf(c, c.MyTeam, out pts);
        p.Children.Add(CareerKit.M(CareerKit.T(pos > 0 ? "Ranking mundial final: #" + pos + "  (" + pts.ToString("0") + " pontos)" : "Ranking mundial final: sem pontos", 26, CareerKit.Gold), 0, 0, 0, 10));
        foreach (var line in CareerEngine.SeasonSummary(c)) p.Children.Add(CareerKit.M(CareerKit.T(line, 19, Brushes.White), 0, 0, 0, 3));
        var card = Ui.Glass(new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        card.Margin = new Thickness(40, 150, 40, 100);
        Ui.AnimateIn(card, 1);
        Screen("FIM DA TEMPORADA", "Temporada " + c.Season, card,
            CareerKit.Buttons(Ui.Button("Nova temporada", 24, () => { CareerEngine.NewSeason(c); Save(); tab = "partida"; Hub(); }),
                Ui.Button("Ver ranking", 24, () => { tab = "ranking"; Hub(); }), Ui.Button("Menu", 24, Nav.Home)));
    }

    // ---- 4. veto / sorteio de mapas ------------------------------------------------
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
            var card = Ui.Glass(p);
            card.Width = 330; card.Margin = new Thickness(i == 0 ? 0 : 18, 0, 0, 0);
            Ui.AnimateIn(card, i);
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
        Screen("MAPAS", CareerKit.Name(me) + " vs " + CareerKit.Name(opp) + "  ·  " + CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), body, go);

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
            CareerKit.AddButton(go, Ui.Button("Ir para a partida", 26, () => Play(s)));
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
                string map = m;
                var b = Ui.Button(Data.MapName(m), 24, () => {
                    if (picked.Count != 1) return; // clique duplo
                    poolPanel.Children.Clear();
                    var g = new MapGame { Map = map, PickedBy = me };
                    picked.Add(g);
                    names[1].Text = Data.MapName(map).ToUpper(); names[1].Foreground = Brushes.White;
                    who[1].Text = CareerKit.Picked(s, g, me);
                    hint.Text = "Sorteando o mapa decisivo...";
                    draw(2, "decider", finish);
                });
                b.Margin = new Thickness(0, 0, 10, 10); b.MinWidth = 130;
                poolPanel.Children.Add(b);
            }
        });
    }

    // ---- 5. partida ---------------------------------------------------------------
    void Play(SeriesState s)
    {
        int need = s.Bo == 3 ? 2 : 1;
        var w = CareerKit.Wins(s);
        var next = s.Maps.FirstOrDefault(m => m.Winner == null);
        if (w[0] >= need || w[1] >= need || next == null) {
            // o motor conta mapa sem vencedor como jogado: tira o decisivo que sobrou
            s.Maps.RemoveAll(m => m.Winner == null);
            if (s.Stage == "friendly") CareerEngine.ReportFriendly(c, s);
            else CareerEngine.ReportMySeries(c, s);
            Save();
            SeriesResult(s);
            return;
        }
        // partida jogada mas nao registrada (launcher fechado ou aberto duas vezes): registra agora
        var pending = MatchRunner.TakePendingResult(s.A, s.B, next.Map);
        if (pending != null) { Record(s, next, pending); return; }
        if (s.BotLevel == 0) { s.BotLevel = CareerEngine.DrawBotLevel(CareerEngine.CurrentEvent(c), s.Stage); Save(); }
        int idx = s.Maps.IndexOf(next) + 1;
        if (Lobby.Current != null && Lobby.Current.IsHost) {
            var ev = CareerEngine.CurrentEvent(c);
            Lobby.Current.SetCareer(CareerKit.Name(s.A), s.Stage == "friendly" || ev == null ? "Amistoso" : ev.Name,
                "Mapa " + idx + " contra " + CareerKit.Name(s.B), Data.MapName(next.Map));
        }
        var p = SeriesBody(s);
        var line = Ui.Text("Mapa " + idx + ": " + Data.MapName(next.Map) + " — " + CareerKit.Name(s.A) + " vs " + CareerKit.Name(s.B), 30, Brushes.White);
        line.Margin = new Thickness(0, 22, 0, 2);
        p.Children.Add(line);
        p.Children.Add(Ui.Text("Seu time joga de Terrorista.", 18, CareerKit.Gray(170)));
        p.Children.Add(Ui.Text("Bots: " + CareerKit.BotText(s.BotLevel), 22, CareerKit.BotBrush(s.BotLevel)));
        Screen("PARTIDA", CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), Framed(p),
            CareerKit.Buttons(Ui.Button("Jogar", 26, () => Launch(s, next)), Ui.Button("Voltar", 26, Hub)));
    }

    void Launch(SeriesState s, MapGame g)
    {
        // multiplayer: com amigos na sala, so comeca quando todos estao prontos e avisa eles para conectar
        var lobby = Lobby.Current;
        if (lobby != null && lobby.IsHost && lobby.HasFriends && Data.IsCsgo) {
            if (!lobby.AllReady) { WaitReady(s, g, lobby); return; }
            lobby.Start(g.Map);
        }
        var p = new StackPanel();
        p.Children.Add(Ui.Text("JOGO EM ANDAMENTO", 44, Brushes.White));
        p.Children.Add(Ui.Text(Data.MapName(g.Map) + " — " + CareerKit.Name(s.A) + " vs " + CareerKit.Name(s.B), 26, CareerKit.Gray(220)));
        p.Children.Add(Ui.Text("Quando a partida acabar, feche o jogo para voltar aqui.", 20, CareerKit.Gray(170)));
        Screen("PARTIDA", CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), Framed(p));
        MatchRunner.BotLevel = s.BotLevel;
        MatchRunner.Play(Data.Find(s.A), Data.Find(s.B), g.Map, r => {
            if (r == null || r.Aborted) { Aborted(s, g); return; }
            Record(s, g, r);
        });
    }

    // espera os amigos clicarem em Pronto; comeca sozinho quando todos estiverem prontos (ou se todos sairem)
    void WaitReady(SeriesState s, MapGame g, Lobby lobby)
    {
        var list = new StackPanel();
        var p = new StackPanel();
        p.Children.Add(Ui.Text("ESPERANDO OS AMIGOS", 44, Brushes.White));
        p.Children.Add(Ui.Text("A partida começa sozinha quando todos clicarem em Pronto.", 20, CareerKit.Gray(170)));
        p.Children.Add(CareerKit.M(list, 0, 12, 0, 0));
        Action refresh = null;
        refresh = () => {
            if (Nav.Current != this || Lobby.Current != lobby) { lobby.Changed -= refresh; return; }
            if (!lobby.HasFriends || lobby.AllReady) { lobby.Changed -= refresh; Launch(s, g); return; }
            list.Children.Clear();
            var pl = lobby.Players();
            for (int i = 1; i < pl.Count; i++)
                list.Children.Add(Ui.Text(pl[i].Nick + (pl[i].Ready ? "  ·  PRONTO" : "  ·  esperando"), 24, pl[i].Ready ? CareerKit.Win : CareerKit.Gray(200)));
        };
        lobby.Changed += refresh;
        Screen("PARTIDA", CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), Framed(p),
            CareerKit.Buttons(Ui.Button("Voltar", 26, () => { lobby.Changed -= refresh; Play(s); })));
        refresh();
    }

    void Record(SeriesState s, MapGame g, MatchResult r)
    {
        g.ScoreA = r.ScoreT; g.ScoreB = r.ScoreCT; // meu time e sempre o lado T
        g.Winner = r.Winner == "T" ? s.A : s.B;
        g.Stats = r.Players != null ? new List<PlayerStat>(r.Players) : new List<PlayerStat>();
        Save();
        Play(s);
    }

    void Aborted(SeriesState s, MapGame g)
    {
        var p = new StackPanel();
        p.Children.Add(Ui.Text("A PARTIDA NÃO FOI CONCLUÍDA", 44, CareerKit.Lose));
        p.Children.Add(Ui.Text("O jogo foi fechado antes do fim. Nenhum resultado foi registrado.", 22, CareerKit.Gray(220)));
        Screen("PARTIDA", CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), Framed(p),
            CareerKit.Buttons(Ui.Button("Jogar de novo", 26, () => Launch(s, g)), Ui.Button("Voltar", 26, Hub)));
    }

    void SeriesResult(SeriesState s)
    {
        var w = CareerKit.Wins(s);
        bool won = w[0] > w[1];
        var p = SeriesBody(s);
        p.Children.Insert(0, Ui.Text(won ? "VITÓRIA" : "DERROTA", 54, won ? CareerKit.Win : CareerKit.Lose));
        Screen("RESULTADO", CareerKit.Stage(s.Stage) + "  ·  " + CareerKit.Bo(s), Framed(p),
            CareerKit.Buttons(Ui.Button("Continuar", 26, Hub)));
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
        var card = Ui.Glass(child);
        card.Margin = new Thickness(40, 160, 40, 0);
        card.VerticalAlignment = VerticalAlignment.Top; card.HorizontalAlignment = HorizontalAlignment.Left;
        card.MinWidth = 760;
        Ui.AnimateIn(card, 1);
        return card;
    }
}
