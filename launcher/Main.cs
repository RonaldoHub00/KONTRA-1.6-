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
using System.Windows.Media.Animation;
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
        if (args.Contains("--teste-lobby")) { Environment.Exit(Lobby.SelfTest()); }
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

// Troca a tela mostrada na janela principal, com transicao: a antiga some subindo, a nova entra subindo
public static class Nav
{
    static Grid host;
    // a ultima filha e a tela atual (as anteriores ainda podem estar sumindo por cima do fundo)
    public static UIElement Current { get { return host.Children.Count > 0 ? host.Children[host.Children.Count - 1] : null; } }

    public static void Init(Grid h) { host = h; }

    public static void Go(UIElement page)
    {
        var old = Current as FrameworkElement;
        if (page == old) return;
        if (host.Children.Contains(page)) host.Children.Remove(page);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (old != null) {
            old.IsHitTestVisible = false;
            var up = new TranslateTransform();
            old.RenderTransform = up;
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease };
            fade.Completed += (s, e) => host.Children.Remove(old);
            old.BeginAnimation(UIElement.OpacityProperty, fade);
            up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-12, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        }
        host.Children.Add(page);
        var f = page as FrameworkElement;
        if (f == null) return;
        var slide = new TranslateTransform();
        f.RenderTransform = slide;
        f.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });
        if (f.Focusable) f.Loaded += (s, e) => Keyboard.Focus(f);
    }

    public static void Home() { Go(new HomePage()); }
}

class HomePage : Grid
{
    int index = 2;

    public HomePage()
    {
        Ui.Decorate(this, null, null);

        // AK-47 inclinada a direita, como na tela de Loadout (a moldura anima, a imagem fica girada)
        var ak = new Image {
            Source = Ui.LoadTga(Path.Combine(Data.Cstrike, "gfx\\vgui\\ak47.tga")),
            Width = 660, Height = 220, Stretch = Stretch.Uniform,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-14),
            Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 34, Direction = 300, BlurRadius = 20, Opacity = 0.7 }
        };
        RenderOptions.SetBitmapScalingMode(ak, BitmapScalingMode.HighQuality);
        var akBox = new Border { Child = ak, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 110, 20, 0) };
        Ui.AnimateIn(akBox, 4);
        Children.Add(akBox);

        var left = new StackPanel { Margin = new Thickness(64, 48, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var title = Ui.Text("KONTRA 1.6", 128, Brushes.White);
        Ui.AnimateIn(title, 0);
        left.Children.Add(title);
        var sub = Ui.Body(Ui.Spaced("COUNTER-STRIKE 1.6  ·  MATA-MATA POR TIMES 5 CONTRA 5"), 13, Ui.Gray(150));
        sub.Margin = new Thickness(6, -8, 0, 30);
        Ui.AnimateIn(sub, 1);
        left.Children.Add(sub);

        AddButton(left, "JOGAR CAMPEONATO", "Carreira com Suíço, playoffs e ranking", () => Nav.Go(new CareerPage()));
        AddButton(left, "PARTIDA RÁPIDA", "Amistoso 5 contra 5 em qualquer mapa", () => Nav.Go(new QuickMatchPage()));
        AddButton(left, "MULTIPLAYER", "Campeonato com amigos pelo Radmin VPN", () => Nav.Go(new LobbyPage()));
        AddButton(left, "LOADOUT", "Armas, facas, luvas e skins", () => Nav.Go(new LoadoutPage()));
        AddButton(left, "TIMES", "Ranking dos times por rating", () => Nav.Go(new TeamsPage()));
        AddButton(left, "SAIR", "Fechar o launcher", () => Application.Current.Shutdown());
        Children.Add(left);

        var hint = Ui.Body("ESC volta para este menu", 13, Ui.Gray(120));
        hint.Margin = new Thickness(0, 0, 40, 24);
        hint.HorizontalAlignment = HorizontalAlignment.Right; hint.VerticalAlignment = VerticalAlignment.Bottom;
        Children.Add(hint);
    }

    // Cartao de vidro: numero, titulo, descricao e seta; clareia, sobe e brilha com o mouse
    void AddButton(Panel p, string text, string desc, Action click)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var num = Ui.Body((index - 1).ToString("00"), 13, Ui.Gray(130));
        num.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(num);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Ui.Text(text, 28, Brushes.White));
        var d = Ui.Body(desc, 12, Ui.Gray(150));
        d.Margin = new Thickness(1, -3, 0, 0);
        words.Children.Add(d);
        Grid.SetColumn(words, 1);
        g.Children.Add(words);
        var arrow = Ui.Text("›", 36, Ui.Gray(170));
        arrow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(arrow, 2);
        g.Children.Add(arrow);

        var b = Ui.Card(g, false);
        b.Width = 440; b.Margin = new Thickness(0, 0, 0, 4); b.Padding = new Thickness(18, 8, 18, 9); // margem 4: 6 cartoes cabem em 720
        b.MouseEnter += (s, e) => { Ui.StyleCard(b, true); arrow.Foreground = Brushes.White; };
        b.MouseLeave += (s, e) => { Ui.StyleCard(b, false); arrow.Foreground = Ui.Gray(170); };
        b.MouseLeftButtonUp += (s, e) => click();
        Ui.Hover(b);
        Ui.AnimateIn(b, index++);
        p.Children.Add(b);
    }
}
