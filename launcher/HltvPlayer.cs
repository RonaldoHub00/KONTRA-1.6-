// KONTRA 1.6 - perfil do jogador estilo HLTV (abre ao clicar num cartao ou linha de jogador).
// C# 5 (csc do .NET Framework 4). Arquivo em UTF-8 com BOM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

public class HltvPlayerPage : Grid
{
    public HltvPlayerPage(string nick, CareerState c)
    {
        var prev = Nav.Current;
        Ui.Decorate(this, null, null);
        var body = Body(nick, c);
        body.Margin = new Thickness(30, 76, 30, 18);
        Children.Add(body);
        var back = Ui.Button("Voltar", 20, () => { if (prev != null) Nav.Go(prev); else Nav.Home(); });
        back.MinWidth = 120;
        var top = CareerKit.HRow(back, CareerKit.M(CareerKit.T("PERFIL DO JOGADOR", 30, Brushes.White), 18, 0, 0, 0));
        top.Margin = new Thickness(30, 18, 0, 0); top.HorizontalAlignment = HorizontalAlignment.Left; top.VerticalAlignment = VerticalAlignment.Top;
        Children.Add(top);
    }

    static FrameworkElement Body(string nick, CareerState c)
    {
        var pc = CareerEngine.PlayerProfile(c, nick) ?? new PlayerCareer { Nick = nick };
        var pl = CareerKit.FindPlayer(nick, pc.TeamId);
        string name = pc.Name ?? (pl == null ? "" : pl.Name);
        string country = pc.Country ?? (pl == null ? null : pl.Country);
        bool human = CareerKit.IsHuman(nick);
        bool awp = string.Equals(pc.Role ?? (pl == null ? null : pl.Role), "AWP", StringComparison.OrdinalIgnoreCase);

        // cabecalho: foto, nick, nome, pais, time e funcao | numeros principais
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(22, 0, 0, 0) };
        info.Children.Add(CareerKit.T(pc.Nick ?? nick, 54, human ? CareerKit.Gold : Brushes.White));
        info.Children.Add(CareerKit.T(human ? "Você" : name, 20, CareerKit.Gray(180)));
        var meta = CareerKit.HRow(CareerKit.Flag(country, 22), CareerKit.M(CareerKit.T(CareerKit.CountryName(country), 18, CareerKit.Gray(200)), 8, 0, 18, 0));
        if (pc.TeamId != null) {
            string tid = pc.TeamId;
            var team = CareerKit.HRow(CareerKit.Logo(tid, 26), CareerKit.M(CareerKit.T(CareerKit.Name(tid), 19, Brushes.White), 7, 0, 0, 0));
            team.Background = Brushes.Transparent;
            meta.Children.Add(CareerKit.Click(team, () => Nav.Go(new TeamProfilePage(tid, c))));
        }
        meta.Children.Add(CareerKit.M(awp ? CareerKit.AwpBadge(20) : CareerKit.T("RIFLER", 15, CareerKit.Gray(160)), 18, 0, 0, 0));
        info.Children.Add(CareerKit.M(meta, 0, 8, 0, 0));

        var tiles = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        bool has = pc.Maps > 0;
        double kd = pc.Deaths > 0 ? (double)pc.Kills / pc.Deaths : pc.Kills;
        tiles.Children.Add(Tile("Rating", has ? pc.Rating.ToString("0.00") : "—", has ? CareerKit.RatingBrush(pc.Rating) : Brushes.White));
        tiles.Children.Add(Tile("K/D", has ? kd.ToString("0.00") : "—", has ? (kd >= 1 ? CareerKit.Win : CareerKit.Lose) : Brushes.White));
        tiles.Children.Add(Tile("Mapas", pc.Maps.ToString(), Brushes.White));
        tiles.Children.Add(Tile("Kills", pc.Kills.ToString(), Brushes.White));
        var header = Ui.Glass(CareerKit.Cols(new double[] { 0, -1, 0 }, CareerKit.Avatar(nick, 150, pc.TeamId), info, tiles));
        header.Padding = new Thickness(22, 18, 22, 18);

        // premios: titulos, MVPs, EVPs e posicao no ranking de jogadores
        var prizes = new StackPanel();
        prizes.Children.Add(CareerKit.Section("Prêmios"));
        var ug = new UniformGrid { Columns = 3 };
        ug.Children.Add(Prize(CareerKit.Trophy(34, 1), "Títulos", pc.Titles.ToString()));
        ug.Children.Add(Prize(CareerKit.Trophy(34, 2), "MVPs", pc.Mvps.ToString()));
        ug.Children.Add(Prize(CareerKit.Trophy(34, 3), "EVPs", pc.Evps.ToString()));
        prizes.Children.Add(ug);
        var rank = CareerKit.T("Ranking de jogadores: " + (pc.RankPosition > 0 ? "#" + pc.RankPosition : "sem posição"), 26, pc.RankPosition > 0 && pc.RankPosition <= 20 ? CareerKit.Gold : Brushes.White);
        prizes.Children.Add(CareerKit.M(rank, 4, 14, 0, 0));

        // conquistas (texto do motor)
        var ach = new DockPanel();
        var at = CareerKit.Section("Conquistas");
        DockPanel.SetDock(at, Dock.Top);
        ach.Children.Add(at);
        var list = new StackPanel();
        var items = pc.Achievements ?? new List<string>();
        for (int i = 0; i < items.Count; i++) {
            var row = CareerKit.HRow(CareerKit.Trophy(18, items[i].IndexOf("MVP", StringComparison.OrdinalIgnoreCase) >= 0 || items[i].StartsWith("Campe") ? 1 : 0), CareerKit.M(CareerKit.T(items[i], 17, Brushes.White), 8, 0, 0, 0));
            var b = new Border { Height = 30, Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(8, 0, 8, 0), Background = i % 2 == 0 ? CareerKit.Row : CareerKit.RowAlt, Child = row, ToolTip = items[i] };
            list.Children.Add(b);
            Ui.AnimateIn(b, i);
        }
        if (items.Count == 0) list.Children.Add(CareerKit.T("Nenhuma conquista ainda.", 17, CareerKit.Gray(160)));
        ach.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

        var pp = Ui.Glass(prizes); pp.VerticalAlignment = VerticalAlignment.Top;
        var bottom = CareerKit.Cols(new double[] { -1, 14, -1.3 }, pp, null, Ui.Glass(ach));
        bottom.Margin = new Thickness(0, 12, 0, 0);
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header); root.Children.Add(bottom);
        Ui.AnimateIn(header, 0); Ui.AnimateIn(bottom, 2);
        return root;
    }

    static FrameworkElement Tile(string label, string value, Brush color)
    {
        var sp = new StackPanel { Margin = new Thickness(26, 0, 6, 0), MinWidth = 96 };
        sp.Children.Add(CareerKit.Center(CareerKit.T(label.ToUpper(), 14, CareerKit.Gray(150))));
        sp.Children.Add(CareerKit.Center(CareerKit.T(value, 44, color)));
        return sp;
    }

    static FrameworkElement Prize(FrameworkElement icon, string label, string value)
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        sp.Children.Add(CareerKit.T(value, 34, Brushes.White));
        sp.Children.Add(CareerKit.T(label.ToUpper(), 13, CareerKit.Gray(150)));
        return new Border {
            Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(8), Background = CareerKit.Row,
            BorderBrush = CareerKit.Argb(60, 255, 255, 255), BorderThickness = new Thickness(1), Child = CareerKit.HRow(icon, sp)
        };
    }
}
