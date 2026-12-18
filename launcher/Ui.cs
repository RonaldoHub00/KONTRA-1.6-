// KONTRA 1.6 - estilo visual compartilhado por todas as telas do launcher.
// Visual "vidro fosco": fundo grafite com manchas de luz, paineis translucidos com borda fina,
// cabecalhos em pilula com trofeus e animacoes curtas (entrada em cascata, hover, clique).
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

public static class Ui
{
    public static readonly FontFamily Font = new FontFamily("Bahnschrift SemiBold Condensed, Impact");
    public static readonly FontFamily BodyFont = new FontFamily("Segoe UI");
    public static readonly Color GoldColor = Color.FromRgb(240, 196, 90);
    public static readonly Brush Gold = Frozen(new SolidColorBrush(GoldColor));

    static T Frozen<T>(T b) where T : Freezable { b.Freeze(); return b; }

    // ---- desenho ------------------------------------------------------------
    public static TextBlock Text(string s, double size, Brush color)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = color, FontFamily = Font };
    }

    // Texto pequeno de corpo/legenda (Segoe UI)
    public static TextBlock Body(string s, double size, Brush color)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = color, FontFamily = BodyFont };
    }

    // "RANKING" -> "R A N K I N G" com espaco fino: o WPF nao tem letter-spacing
    public static string Spaced(string s)
    {
        return string.Join("\u200A", s.Select(c => c.ToString()).ToArray());
    }

    public static Brush Radial(double cx, double cy, double r, Color inner, Color outer)
    {
        var b = new RadialGradientBrush(inner, outer) { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = r, RadiusY = r * 1.25 };
        return b;
    }

    // Mantido por compatibilidade; as telas usam Background()
    public static Brush BrickBrush()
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

    public static Brush Gray(byte v) { return new SolidColorBrush(Color.FromRgb(v, v, v)); }

    static Brush VGrad(Color top, Color bottom)
    {
        return Frozen(new LinearGradientBrush(top, bottom, 90));
    }

    // ---- fundo ----------------------------------------------------------------
    // Grafite com manchas de luz suaves (gradientes radiais, sem BlurEffect) e vinheta.
    // Cada mancha fica em BitmapCache: a que se move so e transladada pela placa de video.
    public static FrameworkElement Background()
    {
        var g = new Grid { IsHitTestVisible = false };
        g.Children.Add(new Rectangle { Fill = VGrad(Color.FromRgb(20, 20, 23), Color.FromRgb(7, 7, 9)) });
        var blobs = new Canvas(); // Canvas nao corta as manchas que passam da borda (o Grid cortava e a borda aparecia ao mover)
        blobs.Children.Add(Blob(-260, -300, 900, 760, 60, 0, 0));
        blobs.Children.Add(Blob(760, 320, 820, 700, 46, -90, -50));
        blobs.Children.Add(Blob(380, 520, 620, 420, 24, 120, -40));
        g.Children.Add(blobs);
        var vignette = new Rectangle { Fill = Frozen((Brush)Radial(0.5, 0.45, 0.8, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(150, 0, 0, 0))) };
        g.Children.Add(vignette);
        return g;
    }

    // Mancha de luz; dx/dy != 0 = flutua devagar ate (dx,dy) e volta, para sempre
    static FrameworkElement Blob(double x, double y, double w, double h, byte alpha, double dx, double dy)
    {
        var e = new Ellipse {
            Width = w, Height = h,
            Fill = Frozen(new RadialGradientBrush(Color.FromArgb(alpha, 235, 235, 245), Color.FromArgb(0, 235, 235, 245))),
            CacheMode = new BitmapCache()
        };
        Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
        if (dx != 0 || dy != 0) {
            var t = new TranslateTransform();
            e.RenderTransform = t;
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, dx, TimeSpan.FromSeconds(14)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, dy, TimeSpan.FromSeconds(11)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
        }
        return e;
    }

    // Barra de rolagem vertical fina e translucida (as horizontais ficam no padrao); vale para a tela toda via Decorate
    static readonly Style SlimScrollBar = (Style)System.Windows.Markup.XamlReader.Parse(
        "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'><Style.Triggers>" +
        "<Trigger Property='Orientation' Value='Vertical'><Setter Property='Width' Value='6'/><Setter Property='MinWidth' Value='6'/>" +
        "<Setter Property='Margin' Value='6,0,0,0'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
        "<Border CornerRadius='3' Background='#14FFFFFF'><Track Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb>" +
        "<Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='#60FFFFFF'/></ControlTemplate></Thumb.Template>" +
        "</Thumb></Track.Thumb></Track></Border></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers></Style>");

    // ---- tela padrao --------------------------------------------------------
    // Transforma um Grid em tela 1280x720: fundo grafite + titulo no canto (title null = so o fundo).
    public static void Decorate(Grid g, string title, string subtitle)
    {
        g.Width = 1280; g.Height = 720; g.ClipToBounds = true;
        g.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = SlimScrollBar;
        g.Children.Add(Background());
        if (title != null) g.Children.Add(Title(title, subtitle));
    }

    // Titulo condensado grande + legenda pequena espacada + linha que some para a direita
    public static FrameworkElement Title(string title, string subtitle)
    {
        var head = new StackPanel { Margin = new Thickness(40, 26, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        head.Children.Add(Text(title, 72, Brushes.White));
        var line = new Rectangle {
            Height = 2, Width = 260, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, -2, 0, 8),
            Fill = Frozen(new LinearGradientBrush(Color.FromArgb(220, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 0))
        };
        head.Children.Add(line);
        var sub = Body(Spaced((subtitle ?? "").ToUpper()), 13, Gray(150));
        sub.Margin = new Thickness(3, 0, 0, 0);
        head.Children.Add(sub);
        AnimateIn(head, 0);
        return head;
    }

    // ---- vidro --------------------------------------------------------------
    static readonly Brush GlassFill = VGrad(Color.FromArgb(150, 52, 52, 58), Color.FromArgb(175, 20, 20, 24));
    static readonly Brush GlassFillLit = VGrad(Color.FromArgb(205, 78, 78, 86), Color.FromArgb(205, 40, 40, 46));
    static readonly Brush GlassEdge = VGrad(Color.FromArgb(80, 255, 255, 255), Color.FromArgb(16, 255, 255, 255));
    static readonly Brush GlassEdgeLit = VGrad(Color.FromArgb(170, 255, 255, 255), Color.FromArgb(50, 255, 255, 255));
    static readonly Brush Highlight = Frozen(new LinearGradientBrush(new GradientStopCollection {
        new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(90, 255, 255, 255), 0.5),
        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, 0));

    // Painel de vidro fosco: gradiente translucido, borda clara de 1px, cantos 14, sombra e brilho no topo
    public static Border Glass(UIElement child)
    {
        var inner = new Grid();
        inner.Children.Add(child);
        inner.Children.Add(new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, -1, 18, 0), Fill = Highlight, IsHitTestVisible = false });
        var b = new Border {
            Child = inner, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 14, 18, 14),
            Background = GlassFill, BorderBrush = GlassEdge, BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 8, Direction = 270, Opacity = 0.55 }
        };
        return b;
    }

    // Pilula de cabecalho ("LEADERBOARD"): trofeus prata/ouro/bronze em podio + titulo espacado
    public static FrameworkElement GlassHeader(string title)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var podium = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        var t2 = Trophy(15, 2); t2.VerticalAlignment = VerticalAlignment.Bottom;
        var t1 = Trophy(20, 1); t1.Margin = new Thickness(1, 0, 1, 0);
        var t3 = Trophy(15, 3); t3.VerticalAlignment = VerticalAlignment.Bottom;
        podium.Children.Add(t2); podium.Children.Add(t1); podium.Children.Add(t3);
        row.Children.Add(podium);
        var txt = Text(Spaced(title.ToUpper()), 17, Brushes.White);
        txt.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(txt);
        return new Border {
            Child = row, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 6, 18, 6),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Background = GlassFillLit, BorderBrush = GlassEdge, BorderThickness = new Thickness(1)
        };
    }

    // Trofeu desenhado com formas: 1 ouro, 2 prata, 3 bronze (outro = cinza)
    public static FrameworkElement Trophy(double size, int place)
    {
        Color hi, lo;
        if (place == 1) { hi = Color.FromRgb(255, 226, 130); lo = Color.FromRgb(196, 140, 34); }
        else if (place == 2) { hi = Color.FromRgb(240, 240, 246); lo = Color.FromRgb(140, 142, 152); }
        else if (place == 3) { hi = Color.FromRgb(236, 168, 112); lo = Color.FromRgb(146, 86, 44); }
        else { hi = Color.FromRgb(150, 150, 150); lo = Color.FromRgb(80, 80, 80); }
        var fill = Frozen(new LinearGradientBrush(hi, lo, 60));
        var c = new Canvas { Width = 24, Height = 24 };
        c.Children.Add(new Path { Fill = fill, Data = Geometry.Parse("M6,3 H18 V8 C18,12 15.3,14.6 12,14.6 C8.7,14.6 6,12 6,8 Z M10.8,14 H13.2 V18 H10.8 Z M7.5,18 H16.5 V21.5 H7.5 Z") });
        c.Children.Add(new Path { Stroke = fill, StrokeThickness = 1.7, Data = Geometry.Parse("M6,5 H3.6 C3.6,9 5,10.6 7.2,11 M18,5 H20.4 C20.4,9 19,10.6 16.8,11") });
        c.Children.Add(new Path { Fill = Frozen(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255))), Data = Geometry.Parse("M8,4.2 H9.6 V9 C9.6,10.5 10.2,11.6 11,12.4 C9.2,12 8,10.4 8,8.4 Z") });
        return new Viewbox { Width = size, Height = size, Child = c };
    }

    // ---- animacoes ------------------------------------------------------------
    static readonly IEasingFunction EaseOut = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });

    // RenderTransform = [escala (hover/clique), deslocamento (entrada), deslocamento (hover)]
    static TransformGroup Tf(FrameworkElement e)
    {
        var g = e.RenderTransform as TransformGroup;
        if (g != null && g.Children.Count == 3 && g.Children[0] is ScaleTransform && g.Children[2] is TranslateTransform) return g;
        g = new TransformGroup();
        g.Children.Add(new ScaleTransform());
        g.Children.Add(new TranslateTransform());
        g.Children.Add(new TranslateTransform());
        e.RenderTransform = g;
        e.RenderTransformOrigin = new Point(0.5, 0.5);
        return g;
    }

    static void Anim(Animatable target, DependencyProperty p, double to, int ms)
    {
        target.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = EaseOut });
    }

    // Entrada em cascata: aparece subindo 14px, atraso index*40ms (limitado a 15 itens para listas longas)
    public static void AnimateIn(FrameworkElement e, int index)
    {
        var move = (TranslateTransform)Tf(e).Children[1];
        var delay = TimeSpan.FromMilliseconds(Math.Min(index, 15) * 40);
        var dur = TimeSpan.FromMilliseconds(320);
        e.Opacity = 0; // valor base: fica invisivel durante o atraso; a animacao segura o 1 no fim
        e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { BeginTime = delay, EasingFunction = EaseOut });
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, dur) { BeginTime = delay, EasingFunction = EaseOut });
    }

    // Hover: sobe 3px com brilho branco; clique: encolhe para 97%
    public static void Hover(FrameworkElement e)
    {
        var g = Tf(e);
        var scale = (ScaleTransform)g.Children[0];
        var lift = (TranslateTransform)g.Children[2];
        e.Cursor = Cursors.Hand;
        Effect original = null;
        DropShadowEffect glow = null;
        e.MouseEnter += (s, a) => {
            Anim(lift, TranslateTransform.YProperty, -3, 180);
            if (glow == null) {
                original = e.Effect;
                glow = new DropShadowEffect { Color = Colors.White, BlurRadius = 22, ShadowDepth = 0, Opacity = 0 };
                e.Effect = glow;
            }
            Anim(glow, DropShadowEffect.OpacityProperty, 0.28, 180);
        };
        e.MouseLeave += (s, a) => {
            Anim(lift, TranslateTransform.YProperty, 0, 220);
            Anim(scale, ScaleTransform.ScaleXProperty, 1, 150);
            Anim(scale, ScaleTransform.ScaleYProperty, 1, 150);
            if (glow == null) return;
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)) { EasingFunction = EaseOut };
            var mine = glow;
            fade.Completed += (s2, a2) => { if (glow == mine && !e.IsMouseOver) { e.Effect = original; glow = null; } }; // devolve a sombra original
            glow.BeginAnimation(DropShadowEffect.OpacityProperty, fade);
        };
        e.PreviewMouseLeftButtonDown += (s, a) => {
            Anim(scale, ScaleTransform.ScaleXProperty, 0.97, 90);
            Anim(scale, ScaleTransform.ScaleYProperty, 0.97, 90);
        };
        e.PreviewMouseLeftButtonUp += (s, a) => {
            Anim(scale, ScaleTransform.ScaleXProperty, 1, 160);
            Anim(scale, ScaleTransform.ScaleYProperty, 1, 160);
        };
    }

    // ---- cartoes e botoes -----------------------------------------------------
    // Cartao de vidro (selecionado = mais claro e borda mais forte)
    public static Border Card(UIElement child, bool selected)
    {
        var b = new Border { Child = child, Padding = new Thickness(12, 8, 10, 8) };
        StyleCard(b, selected);
        return b;
    }

    public static void StyleCard(Border b, bool selected)
    {
        b.CornerRadius = new CornerRadius(12);
        b.Background = selected ? GlassFillLit : GlassFill;
        b.BorderBrush = selected ? GlassEdgeLit : GlassEdge;
        b.BorderThickness = new Thickness(1);
    }

    // Botao de vidro com texto centralizado; clareia, sobe e brilha com o mouse em cima
    public static Border Button(string text, double size, System.Action click)
    {
        var t = Text(text, size, Brushes.White);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Card(t, false);
        b.MouseEnter += (s, e) => StyleCard(b, true);
        b.MouseLeave += (s, e) => StyleCard(b, false);
        b.MouseLeftButtonUp += (s, e) => click();
        Hover(b);
        return b;
    }

    // Logo colorido do time num quadrado size x size (sem PNG: as iniciais do nome)
    public static FrameworkElement TeamLogo(Team t, double size)
    {
        var src = Data.Logo(t);
        if (src != null) {
            var img = new Image { Source = src, Width = size, Height = size, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }
        string name = t == null ? "?" : t.Name;
        var txt = Text(name.Length > 3 ? name.Substring(0, 3).ToUpper() : name.ToUpper(), size * 0.36, Gray(200));
        txt.HorizontalAlignment = HorizontalAlignment.Center; txt.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.18), Background = new SolidColorBrush(Color.FromArgb(160, 60, 60, 60)), Child = txt };
    }

    // TGA 24/32 bits sem compressao -> imagem WPF.
    // shortcut: nao le TGA com RLE; todas as gfx/vgui do CS 1.6 sao sem compressao.
    public static BitmapSource LoadTga(string path)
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
