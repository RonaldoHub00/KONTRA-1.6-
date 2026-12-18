// KONTRA 1.6 - Times: todos os times com logo, nome e rating (somente leitura).
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class TeamsPage : Grid
{
    public TeamsPage()
    {
        Ui.Decorate(this, "TIMES", Data.Teams.Count + " TIMES  /  ORDENADOS POR RATING");

        var wrap = new WrapPanel();
        foreach (var t in Data.Teams.OrderByDescending(t => t.Rating).ThenBy(t => t.Name)) {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var logo = Ui.TeamLogo(t, 56);
            logo.Margin = new Thickness(0, 0, 12, 0);
            row.Children.Add(logo);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(Ui.Text(t.Name, 24, Brushes.White));
            info.Children.Add(Ui.Text("RATING " + t.Rating, 18, Ui.Gray(170)));
            row.Children.Add(info);
            var card = Ui.Card(row, false);
            card.Width = 288; card.Height = 76; card.Margin = new Thickness(0, 0, 10, 10);
            wrap.Children.Add(card);
        }
        Children.Add(new ScrollViewer {
            Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false,
            Margin = new Thickness(40, 160, 22, 80)
        });

        var foot = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(44, 0, 40, 18) };
        if (!Data.LogosFound) {
            var miss = Ui.Text("Pasta de logos não encontrada: " + Data.LogosPath + "  (ajuste \"logos_path\" em kontra\\settings.json)", 20, new SolidColorBrush(Color.FromRgb(255, 170, 120)));
            miss.TextWrapping = TextWrapping.Wrap;
            foot.Children.Add(miss);
        }
        var note = Ui.Text("Os ratings são editados em " + Path.Combine(Data.KontraDir, "teams.json") +
            ".  Os logos vêm da pasta definida em kontra\\settings.json: " + Data.LogosPath, 15, Ui.Gray(140));
        note.TextWrapping = TextWrapping.Wrap;
        foot.Children.Add(note);
        Children.Add(foot);
    }
}
