// KONTRA 1.6 - estilo visual compartilhado por todas as telas do launcher.
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public static class Ui
{
    public static readonly FontFamily Font = new FontFamily("Bahnschrift SemiBold Condensed, Impact");

    // ---- desenho ------------------------------------------------------------
    public static TextBlock Text(string s, double size, Brush color)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = color, FontFamily = Font };
    }

    public static Brush Radial(double cx, double cy, double r, Color inner, Color outer)
    {
        var b = new RadialGradientBrush(inner, outer) { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = r, RadiusY = r * 1.25 };
        return b;
    }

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

    // ---- tela padrao --------------------------------------------------------
    // Transforma um Grid em tela 1280x720: tijolos + foco de luz + vinheta + titulo com barra branca.
    public static void Decorate(Grid g, string title, string subtitle)
    {
        g.Width = 1280; g.Height = 720; g.ClipToBounds = true;
        g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = BrickBrush() });
        g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = Radial(0.5, 0.45, 0.42, Color.FromArgb(110, 255, 244, 225), Color.FromArgb(0, 255, 244, 225)) });
        g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = Radial(0.5, 0.5, 0.75, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(235, 0, 0, 0)) });
        if (title == null) return;
        var head = new StackPanel { Margin = new Thickness(36, 28, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new System.Windows.Shapes.Rectangle { Width = 9, Height = 74, Fill = Brushes.White, Margin = new Thickness(0, 6, 14, 0) });
        row.Children.Add(Text(title, 88, Brushes.White));
        head.Children.Add(row);
        var sub = Text(subtitle ?? "", 20, Gray(170));
        sub.FontStyle = FontStyles.Italic; sub.Margin = new Thickness(4, -6, 0, 0);
        head.Children.Add(sub);
        g.Children.Add(head);
    }

    // Cartao escuro translucido com borda branca a esquerda (selecionado = mais claro e borda grossa)
    public static Border Card(UIElement child, bool selected)
    {
        var b = new Border { Child = child, Padding = new Thickness(12, 8, 10, 8) };
        StyleCard(b, selected);
        return b;
    }

    public static void StyleCard(Border b, bool selected)
    {
        b.Background = new SolidColorBrush(selected ? Color.FromArgb(235, 48, 48, 48) : Color.FromArgb(215, 22, 22, 22));
        b.BorderBrush = selected ? Brushes.White : Gray(120);
        b.BorderThickness = new Thickness(selected ? 5 : 3, 0, 0, 0);
    }

    // Botao no estilo dos cartoes; clareia com o mouse em cima
    public static Border Button(string text, double size, System.Action click)
    {
        var b = Card(Text(text, size, Brushes.White), false);
        b.Cursor = System.Windows.Input.Cursors.Hand;
        b.MouseEnter += (s, e) => StyleCard(b, true);
        b.MouseLeave += (s, e) => StyleCard(b, false);
        b.MouseLeftButtonUp += (s, e) => click();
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
        return new Border { Width = size, Height = size, Background = new SolidColorBrush(Color.FromArgb(160, 60, 60, 60)), Child = txt };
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
