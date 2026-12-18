// KONTRA 1.6 - Partida Rapida: escolhe meu time, adversario e mapa, joga e mostra o resultado.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class QuickMatchPage : Grid
{
    // ficam guardados entre visitas a tela e no "Jogar de novo"
    static Team mine, enemy;
    static MapInfo map;

    readonly TextBlock warn = Ui.Text("", 20, new SolidColorBrush(Color.FromRgb(255, 170, 120)));

    public QuickMatchPage()
    {
        if (mine == null || !Data.Teams.Contains(mine)) mine = Data.Teams.FirstOrDefault();
        if (enemy == null || !Data.Teams.Contains(enemy)) enemy = Data.Teams.FirstOrDefault(t => t != mine);
        if (map == null || !Data.Maps.Contains(map)) map = Data.Maps.FirstOrDefault();
        ShowPicker();
    }

    void ShowPicker()
    {
        Children.Clear();
        Ui.Decorate(this, "PARTIDA RÁPIDA", "AMISTOSO 5 CONTRA 5  /  VOCÊ JOGA DE TERRORISTA");

        var hMine = Ui.Text("", 24, Brushes.White);
        var hEnemy = Ui.Text("", 24, Brushes.White);
        Children.Add(Column(40, 450, 0, hMine, TeamGrid("MEU TIME", hMine, () => mine, t => mine = t)));
        Children.Add(Column(506, 450, 1, hEnemy, TeamGrid("ADVERSÁRIO", hEnemy, () => enemy, t => enemy = t)));
        Children.Add(Column(972, 268, 2, Ui.Text("MAPA", 24, Brushes.White), MapList()));

        warn.HorizontalAlignment = HorizontalAlignment.Left; warn.VerticalAlignment = VerticalAlignment.Bottom;
        warn.Margin = new Thickness(44, 0, 0, 36);
        if (Data.Teams.Count < 2) warn.Text = "Preciso de pelo menos 2 times. Veja a tela Times.";
        else if (Data.Maps.Count == 0) warn.Text = "Nenhum mapa com navegação de bots (addons\\yapb\\data\\graph).";
        Children.Add(warn);

        var play = Ui.Button("JOGAR", 36, Play);
        play.Width = 268; play.Padding = new Thickness(20, 6, 20, 6);
        play.HorizontalAlignment = HorizontalAlignment.Right; play.VerticalAlignment = VerticalAlignment.Bottom;
        play.Margin = new Thickness(0, 0, 40, 26);
        Children.Add(play);
    }

    // Painel de vidro com cabecalho e lista rolavel
    static FrameworkElement Column(double x, double width, int index, TextBlock h, UIElement body)
    {
        var p = new DockPanel();
        h.Margin = new Thickness(2, 0, 0, 10);
        DockPanel.SetDock(h, Dock.Top);
        p.Children.Add(h);
        p.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        var glass = Ui.Glass(p);
        glass.Width = width; glass.Height = 440; glass.Margin = new Thickness(x, 156, 0, 0);
        glass.HorizontalAlignment = HorizontalAlignment.Left; glass.VerticalAlignment = VerticalAlignment.Top;
        Ui.AnimateIn(glass, index + 1);
        return glass;
    }

    // Grade de logos; o selecionado fica claro com borda branca grossa e o nome vai no cabecalho
    static UIElement TeamGrid(string label, TextBlock header, Func<Team> get, Action<Team> set)
    {
        header.Text = label + (get() == null ? "" : ": " + get().Name.ToUpper());
        var wrap = new WrapPanel();
        var tiles = new List<KeyValuePair<Border, Team>>();
        foreach (var t in Data.Teams) {
            var tile = Ui.Card(Ui.TeamLogo(t, 58), t == get());
            tile.Width = 92; tile.Height = 76; tile.Margin = new Thickness(0, 3, 8, 5); tile.Padding = new Thickness(16, 8, 16, 8);
            tile.ToolTip = t.Name + "  (rating " + t.Rating + ")";
            Ui.Hover(tile);
            Ui.AnimateIn(tile, tiles.Count);
            var team = t;
            tile.MouseLeftButtonUp += (s, e) => {
                set(team);
                header.Text = label + ": " + team.Name.ToUpper();
                foreach (var kv in tiles) Ui.StyleCard(kv.Key, kv.Value == team);
            };
            tiles.Add(new KeyValuePair<Border, Team>(tile, t));
            wrap.Children.Add(tile);
        }
        return wrap;
    }

    static UIElement MapList()
    {
        var list = new StackPanel();
        var cards = new List<KeyValuePair<Border, MapInfo>>();
        foreach (var m in Data.Maps) {
            var c = Ui.Card(Ui.Text(m.Name, 22, Brushes.White), m == map);
            c.Margin = new Thickness(0, 2, 6, 4); c.Padding = new Thickness(14, 6, 10, 6);
            Ui.Hover(c);
            Ui.AnimateIn(c, cards.Count);
            c.ToolTip = m.File;
            var pick = m;
            c.MouseLeftButtonUp += (s, e) => {
                map = pick;
                foreach (var kv in cards) Ui.StyleCard(kv.Key, kv.Value == pick);
            };
            cards.Add(new KeyValuePair<Border, MapInfo>(c, m));
            list.Children.Add(c);
        }
        return list;
    }

    void Play()
    {
        if (mine == null || enemy == null || map == null) return;
        if (mine == enemy) { warn.Text = "Escolha um adversário diferente do seu time."; return; }
        warn.Text = "";
        MatchRunner.Play(mine, enemy, map.File, ShowResult);
    }

    void ShowResult(MatchResult r)
    {
        Children.Clear();
        Ui.Decorate(this, "RESULTADO", map.Name.ToUpper() + "  /  " + mine.Name.ToUpper() + " CONTRA " + enemy.Name.ToUpper());

        var center = new StackPanel();
        if (r.Aborted) {
            center.Children.Add(Centered(Ui.Text("PARTIDA CANCELADA", 72, Brushes.White)));
            center.Children.Add(Centered(Ui.Text("O jogo foi fechado antes do fim da partida.", 24, Ui.Gray(170))));
        } else {
            var score = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            score.Children.Add(Side(mine));
            var s = Ui.Text(r.ScoreT + " : " + r.ScoreCT, 120, Brushes.White);
            s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(50, 0, 50, 0);
            score.Children.Add(s);
            score.Children.Add(Side(enemy));
            center.Children.Add(score);

            bool won = r.Winner == "T";
            string line = (won ? "VITÓRIA DA " : "DERROTA PARA A ") + (won ? mine : enemy).Name.ToUpper() + (r.Overtime ? "  (PRORROGAÇÃO)" : "");
            var w = Centered(Ui.Text(line, 44, won ? new SolidColorBrush(Color.FromRgb(140, 230, 140)) : new SolidColorBrush(Color.FromRgb(255, 130, 110))));
            w.Margin = new Thickness(0, 24, 0, 0);
            center.Children.Add(w);
            if (!string.IsNullOrEmpty(r.MvpName)) {
                var mvp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                var cup = Ui.Trophy(26, 1); cup.Margin = new Thickness(0, 0, 8, 0);
                mvp.Children.Add(cup);
                mvp.Children.Add(Ui.Text("MVP: " + r.MvpName + "  /  " + r.MvpKills + " abates", 26, Ui.Gray(210)));
                center.Children.Add(Centered(mvp));
            }
        }
        var panel = Ui.Glass(center);
        panel.Padding = new Thickness(56, 30, 56, 34); panel.Margin = new Thickness(0, 70, 0, 0);
        panel.HorizontalAlignment = HorizontalAlignment.Center; panel.VerticalAlignment = VerticalAlignment.Center;
        Ui.AnimateIn(panel, 1);
        Children.Add(panel);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 40, 26) };
        Ui.AnimateIn(buttons, 3);
        var again = Ui.Button("JOGAR DE NOVO", 32, Play);
        again.Width = 260; again.Margin = new Thickness(0, 0, 12, 0);
        buttons.Children.Add(again);
        var menu = Ui.Button("MENU", 32, Nav.Home);
        menu.Width = 160;
        buttons.Children.Add(menu);
        Children.Add(buttons);
    }

    static FrameworkElement Side(Team t)
    {
        var p = new StackPanel { Width = 220 };
        p.Children.Add(Centered(Ui.TeamLogo(t, 170)));
        p.Children.Add(Centered(Ui.Text(t.Name.ToUpper(), 30, Brushes.White)));
        return p;
    }

    static FrameworkElement Centered(FrameworkElement e)
    {
        e.HorizontalAlignment = HorizontalAlignment.Center;
        return e;
    }
}
