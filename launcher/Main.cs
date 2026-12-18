// KONTRA 1.6 - launcher: Main, janela principal, navegacao e tela inicial.
// WPF sem XAML, compilado pelo csc.exe do .NET Framework que ja vem no Windows
// (C# 5: sem $"", sem ?.). O exe fica na raiz da pasta do MOD (deploy.ps1).
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        string cs = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cstrike");
        // so um launcher por vez: dois abertos sobrescreviam o save um do outro
        bool first;
        var single = new System.Threading.Mutex(true, "KONTRA16_Launcher", out first);
        if (!first && args.Length == 0) {
            MessageBox.Show("O KONTRA 1.6 já está aberto.", "KONTRA 1.6");
            return;
        }
        GC.KeepAlive(single);
        if (args.Contains("--teste")) { Environment.Exit(LoadoutPage.SelfTest(cs)); }
        if (args.Contains("--teste-mapas")) { Environment.Exit(Data.SelfTestMapNames()); }
        if (args.Contains("--teste-carreira")) { Data.Load(); Environment.Exit(CareerEngine.SelfTest()); } // usa os times reais
        if (!Directory.Exists(cs)) {
            MessageBox.Show("Pasta cstrike não encontrada.\nO KONTRA.exe precisa ficar na pasta do Counter-Strike 1.6.", "KONTRA 1.6");
            return;
        }
        var app = new Application();
        Data.Load();
        app.Run(new MainWindow());
    }
}

class MainWindow : Window
{
    public MainWindow()
    {
        Title = "KONTRA 1.6";
        Width = 1280; Height = 760;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // Tudo e desenhado em 1280x720 e escalado pelo Viewbox
        var host = new Grid { Width = 1280, Height = 720, ClipToBounds = true };
        Content = new Viewbox { Child = host };
        Nav.Init(host);
        PreviewKeyDown += (s, e) => {
            if (e.Key == Key.Escape && !(Nav.Current is HomePage)) { Nav.Home(); e.Handled = true; }
        };
        Nav.Home();
    }
}

// Troca a tela mostrada na janela principal
public static class Nav
{
    static Grid host;
    public static UIElement Current { get { return host.Children.Count > 0 ? host.Children[0] : null; } }

    public static void Init(Grid h) { host = h; }

    public static void Go(UIElement page)
    {
        host.Children.Clear();
        host.Children.Add(page);
        var f = page as FrameworkElement;
        if (f != null && f.Focusable) f.Loaded += (s, e) => Keyboard.Focus(f);
    }

    public static void Home() { Go(new HomePage()); }
}

class HomePage : Grid
{
    public HomePage()
    {
        Ui.Decorate(this, null, null);

        // AK-47 inclinada a direita, como na tela de Loadout
        var ak = new Image {
            Source = Ui.LoadTga(Path.Combine(Data.Cstrike, "gfx\\vgui\\ak47.tga")),
            Width = 700, Height = 230, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 120, 30, 0), RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(-14),
            Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 38, Direction = 300, BlurRadius = 18, Opacity = 0.75 }
        };
        RenderOptions.SetBitmapScalingMode(ak, BitmapScalingMode.HighQuality);
        Children.Add(ak);

        var left = new StackPanel { Margin = new Thickness(60, 60, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new System.Windows.Shapes.Rectangle { Width = 12, Height = 118, Fill = Brushes.White, Margin = new Thickness(0, 10, 18, 0) });
        row.Children.Add(Ui.Text("KONTRA 1.6", 140, Brushes.White));
        left.Children.Add(row);
        var sub = Ui.Text("COUNTER-STRIKE 1.6  /  MATA-MATA POR TIMES 5 CONTRA 5", 22, Ui.Gray(170));
        sub.FontStyle = FontStyles.Italic; sub.Margin = new Thickness(6, -10, 0, 40);
        left.Children.Add(sub);

        AddButton(left, "JOGAR CAMPEONATO", () => Nav.Go(new CareerPage()));
        AddButton(left, "PARTIDA RÁPIDA", () => Nav.Go(new QuickMatchPage()));
        AddButton(left, "LOADOUT", () => Nav.Go(new LoadoutPage()));
        AddButton(left, "TIMES", () => Nav.Go(new TeamsPage()));
        AddButton(left, "SAIR", () => Application.Current.Shutdown());
        Children.Add(left);

        var hint = Ui.Text("ESC volta para este menu", 16, Ui.Gray(130));
        hint.Margin = new Thickness(0, 0, 40, 26);
        hint.HorizontalAlignment = HorizontalAlignment.Right; hint.VerticalAlignment = VerticalAlignment.Bottom;
        Children.Add(hint);
    }

    static void AddButton(Panel p, string text, Action click)
    {
        var b = Ui.Button(text, 34, click);
        b.Width = 400; b.Margin = new Thickness(6, 0, 0, 12); b.Padding = new Thickness(18, 6, 10, 6);
        p.Children.Add(b);
    }
}
