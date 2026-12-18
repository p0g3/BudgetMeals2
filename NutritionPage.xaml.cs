namespace BudgetMeals;

public partial class NutritionPage : ContentPage
{
    private readonly List<string> _personSel = new();

    public NutritionPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!AppState.EnsurePlan())
        {
            Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync(AppState.FallbackRoute));
            return;
        }

        var people = AppState.Settings!.People();
        _personSel.Clear();
        _personSel.Add(people[0].Label);
        Chips.Build(PersonFlex, people.Select(p => p.Label), _personSel, true, Recalculate);
        Recalculate();
    }

    protected override bool OnBackButtonPressed()
    {
        Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Home"));
        return true;
    }

    private async void OnBackTapped(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Home");
    }

    private static string Status(decimal share, decimal min, decimal max)
    {
        if (share < min) return $"ниже ориентира ({min}-{max}%)";
        if (share > max) return $"выше ориентира ({min}-{max}%)";
        return $"в пределах ориентира ({min}-{max}%)";
    }

    private void Recalculate()
    {
        var s = AppState.Settings!;
        var plan = AppState.Plan!;
        var people = s.People();
        var person = people.FirstOrDefault(p => p.Label == _personSel.FirstOrDefault()) ?? people[0];
        decimal f = person.Factor;

        // Всего за неделю для выбранного человека
        var week = new Macros();
        foreach (var slot in plan.NutriSlots) week = week + slot.Base.Scale(f);
        var avg = week.Scale(1m / 7m);

        AvgKcalLabel.Text = $"{Fmt.Num(avg.Kcal)} ккал";
        decimal diff = avg.Kcal - person.Kcal;
        NormLabel.Text = $"{person.Label}: норма {Fmt.Num(person.Kcal)} ккал, "
            + (Math.Abs(diff) < 1 ? "в точности по норме" : diff > 0 ? $"в меню на {Fmt.Num(diff)} больше" : $"в меню на {Fmt.Num(-diff)} меньше");

        decimal pk = avg.Protein * 4m, fk = avg.Fat * 9m, ck = avg.Carbs * 4m;
        decimal sum = pk + fk + ck;
        decimal ps = sum > 0 ? pk / sum * 100m : 0;
        decimal fs = sum > 0 ? fk / sum * 100m : 0;
        decimal cs = sum > 0 ? ck / sum * 100m : 0;

        ProteinLabel.Text = $"Белки · {Fmt.Num(avg.Protein)} г";
        FatLabel.Text = $"Жиры · {Fmt.Num(avg.Fat)} г";
        CarbLabel.Text = $"Углеводы · {Fmt.Num(avg.Carbs)} г";
        ProteinShare.Text = $"{Fmt.Num(ps)}%";
        FatShare.Text = $"{Fmt.Num(fs)}%";
        CarbShare.Text = $"{Fmt.Num(cs)}%";
        ProteinBar.Progress = (double)(ps / 100m);
        FatBar.Progress = (double)(fs / 100m);
        CarbBar.Progress = (double)(cs / 100m);
        ProteinStatus.Text = Status(Math.Round(ps), 10, 35);
        FatStatus.Text = Status(Math.Round(fs), 20, 35);
        CarbStatus.Text = Status(Math.Round(cs), 45, 65);

        // По приёмам пищи
        var mealRows = new List<SimpleRow>();
        foreach (var meal in Catalog.MealNames)
        {
            var slots = plan.NutriSlots.Where(x => x.Meal == meal).ToList();
            if (slots.Count == 0) continue;
            var m = new Macros();
            foreach (var sl in slots) m = m + sl.Base.Scale(f);
            m = m.Scale(1m / 7m);
            decimal share = avg.Kcal > 0 ? m.Kcal / avg.Kcal * 100m : 0;
            mealRows.Add(new SimpleRow
            {
                Title = meal,
                Main = $"{Fmt.Num(m.Kcal)} ккал",
                Sub = $"Б {Fmt.Num(m.Protein)} г · Ж {Fmt.Num(m.Fat)} г · У {Fmt.Num(m.Carbs)} г · {Fmt.Num(share)}% от дня"
            });
        }
        BindableLayout.SetItemsSource(MealsLayout, null);
        BindableLayout.SetItemsSource(MealsLayout, mealRows);

        // По дням
        var dayRows = new List<SimpleRow>();
        for (int d = 0; d < 7; d++)
        {
            var m = new Macros();
            foreach (var sl in plan.NutriSlots.Where(x => x.Day == d)) m = m + sl.Base.Scale(f);
            dayRows.Add(new SimpleRow
            {
                Title = Planner.DayNames[d],
                Main = $"{Fmt.Num(m.Kcal)} ккал",
                Sub = $"Б {Fmt.Num(m.Protein)} г · Ж {Fmt.Num(m.Fat)} г · У {Fmt.Num(m.Carbs)} г"
            });
        }
        BindableLayout.SetItemsSource(DaysLayout, null);
        BindableLayout.SetItemsSource(DaysLayout, dayRows);
    }
}
