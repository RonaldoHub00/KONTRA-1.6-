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
