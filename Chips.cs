using Microsoft.Maui.Controls.Shapes;

namespace BudgetMeals;

// Кнопки-чипсы, которые можно выбирать нажатием
public static class Chips
{
    public static void Build(FlexLayout flex, IEnumerable<string> items, List<string> selected, bool single,
        Action? changed = null, bool big = false)
    {
        flex.Children.Clear();
        foreach (var item in items)
        {
            var name = item;
            var chip = new Border
            {
                Padding = big ? new Thickness(30, 20) : new Thickness(16, 11),
                Margin = big ? new Thickness(6) : new Thickness(0, 0, 8, 8),
                StrokeThickness = 1.5,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(big ? 20 : 14) },
                Content = new Label
                {
                    Text = name,
                    FontSize = big ? 20 : 15,
                    TextColor = AppTheming.Get("TInk"),
                    HorizontalTextAlignment = TextAlignment.Center
                }
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (sender, e) =>
            {
                if (single)
                {
                    selected.Clear();
                    selected.Add(name);
                }
                else if (!selected.Remove(name))
                {
                    selected.Add(name);
                }
                Restyle(flex, selected);
                changed?.Invoke();
            };
            chip.GestureRecognizers.Add(tap);
            flex.Children.Add(chip);
        }
        Restyle(flex, selected);
    }

    public static void Restyle(FlexLayout flex, List<string> selected)
    {
        foreach (var child in flex.Children)
        {
            if (child is Border b && b.Content is Label l)
            {
                bool sel = selected.Contains(l.Text);
                b.BackgroundColor = sel ? AppTheming.Get("TChip") : AppTheming.Get("TCard");
                b.Stroke = new SolidColorBrush(sel ? AppTheming.Get("TAccent") : AppTheming.Get("TLine"));
                l.TextColor = AppTheming.Get("TInk");
            }
        }
    }

    // Одиночный чип с действием по нажатию (для сетки)
    public static Border MakeChip(string text, bool selected, double fontSize, Action onTap)
    {
        var chip = new Border
        {
            Padding = new Thickness(8, 10),
            StrokeThickness = 1.5,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
            BackgroundColor = selected ? AppTheming.Get("TChip") : AppTheming.Get("TCard"),
            Stroke = new SolidColorBrush(selected ? AppTheming.Get("TAccent") : AppTheming.Get("TLine")),
            Content = new Label
            {
                Text = text,
                FontSize = fontSize,
                TextColor = AppTheming.Get("TInk"),
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (sender, e) => onTap();
        chip.GestureRecognizers.Add(tap);
        return chip;
    }

    // Карточка продукта: эмодзи и название
    public static Border MakeProductCard(string emoji, string name, bool selected, Action onTap)
    {
        var stack = new VerticalStackLayout { Spacing = 2, HorizontalOptions = LayoutOptions.Center };
        stack.Children.Add(new Label { Text = emoji, FontSize = 26, HorizontalTextAlignment = TextAlignment.Center });
        stack.Children.Add(new Label
        {
            Text = name,
            FontSize = 11,
            TextColor = AppTheming.Get("TInk"),
            HorizontalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        });
        var card = new Border
        {
            Padding = new Thickness(4, 10),
            StrokeThickness = 1.5,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
            BackgroundColor = selected ? AppTheming.Get("TChip") : AppTheming.Get("TCard"),
            Stroke = new SolidColorBrush(selected ? AppTheming.Get("TAccent") : AppTheming.Get("TLine")),
            Content = stack
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (sender, e) => onTap();
        card.GestureRecognizers.Add(tap);
        return card;
    }

    // Раскладываем элементы по сетке с заданным числом колонок
    public static void FillGrid(Grid grid, IList<View> views, int columns)
    {
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        for (int c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }
        int rows = (views.Count + columns - 1) / columns;
        for (int r = 0; r < rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }
        for (int i = 0; i < views.Count; i++)
        {
            grid.Add(views[i], i % columns, i / columns);
        }
    }
}
