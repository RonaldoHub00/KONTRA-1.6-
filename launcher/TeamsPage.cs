// KONTRA 1.6 - Times: ranking de todos os times por rating (estilo leaderboard); clique abre o perfil.
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class TeamsPage : Grid
{
    // Nº | logo | time | pais | rating (barra + numero)
    static readonly double[] Cols = { 76, 58, -1, 120, 300 };

    public TeamsPage()
    {
        Ui.Decorate(this, "TIMES", Data.Teams.Count + " times  /  ordenados por rating  /  clique para ver o perfil");

        var table = new DockPanel();
        var header = Ui.GlassHeader("Ranking de times");
        header.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(header, Dock.Top);
        table.Children.Add(header);
        var heads = Row(Head("Nº"), null, Head("TIME"), Head("PAÍS"), Head("RATING"));
        heads.Margin = new Thickness(0, 0, 0, 4);
        DockPanel.SetDock(heads, Dock.Top);
        table.Children.Add(heads);

        var rows = new StackPanel();
        int i = 0;
        foreach (var t in Data.Teams.OrderByDescending(t => t.Rating).ThenBy(t => t.Name))
            rows.Children.Add(TeamRow(t, i++));
        table.Children.Add(new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

        var glass = Ui.Glass(table);
        glass.Margin = new Thickness(40, 150, 40, 70);
        Ui.AnimateIn(glass, 1);
        Children.Add(glass);

        var foot = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(44, 0, 40, 14) };
        if (!Data.LogosFound) {
            var miss = Ui.Body("Pasta de logos não encontrada: " + Data.LogosPath + "  (ajuste \"logos_path\" em kontra\\settings.json)", 13, new SolidColorBrush(Color.FromRgb(255, 170, 120)));
            miss.TextWrapping = TextWrapping.Wrap;
            foot.Children.Add(miss);
        }
        var note = Ui.Body("Os ratings são editados em " + Path.Combine(Data.KontraDir, "teams.json") +
            ".  Os logos vêm da pasta definida em kontra\\settings.json: " + Data.LogosPath, 12, Ui.Gray(120));
        note.TextWrapping = TextWrapping.Wrap;
        foot.Children.Add(note);
        Children.Add(foot);
    }

    static TextBlock Head(string s) { return Ui.Body(Ui.Spaced(s), 11, Ui.Gray(130)); }

    static Grid Row(params FrameworkElement[] cells)
    {
        var g = new Grid();
        for (int c = 0; c < Cols.Length; c++) {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = Cols[c] < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(Cols[c]) });
            if (cells[c] == null) continue;
            cells[c].VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(cells[c], c);
            g.Children.Add(cells[c]);
        }
        return g;
    }

    static FrameworkElement TeamRow(Team t, int i)
    {
        var rank = new StackPanel { Orientation = Orientation.Horizontal };
        var num = Ui.Text((i + 1).ToString(), 22, i < 3 ? Brushes.White : Ui.Gray(170));
        num.Width = 34; num.Margin = new Thickness(8, 0, 0, 0);
        rank.Children.Add(num);
        if (i < 3) { var cup = Ui.Trophy(20, i + 1); cup.VerticalAlignment = VerticalAlignment.Center; rank.Children.Add(cup); }

        var logo = Ui.TeamLogo(t, 36);
        logo.HorizontalAlignment = HorizontalAlignment.Left;

        FrameworkElement country = Ui.Body("—", 13, Ui.Gray(110));
        if (!string.IsNullOrEmpty(t.Country))
            country = new Border {
                Child = Ui.Body(t.Country.ToUpper(), 12, Ui.Gray(220)), Padding = new Thickness(8, 1, 8, 2), CornerRadius = new CornerRadius(9),
                HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), BorderThickness = new Thickness(1)
            };

        // barra de rating: trilho fino + preenchimento proporcional (1..100), ouro para o top 3
        var rating = new StackPanel { Orientation = Orientation.Horizontal };
        var track = new Grid { Width = 220, Height = 4, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        track.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)) });
        track.Children.Add(new Border {
            CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 220 * System.Math.Max(0, System.Math.Min(100, t.Rating)) / 100.0,
            Background = i < 3 ? Ui.Gold : new SolidColorBrush(Color.FromArgb(200, 235, 235, 240))
        });
        rating.Children.Add(track);
        rating.Children.Add(Ui.Text(t.Rating.ToString(), 22, Brushes.White));

        var g = Row(rank, logo, Ui.Text(t.Name, 22, Brushes.White), country, rating);
        var normal = new SolidColorBrush(i % 2 == 0 ? Color.FromArgb(10, 255, 255, 255) : Colors.Transparent);
        var row = new Border {
            Child = g, Height = 50, Background = normal, CornerRadius = new CornerRadius(8),
            BorderBrush = new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)), BorderThickness = new Thickness(0, 0, 0, 1),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        var lit = new SolidColorBrush(Color.FromArgb(34, 255, 255, 255));
        row.MouseEnter += (s, e) => row.Background = lit;
        row.MouseLeave += (s, e) => row.Background = normal;
        var id = t.Id;
        row.MouseLeftButtonUp += (s, e) => Nav.Go(new TeamProfilePage(id, null));
        Ui.AnimateIn(row, i);
        return row;
    }
}
