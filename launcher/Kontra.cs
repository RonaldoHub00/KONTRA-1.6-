// KONTRA 1.6 - tela de Loadout (grava cstrike\tdm\loadout.ini, lido pelo tdm_core).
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

class Weapon
{
    public string Id, Name, Img, Desc;
    public Weapon(string id, string name, string img, string desc) { Id = id; Name = name; Img = img; Desc = desc; }
}

public class LoadoutPage : Grid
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

    readonly string cstrike;
    // Facas com luvas: kontra\knives.json (tools\import-knives.ps1); Img = PNG de preview, Desc = luvas
    readonly Weapon[] Knives;
    Weapon primary, secondary, knife;
    int tab;   // 0 = primaria, 1 = secundaria, 2 = faca
    // Skins de armas: arma -> skins (Img = PNG de preview, Desc = luvas); escolha: arma -> Id
    readonly Dictionary<string, List<Weapon>> skins = new Dictionary<string, List<Weapon>>();
    readonly Dictionary<string, string> chosenSkin = new Dictionary<string, string>();
    readonly StackPanel skinRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };

    readonly Image weaponImg = new Image();
    readonly TextBlock status = new TextBlock();
    readonly TextBlock tabPrim = new TextBlock(), tabSec = new TextBlock(), tabKnife = new TextBlock();
    const double TabWidth = 150;
    readonly TranslateTransform tabSlide = new TranslateTransform();
    readonly Border tabIndicator = new Border {
        Width = TabWidth, CornerRadius = new CornerRadius(16), HorizontalAlignment = HorizontalAlignment.Left,
        Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
        BorderThickness = new Thickness(1)
    };
    readonly StackPanel cards = new StackPanel { Orientation = Orientation.Horizontal };
    readonly ScrollViewer scroller = new ScrollViewer();

    // Carrega todas as imagens de arma; codigo de saida = numero de falhas
    public static int SelfTest(string cs)
    {
        int fails = 0;
        foreach (var w in Primaries.Concat(Secondaries)) {
            var b = Ui.LoadTga(Path.Combine(cs, "gfx\\vgui\\" + w.Img + ".tga"));
            if (b == null || b.PixelWidth < 64) { Console.WriteLine("FALHOU " + w.Img); fails++; }
        }
        Console.WriteLine(fails == 0 ? "ok" : fails + " falhas");
        return fails;
    }

    public LoadoutPage()
    {
        cstrike = Data.Cstrike;
        Knives = new[] { new Weapon("default", "Faca padrão", "", "A faca original do CS 1.6.") }
            .Concat(KnifeCatalog.Load(Data.ModDir).Select(k => new Weapon(k.Id, k.Name, k.Preview, k.Gloves == "" ? "Sem luvas" : k.Gloves)))
            .ToArray();
        foreach (var sk in SkinCatalog.Load(Data.ModDir)) {
            if (!skins.ContainsKey(sk.Weapon)) skins[sk.Weapon] = new List<Weapon>();
            skins[sk.Weapon].Add(new Weapon(sk.Id, sk.Name.Contains("|") ? sk.Name.Substring(sk.Name.IndexOf('|') + 1).Trim() : sk.Name, sk.Preview, sk.Gloves));
        }
        LoadIni();

        // Fundo: parede de tijolos + foco de luz + vinheta (o titulo vem depois, por cima da arma)
        Ui.Decorate(this, null, null);
        var root = this;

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
        root.Children.Add(Ui.Title("LOADOUT", "Gerenciar inventário"));

        // Resumo do loadout numa pilula de vidro no canto de cima
        status.FontFamily = Ui.Font; status.FontSize = 18; status.Foreground = new SolidColorBrush(Color.FromRgb(225, 225, 225));
        var statusBox = Ui.Glass(status);
        statusBox.Padding = new Thickness(16, 7, 16, 7); statusBox.CornerRadius = new CornerRadius(18);
        statusBox.Margin = new Thickness(0, 40, 40, 0);
        statusBox.HorizontalAlignment = HorizontalAlignment.Right; statusBox.VerticalAlignment = VerticalAlignment.Top;
        Ui.AnimateIn(statusBox, 1);
        root.Children.Add(statusBox);

        // Barra de baixo: abas (com indicador que desliza) + cartoes
        var bar = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(40, 0, 40, 26) };
        var tabCells = new Grid();
        tabCells.Children.Add(tabIndicator);
        var cellRow = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var t in new[] { tabPrim, tabSec, tabKnife }) {
            t.FontFamily = Ui.Font; t.FontSize = 19; t.Width = TabWidth; t.Padding = new Thickness(0, 6, 0, 6);
            t.TextAlignment = TextAlignment.Center; t.Cursor = Cursors.Hand; t.Background = Brushes.Transparent;
            cellRow.Children.Add(t);
        }
        tabCells.Children.Add(cellRow);
        var tabs = Ui.Glass(tabCells);
        tabs.Padding = new Thickness(4); tabs.CornerRadius = new CornerRadius(20);
        tabs.HorizontalAlignment = HorizontalAlignment.Left; tabs.Margin = new Thickness(0, 0, 0, 10);
        tabPrim.MouseLeftButtonUp += (s, e) => SetTab(0);
        tabSec.MouseLeftButtonUp += (s, e) => SetTab(1);
        tabKnife.MouseLeftButtonUp += (s, e) => SetTab(2);
        tabIndicator.RenderTransform = tabSlide;
        bar.Children.Add(skinRow);
        bar.Children.Add(tabs);

        scroller.Content = cards;
        scroller.Focusable = false; // senao as setas rolam a lista em vez de trocar a arma
        scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        scroller.PreviewMouseWheel += (s, e) => { scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta); e.Handled = true; };
        bar.Children.Add(scroller);
        root.Children.Add(bar);

        // 1 = primaria, 2 = secundaria, 3 = faca; setas trocam a arma (Nav da o foco a tela)
        Focusable = true; FocusVisualStyle = null;
        PreviewKeyDown += (s, e) => {
            if (e.Key == Key.D1 || e.Key == Key.NumPad1) SetTab(0);
            else if (e.Key == Key.D2 || e.Key == Key.NumPad2) SetTab(1);
            else if (e.Key == Key.D3 || e.Key == Key.NumPad3) SetTab(2);
            else if (e.Key == Key.Left || e.Key == Key.Right) Step(e.Key == Key.Right ? 1 : -1);
        };

        SetTab(0);
    }

    Weapon[] List() { return tab == 0 ? Primaries : tab == 1 ? Secondaries : Knives; }
    Weapon Current() { return tab == 0 ? primary : tab == 1 ? secondary : knife; }

    void SetTab(int t)
    {
        tab = t;
        StyleTab(tabPrim, "Primária", t == 0);
        StyleTab(tabSec, "Secundária", t == 1);
        StyleTab(tabKnife, "Faca e luvas", t == 2);
        tabSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(t * TabWidth, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        BuildCards(true);
        BuildSkins();
        ShowWeapon(Current());
    }

    // Linha de skins da arma selecionada (so nas abas de arma, se houver skins dela)
    void BuildSkins()
    {
        skinRow.Children.Clear();
        var w = Current();
        if (tab == 2 || !skins.ContainsKey(w.Id)) { skinRow.Visibility = Visibility.Collapsed; return; }
        skinRow.Visibility = Visibility.Visible;
        var label = Ui.Body(Ui.Spaced("SKIN"), 12, new SolidColorBrush(Color.FromRgb(170, 170, 170)));
        label.VerticalAlignment = VerticalAlignment.Center; label.Margin = new Thickness(0, 0, 12, 0);
        skinRow.Children.Add(label);
        string cur; chosenSkin.TryGetValue(w.Id, out cur);
        var opts = new List<Weapon> { new Weapon("", "Padrão", "", "") };
        opts.AddRange(skins[w.Id]);
        foreach (var sk in opts) {
            bool sel = (cur ?? "") == sk.Id;
            var txt = sk.Desc == "" ? sk.Name : sk.Name + "  ·  " + sk.Desc;
            var chip = Ui.Card(Ui.Text(txt, 16, sel ? Brushes.White : new SolidColorBrush(Color.FromRgb(200, 200, 200))), sel);
            chip.Padding = new Thickness(12, 4, 12, 4); chip.Margin = new Thickness(0, 0, 6, 0); chip.CornerRadius = new CornerRadius(14);
            Ui.Hover(chip);
            var pick = sk;
            chip.MouseLeftButtonUp += (s, e) => {
                if (pick.Id == "") chosenSkin.Remove(w.Id); else chosenSkin[w.Id] = pick.Id;
                SaveIni(); BuildSkins(); ShowWeapon(w);
            };
            skinRow.Children.Add(chip);
        }
    }

    static void StyleTab(TextBlock t, string name, bool active)
    {
        t.Text = name;
        t.Foreground = active ? Brushes.White : new SolidColorBrush(Color.FromRgb(150, 150, 150));
    }

    // animate = entrada em cascata (so ao trocar de aba, nao a cada arma escolhida)
    void BuildCards(bool animate)
    {
        cards.Children.Clear();
        var current = Current();
        foreach (var w in List()) {
            bool sel = w == current;
            var panel = new StackPanel();
            panel.Children.Add(Ui.Text(w.Name, 22, sel ? Brushes.White : new SolidColorBrush(Color.FromRgb(210, 210, 210))));
            var d = Ui.Text("\"" + w.Desc + "\"", 13, new SolidColorBrush(Color.FromRgb(150, 150, 150)));
            d.FontFamily = new FontFamily("Segoe UI"); d.FontStyle = FontStyles.Italic; d.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(d);
            var card = Ui.Card(panel, sel);
            card.Width = 215; card.Height = 92; card.Margin = new Thickness(0, 6, 10, 6); card.Padding = new Thickness(14, 9, 12, 8);
            var pick = w;
            card.MouseLeftButtonUp += (s, e) => Select(pick);
            Ui.Hover(card);
            if (animate) Ui.AnimateIn(card, cards.Children.Count);
            cards.Children.Add(card);
        }
    }

    void Step(int dir)
    {
        var list = List();
        int i = Array.IndexOf(list, Current());
        Select(list[(i + dir + list.Length) % list.Length]);
    }

    void Select(Weapon w)
    {
        if (tab == 0) primary = w; else if (tab == 1) secondary = w; else knife = w;
        SaveIni();
        BuildCards(false);
        BuildSkins();
        ShowWeapon(w);
    }

    void ShowWeapon(Weapon w)
    {
        // skin escolhida com foto: mostra a foto (reta), como na faca
        string skinId; Weapon skin = null;
        if (tab < 2 && chosenSkin.TryGetValue(w.Id, out skinId) && skins.ContainsKey(w.Id))
            skin = skins[w.Id].FirstOrDefault(x => x.Id == skinId);
        if (skin != null && File.Exists(skin.Img)) {
            weaponImg.Source = new BitmapImage(new Uri(skin.Img)) { DecodePixelWidth = 820 };
            weaponImg.RenderTransform = new RotateTransform(0);
        } else if (tab == 2) {
            // faca: foto de preview do pack (reta, sem inclinar); faca padrao nao tem imagem
            weaponImg.Source = File.Exists(w.Img) ? new BitmapImage(new Uri(w.Img)) { DecodePixelWidth = 820 } : null;
            weaponImg.RenderTransform = new RotateTransform(0);
        } else {
            weaponImg.Source = Ui.LoadTga(Path.Combine(cstrike, "gfx\\vgui\\" + w.Img + ".tga"));
            weaponImg.RenderTransform = new RotateTransform(-14);
        }
        weaponImg.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        status.Text = "PRIMÁRIA: " + primary.Name.ToUpper() + "  /  SECUNDÁRIA: " + secondary.Name.ToUpper() + "  /  FACA: " + knife.Name.ToUpper();
    }

    // ---- loadout.ini (lido pelo tdm_core a cada respawn) --------------------
    string IniPath { get { return Path.Combine(cstrike, "tdm\\loadout.ini"); } }

    void LoadIni()
    {
        primary = Primaries[0]; secondary = Secondaries[0]; knife = Knives[0];
        if (!File.Exists(IniPath)) return;
        foreach (var line in File.ReadAllLines(IniPath)) {
            var kv = line.Split(new[] { '=' }, 2);
            if (kv.Length != 2) continue;
            string k = kv[0].Trim().ToLower(), v = kv[1].Trim().ToLower();
            if (k == "primary") primary = Primaries.FirstOrDefault(w => w.Id == v) ?? primary;
            else if (k == "secondary") secondary = Secondaries.FirstOrDefault(w => w.Id == v) ?? secondary;
            else if (k == "knife") knife = Knives.FirstOrDefault(w => w.Id == v) ?? knife;
            else if (k.StartsWith("skin_") && v != "") chosenSkin[k.Substring(5)] = v;
        }
    }

    void SaveIni()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(IniPath));
        File.WriteAllText(IniPath, "primary=" + primary.Id + "\r\nsecondary=" + secondary.Id + "\r\nknife=" + knife.Id + "\r\n"
            + string.Concat(chosenSkin.Select(kv => "skin_" + kv.Key + "=" + kv.Value + "\r\n")));
    }

}
