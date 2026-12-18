using System.Globalization;

namespace BudgetMeals;

// Простой график веса, рисуется вручную
public class WeightChart : IDrawable
{
    public List<WeightEntry> Entries { get; set; } = new();

    public void Draw(ICanvas canvas, RectF rect)
    {
        var green = AppTheming.Get("TAccent");
        var red = AppTheming.Get("TDanger");
        var grey = AppTheming.Get("TInkMuted");
        var line = AppTheming.Get("TLine");

        if (Entries.Count < 2)
        {
            canvas.FontColor = grey;
            canvas.FontSize = 14;
            canvas.DrawString("Добавь хотя бы две записи, и появится график",
                rect.X, rect.Y, rect.Width, rect.Height, HorizontalAlignment.Center, VerticalAlignment.Center);
            return;
        }

        float left = 44, right = 14, top = 14, bottom = 26;
        float w = rect.Width - left - right;
        float h = rect.Height - top - bottom;

        double min = (double)Entries.Min(e => e.Kg);
        double max = (double)Entries.Max(e => e.Kg);
        if (max - min < 0.5)
        {
            max += 0.5;
            min -= 0.5;
        }
        double pad = (max - min) * 0.15;
        min -= pad;
        max += pad;

        DateTime d0 = Entries.First().Date;
        double span = Math.Max(1, (Entries.Last().Date - d0).TotalDays);

        float X(WeightEntry e) => left + (float)((e.Date - d0).TotalDays / span) * w;
        float Y(WeightEntry e) => top + (float)((max - (double)e.Kg) / (max - min)) * h;

        // сетка и подписи по вертикали
        canvas.StrokeColor = line;
        canvas.StrokeSize = 1;
        canvas.FontColor = grey;
        canvas.FontSize = 11;
        for (int i = 0; i <= 2; i++)
        {
            float y = top + h * i / 2f;
            canvas.DrawLine(left, y, left + w, y);
            double val = max - (max - min) * i / 2.0;
            canvas.DrawString(val.ToString("0.0", CultureInfo.InvariantCulture),
                0, y - 8, left - 6, 16, HorizontalAlignment.Right, VerticalAlignment.Center);
        }

        // подписи дат: первая и последняя
        canvas.DrawString(Entries.First().Date.ToString("dd.MM", CultureInfo.InvariantCulture),
            left - 16, rect.Height - 20, 50, 16, HorizontalAlignment.Left, VerticalAlignment.Center);
        canvas.DrawString(Entries.Last().Date.ToString("dd.MM", CultureInfo.InvariantCulture),
            left + w - 34, rect.Height - 20, 50, 16, HorizontalAlignment.Right, VerticalAlignment.Center);

        // линия графика
        canvas.StrokeColor = green;
        canvas.StrokeSize = 3;
        for (int i = 1; i < Entries.Count; i++)
        {
            canvas.DrawLine(X(Entries[i - 1]), Y(Entries[i - 1]), X(Entries[i]), Y(Entries[i]));
        }

        // точки
        foreach (var e in Entries)
        {
            canvas.FillColor = red;
            canvas.FillCircle(X(e), Y(e), 5);
        }
    }
}

public partial class StatsPage : ContentPage
{
    private readonly WeightChart _chart = new();

    public StatsPage()
    {
        InitializeComponent();
        Chart.Drawable = _chart;
        WeightDate.MaximumDate = DateTime.Today;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (ProfileStore.Active == null)
        {
            Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Profiles"));
            return;
        }
        WeightDate.Date = DateTime.Today;
        InfoLabel.IsVisible = false;
        ErrorLabel.IsVisible = false;

        var a = ProfileStore.Active;
        TargetInput.Text = a.TargetKg > 0 ? a.TargetKg.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') : "";
        Refresh();
    }

    protected override bool OnBackButtonPressed()
    {
        Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Profiles"));
        return true;
    }

    private async void OnBackTapped(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Profiles");
    }

    private static bool TryParseKg(string? text, out decimal kg)
    {
        var t = (text ?? "").Trim().Replace(',', '.');
        return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out kg) && kg >= 20 && kg <= 300;
    }

    // Хорошо ли такое изменение веса с учётом цели из параметров
    private static bool IsGood(decimal net)
    {
        var goal = ProfileStore.Active?.Settings?.Me.Goal ?? "Держать вес";
        return goal switch
        {
            "Похудеть" => net <= 0,
            "Набрать" => net >= 0,
            _ => Math.Abs(net) <= 1m
        };
    }

    private void Refresh()
    {
        var p = ProfileStore.Active!;
        WhoLabel.Text = $"{p.Avatar} {p.Name}";
        var list = p.Weights.OrderBy(w => w.Date).ToList();

        EmptyLabel.IsVisible = list.Count == 0;

        if (list.Count == 0)
        {
            ResultLabel.Text = "Пока нет записей";
            StartLabel.Text = "—";
            NowLabel.Text = "—";
            WeekLabel.Text = "—";
            GrossLabel.Text = "";
        }
        else
        {
            var first = list.First();
            var last = list.Last();
            decimal net = last.Kg - first.Kg;

            StartLabel.Text = Fmt.Kg(first.Kg);
            NowLabel.Text = Fmt.Kg(last.Kg);

            if (list.Count == 1)
            {
                ResultLabel.Text = "Старт записан";
                WeekLabel.Text = "—";
                GrossLabel.Text = "Добавь следующую запись, и мы покажем изменение.";
            }
            else
            {
                string word = net < 0 ? " сброшено" : net > 0 ? " набрано" : "";
                ResultLabel.Text = Fmt.KgSigned(net) + word;

                // изменение за последнюю неделю
                var weekAgo = last.Date.AddDays(-7);
                var refEntry = list.LastOrDefault(w => w.Date <= weekAgo) ?? first;
                WeekLabel.Text = ReferenceEquals(refEntry, last) ? "—" : Fmt.KgSigned(last.Kg - refEntry.Kg);

                decimal lost = 0, gained = 0;
                for (int i = 1; i < list.Count; i++)
                {
                    decimal d = list[i].Kg - list[i - 1].Kg;
                    if (d < 0) lost += -d; else gained += d;
                }
                GrossLabel.Text = $"Всего сброшено: {Fmt.Kg(lost)} · набрано: {Fmt.Kg(gained)}"
                    + (IsGood(net) ? "  ✓ по цели" : "  ✗ против цели");
            }
        }

        // цель
        if (p.TargetKg > 0 && list.Count > 0)
        {
            decimal now = list.Last().Kg;
            decimal start = list.First().Kg;
            bool reached = start >= p.TargetKg ? now <= p.TargetKg : now >= p.TargetKg;
            TargetInfo.Text = reached
                ? $"🎉 Цель {Fmt.Kg(p.TargetKg)} достигнута!"
                : $"До цели {Fmt.Kg(p.TargetKg)} осталось {Fmt.Kg(Math.Abs(now - p.TargetKg))}";
        }
        else
        {
            TargetInfo.Text = p.TargetKg > 0 ? $"Цель: {Fmt.Kg(p.TargetKg)}" : "Цель не задана";
        }

        // график
        _chart.Entries = list;
        Chart.Invalidate();

        // список записей (новые сверху)
        var rows = new List<WeightRow>();
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var e = list[i];
            var row = new WeightRow
            {
                Entry = e,
                KgText = Fmt.Kg(e.Kg),
                DateText = e.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
            };
            if (i > 0)
            {
                decimal d = e.Kg - list[i - 1].Kg;
                row.DeltaText = Fmt.KgSigned(d);
                row.DeltaColor = d == 0 ? Color.FromArgb("#8A9A8D") : (IsGood(d) ? Color.FromArgb("#2E7D32") : Color.FromArgb("#D32F2F"));
            }
            rows.Add(row);
        }
        BindableLayout.SetItemsSource(EntriesLayout, null);
        BindableLayout.SetItemsSource(EntriesLayout, rows);
    }

    private void OnAddWeight(object sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;
        InfoLabel.IsVisible = false;

        if (!TryParseKg(WeightInput.Text, out var kg))
        {
            ErrorLabel.Text = "Введи вес от 20 до 300 кг, например 68,5";
            ErrorLabel.IsVisible = true;
            return;
        }

        ProfileStore.AddWeight(kg, WeightDate.Date ?? DateTime.Today);
        InfoLabel.Text = ProfileStore.Active?.Settings != null
            ? "Записано. Вес в параметрах обновлён, норма калорий пересчитана."
            : "Записано.";
        InfoLabel.IsVisible = true;
        Refresh();
    }

    private void OnSaveTarget(object sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;
        if (string.IsNullOrWhiteSpace(TargetInput.Text))
        {
            ProfileStore.SetTarget(0);
            Refresh();
            return;
        }
        if (!TryParseKg(TargetInput.Text, out var kg))
        {
            ErrorLabel.Text = "Цель должна быть от 20 до 300 кг";
            ErrorLabel.IsVisible = true;
            return;
        }
        ProfileStore.SetTarget(kg);
        Refresh();
    }

    private void OnDeleteWeight(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is WeightRow row)
        {
            ProfileStore.RemoveWeight(row.Entry);
            Refresh();
        }
    }
}
