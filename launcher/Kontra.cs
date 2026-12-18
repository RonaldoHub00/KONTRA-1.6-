// KONTRA 1.6 - launcher (por enquanto so a tela de Loadout).
// WPF sem XAML, compilado pelo csc.exe do .NET Framework que ja vem no Windows
// (C# 5: sem $"", sem ?.). O exe fica na raiz da pasta do MOD (deploy.ps1).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Rectangle = System.Windows.Shapes.Rectangle;

class Weapon
{
    public string Id, Name, Img, Desc;
    public Weapon(string id, string name, string img, string desc) { Id = id; Name = name; Img = img; Desc = desc; }
}

class LoadoutWindow : Window
{
    // Id = nome da arma no jogo sem "weapon_" (o tdm_core usa a mesma lista)
    static readonly Weapon[] Primaries = {
        new Weapon("ak47", "AK-47", "ak47", "Um tiro na cabeça resolve a qualquer distância."),
        new Weapon("m4a1", "M4A1", "m4a1", "Precisa, silenciosa e confiável."),
        new Weapon("awp", "AWP", "awp", "Um tiro, uma kill. Precisão de 100%."),
        new Weapon("famas", "FAMAS", "famas", "Rajada de três que ninguém espera."),
        new Weapon("galil", "Galil", "galil", "Barata, forte e sempre pronta."),
        new Weapon("aug", "AUG", "aug", "Luneta para quem gosta de mirar de longe."),
        new Weapon("sg552", "SG 552", "sg552", "Zoom e cadência na mesma arma."),
        new Weapon("m3", "M3", "m3", "De perto, nada sobrevive."),
        new Weapon("xm1014", "XM1014", "xm1014", "Escopeta automática para limpar salas."),
        new Weapon("mp5navy", "MP5", "mp5", "Leve, rápida e fácil de controlar."),
        new Weapon("p90", "P90", "p90", "Cinquenta balas para quem não para de atirar."),
        new Weapon("ump45", "UMP-45", "ump45", "Calibre grosso em corpo de submetralhadora."),
        new Weapon("mac10", "MAC-10", "mac10", "Cospe bala à queima-roupa."),
        new Weapon("tmp", "TMP", "tmp", "Silenciosa e rápida nas mãos."),
        new Weapon("scout", "Scout", "scout", "Leve, pula e acerta. A arma dos espertos."),
    };
    static readonly Weapon[] Secondaries = {
        new Weapon("usp", "USP", "usp45", "Silenciador opcional, precisão garantida."),
        new Weapon("glock18", "Glock-18", "glock18", "Rajada de três para emergências."),
        new Weapon("p228", "P228", "p228", "Equilíbrio entre dano e cadência."),
        new Weapon("deagle", "Desert Eagle", "deserteagle", "Um tiro na cabeça resolve."),
        new Weapon("elite", "Dual Elites", "elites", "Duas pistolas, o dobro de bala."),
        new Weapon("fiveseven", "Five-SeveN", "fiveseven", "Leve e com pente de 20."),
    };

    static readonly FontFamily Font = new FontFamily("Bahnschrift SemiBold Condensed, Impact");

    readonly string cstrike;
    Weapon primary, secondary;
    bool primaryTab = true;

    readonly Image weaponImg = new Image();
    readonly TextBlock status = new TextBlock();
    readonly TextBlock tabPrim = new TextBlock(), tabSec = new TextBlock();
    readonly StackPanel cards = new StackPanel { Orientation = Orientation.Horizontal };
    readonly ScrollViewer scroller = new ScrollViewer();

    [STAThread]
    static void Main(string[] args)
    {
        string cs = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cstrike");
        if (args.Contains("--teste")) { Environment.Exit(SelfTest(cs)); }
        if (!Directory.Exists(cs)) {
            MessageBox.Show("Pasta cstrike não encontrada.\nO KONTRA.exe precisa ficar na pasta do Counter-Strike 1.6.", "KONTRA 1.6");
            return;
        }
        new Application().Run(new LoadoutWindow(cs));
    }

    // Carrega todas as imagens de arma; codigo de saida = numero de falhas
    static int SelfTest(string cs)
    {
        int fails = 0;
        foreach (var w in Primaries.Concat(Secondaries)) {
            var b = LoadTga(Path.Combine(cs, "gfx\\vgui\\" + w.Img + ".tga"));
            if (b == null || b.PixelWidth < 64) { Console.WriteLine("FALHOU " + w.Img); fails++; }
        }
        Console.WriteLine(fails == 0 ? "ok" : fails + " falhas");
        return fails;
    }

    LoadoutWindow(string cs)
    {
        cstrike = cs;
        Title = "KONTRA 1.6";
        Width = 1280; Height = 760;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        LoadIni();

        // Tudo e desenhado em 1280x720 e escalado pelo Viewbox
        var root = new Grid { Width = 1280, Height = 720, ClipToBounds = true };
        Content = new Viewbox { Child = root };

        // Fundo: parede de tijolos + foco de luz + vinheta
        root.Children.Add(new Rectangle { Fill = BrickBrush() });
        root.Children.Add(new Rectangle { Fill = Radial(0.5, 0.45, 0.42, Color.FromArgb(110, 255, 244, 225), Color.FromArgb(0, 255, 244, 225)) });
        root.Children.Add(new Rectangle { Fill = Radial(0.5, 0.5, 0.75, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(235, 0, 0, 0)) });

        // Arma no centro, inclinada, com sombra projetada na parede
        weaponImg.Width = 820; weaponImg.Height = 260;
        weaponImg.Stretch = Stretch.Uniform;
        weaponImg.HorizontalAlignment = HorizontalAlignment.Center;
        weaponImg.VerticalAlignment = VerticalAlignment.Top;
        weaponImg.Margin = new Thickness(0, 170, 0, 0);
        weaponImg.RenderTransformOrigin = new Point(0.5, 0.5);
        weaponImg.RenderTransform = new RotateTransform(-14);
        weaponImg.Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 38, Direction = 300, BlurRadius = 18, Opacity = 0.75 };
        RenderOptions.SetBitmapScalingMode(weaponImg, BitmapScalingMode.HighQuality);
        root.Children.Add(weaponImg);

        // Titulo
        var title = new StackPanel { Margin = new Thickness(36, 28, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new Rectangle { Width = 9, Height = 74, Fill = Brushes.White, Margin = new Thickness(0, 6, 14, 0) });
        row.Children.Add(Text("LOADOUT", 88, Brushes.White));
        title.Children.Add(row);
        var sub = Text("GERENCIAR INVENTÁRIO", 20, new SolidColorBrush(Color.FromRgb(170, 170, 170)));
        sub.FontStyle = FontStyles.Italic; sub.Margin = new Thickness(4, -6, 0, 0);
        title.Children.Add(sub);
        root.Children.Add(title);

        // Resumo do loadout
        status.FontFamily = Font; status.FontSize = 22; status.Foreground = new SolidColorBrush(Color.FromRgb(225, 225, 225));
        status.Margin = new Thickness(40, 0, 0, 168);
        status.HorizontalAlignment = HorizontalAlignment.Left; status.VerticalAlignment = VerticalAlignment.Bottom;
        root.Children.Add(status);

        // Barra de baixo: abas + cartoes
        var bar = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(40, 0, 40, 26) };
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        foreach (var t in new[] { tabPrim, tabSec }) {
            t.FontFamily = Font; t.Margin = new Thickness(0, 0, 18, 0); t.Cursor = Cursors.Hand;
            t.VerticalAlignment = VerticalAlignment.Bottom;
            tabs.Children.Add(t);
        }
        tabPrim.MouseLeftButtonUp += (s, e) => SetTab(true);
        tabSec.MouseLeftButtonUp += (s, e) => SetTab(false);
        var faca = Text("Faca: sempre equipada", 16, new SolidColorBrush(Color.FromRgb(140, 140, 140)));
        faca.VerticalAlignment = VerticalAlignment.Bottom;
        tabs.Children.Add(faca);
        bar.Children.Add(tabs);

        scroller.Content = cards;
        scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        scroller.PreviewMouseWheel += (s, e) => { scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta); e.Handled = true; };
        bar.Children.Add(scroller);
        root.Children.Add(bar);

        // 1 = primaria, 2 = secundaria; setas trocam a arma
        KeyDown += (s, e) => {
            if (e.Key == Key.D1 || e.Key == Key.NumPad1) SetTab(true);
            else if (e.Key == Key.D2 || e.Key == Key.NumPad2) SetTab(false);
            else if (e.Key == Key.Left || e.Key == Key.Right) Step(e.Key == Key.Right ? 1 : -1);
        };

        SetTab(true);
    }

    void SetTab(bool prim)
    {
        primaryTab = prim;
        StyleTab(tabPrim, "Primária", prim);
        StyleTab(tabSec, "Secundária", !prim);
        BuildCards();
        ShowWeapon(prim ? primary : secondary);
    }

    static void StyleTab(TextBlock t, string name, bool active)
    {
        t.Text = name;
        t.FontSize = active ? 26 : 18;
        t.Foreground = active ? Brushes.White : new SolidColorBrush(Color.FromRgb(150, 150, 150));
    }

    void BuildCards()
    {
        cards.Children.Clear();
        var list = primaryTab ? Primaries : Secondaries;
        var current = primaryTab ? primary : secondary;
        foreach (var w in list) {
            bool sel = w == current;
            var panel = new StackPanel();
            panel.Children.Add(Text(w.Name, 22, sel ? Brushes.White : new SolidColorBrush(Color.FromRgb(210, 210, 210))));
            var d = Text("\"" + w.Desc + "\"", 13, new SolidColorBrush(Color.FromRgb(150, 150, 150)));
            d.FontFamily = new FontFamily("Segoe UI"); d.FontStyle = FontStyles.Italic; d.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(d);
            var card = new Border {
                Width = 215, Height = 92, Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(12, 8, 10, 8),
                Background = new SolidColorBrush(sel ? Color.FromArgb(235, 48, 48, 48) : Color.FromArgb(215, 22, 22, 22)),
                BorderBrush = sel ? Brushes.White : new SolidColorBrush(Color.FromRgb(120, 120, 120)),
                BorderThickness = new Thickness(sel ? 5 : 3, 0, 0, 0),
                Child = panel, Cursor = Cursors.Hand
            };
            var pick = w;
            card.MouseLeftButtonUp += (s, e) => Select(pick);
            cards.Children.Add(card);
        }
    }

    void Step(int dir)
    {
        var list = primaryTab ? Primaries : Secondaries;
        int i = Array.IndexOf(list, primaryTab ? primary : secondary);
        Select(list[(i + dir + list.Length) % list.Length]);
    }

    void Select(Weapon w)
    {
        if (primaryTab) primary = w; else secondary = w;
        SaveIni();
        BuildCards();
        ShowWeapon(w);
    }

    void ShowWeapon(Weapon w)
    {
        weaponImg.Source = LoadTga(Path.Combine(cstrike, "gfx\\vgui\\" + w.Img + ".tga"));
        weaponImg.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        status.Text = "PRIMÁRIA: " + primary.Name.ToUpper() + "  /  SECUNDÁRIA: " + secondary.Name.ToUpper() + "  /  FACA";
    }

    // ---- loadout.ini (lido pelo tdm_core a cada respawn) --------------------
    string IniPath { get { return Path.Combine(cstrike, "tdm\\loadout.ini"); } }

    void LoadIni()
    {
        primary = Primaries[0]; secondary = Secondaries[0];
        if (!File.Exists(IniPath)) return;
        foreach (var line in File.ReadAllLines(IniPath)) {
            var kv = line.Split(new[] { '=' }, 2);
            if (kv.Length != 2) continue;
            string k = kv[0].Trim().ToLower(), v = kv[1].Trim().ToLower();
            if (k == "primary") primary = Primaries.FirstOrDefault(w => w.Id == v) ?? primary;
            else if (k == "secondary") secondary = Secondaries.FirstOrDefault(w => w.Id == v) ?? secondary;
        }
    }

    void SaveIni()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(IniPath));
        File.WriteAllText(IniPath, "primary=" + primary.Id + "\r\nsecondary=" + secondary.Id + "\r\n");
    }

    // ---- desenho ------------------------------------------------------------
    static TextBlock Text(string s, double size, Brush color)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = color, FontFamily = Font };
    }

    static Brush Radial(double cx, double cy, double r, Color inner, Color outer)
    {
        var b = new RadialGradientBrush(inner, outer) { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = r, RadiusY = r * 1.25 };
        return b;
    }

    static Brush BrickBrush()
    {
        // um bloco de 2 fileiras (a de baixo deslocada meio tijolo), repetido
        var mortar = new Pen(new SolidColorBrush(Color.FromRgb(34, 34, 34)), 4);
        var g = new GeometryGroup();
        g.Children.Add(new LineGeometry(new Point(0, 0), new Point(140, 0)));
        g.Children.Add(new LineGeometry(new Point(0, 40), new Point(140, 40)));
        g.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, 40)));
        g.Children.Add(new LineGeometry(new Point(70, 40), new Point(70, 80)));
        var bricks = new GeometryDrawing(new SolidColorBrush(Color.FromRgb(74, 72, 70)), mortar, new RectangleGeometry(new Rect(0, 0, 140, 80)));
        var dg = new DrawingGroup();
        dg.Children.Add(bricks);
        dg.Children.Add(new GeometryDrawing(null, mortar, g));
        return new DrawingBrush(dg) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 140, 80), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 140, 80), ViewboxUnits = BrushMappingMode.Absolute };
    }

    // TGA 24/32 bits sem compressao -> imagem WPF.
    // shortcut: nao le TGA com RLE; todas as gfx/vgui do CS 1.6 sao sem compressao.
    static BitmapSource LoadTga(string path)
    {
        if (!File.Exists(path)) return null;
        var d = File.ReadAllBytes(path);
        int type = d[2], w = d[12] | d[13] << 8, h = d[14] | d[15] << 8, bp = d[16] / 8;
        bool topDown = (d[17] & 0x20) != 0;
        if (type != 2 || (bp != 3 && bp != 4)) return null;
        int o = 18 + d[0];
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) {
            int sy = topDown ? y : h - 1 - y;
            for (int x = 0; x < w; x++) {
                int s = o + (sy * w + x) * bp, t = (y * w + x) * 4;
                px[t] = d[s]; px[t + 1] = d[s + 1]; px[t + 2] = d[s + 2];
                px[t + 3] = bp == 4 ? d[s + 3] : (byte)255;
            }
        }
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
    }
}
