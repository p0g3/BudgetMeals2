namespace BudgetMeals;

public partial class DishesPage : ContentPage
{
    private const string VegFilter = "🌱 Вегетарианские";

    private readonly List<string> _filter = new() { "Все" };
    private readonly List<string> _daySel = new() { "ПН" };
    private Dish? _picked;

    public DishesPage()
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

        PickPanel.IsVisible = false;
        StatusLabel.IsVisible = false;
        _filter.Clear();
        _filter.Add("Все");

        var filters = new List<string> { "Все" };
        filters.AddRange(Catalog.MealNames);
        filters.Add(VegFilter);
        Chips.Build(FilterFlex, filters, _filter, true, LoadDishes);
        Chips.Build(DayFlex, Planner.DayNames, _daySel, true);
        LoadDishes();
    }

    private void LoadDishes()
    {
        var s = AppState.Settings!;
        string f = _filter.Count > 0 ? _filter[0] : "Все";

        var cards = Planner.AllowedDishes(s)
            .Where(d => f == "Все" || (f == VegFilter ? d.IsVegetarian : d.Meal == f))
            .Select(d => new DishCard
            {
                Dish = d,
                Emoji = d.Emoji,
                Name = d.Name,
                MealText = d.Meal.ToUpper(),
                VegText = d.IsVegetarian ? "🌱 вегетарианское" : "",
                PriceText = Fmt.Money(Planner.PortionPrice(d, s)),
                KcalText = s.CountKcal ? $"{Fmt.Num(Planner.PortionKcal(d, s))} ккал" : "",
                MacroText = s.CountKcal ? MacroShort(Planner.PortionMacros(d, s)) : "",
                IngText = string.Join(", ", d.Ingredients.Select(i => i.Product.ToLower()))
            })
            .ToList();

        CountLabel.Text = $"Подходящих блюд: {cards.Count}  ·  цена и БЖУ порции для тебя";
        BindableLayout.SetItemsSource(DishesLayout, cards);
    }

    private static string MacroShort(Macros m)
    {
        return $"Б {Fmt.Num(m.Protein)} · Ж {Fmt.Num(m.Fat)} · У {Fmt.Num(m.Carbs)} г";
    }

    protected override bool OnBackButtonPressed()
    {
        if (PickPanel.IsVisible)
        {
            PickPanel.IsVisible = false;
            return true;
        }
        Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Home"));
        return true;
    }

    private void OnDishTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is DishCard card)
        {
            _picked = card.Dish;
            PickTitle.Text = $"{card.Emoji}  {card.Name}";
            PickRecipe.Text = card.Dish.Recipe;
            PickHint.Text = $"В какой день поставить на {card.Dish.Meal.ToLower()}?";
            PickPanel.IsVisible = true;
        }
    }

    private async void OnVideoClicked(object sender, EventArgs e)
    {
        if (_picked == null) return;
        try
        {
            var url = "https://rutube.ru/search/?query=" + Uri.EscapeDataString("рецепт " + _picked.Name);
            await Launcher.Default.OpenAsync(url);
        }
        catch
        {
            StatusLabel.Text = "Не удалось открыть браузер";
            StatusLabel.IsVisible = true;
        }
    }

    private void OnCancelPick(object sender, EventArgs e)
    {
        PickPanel.IsVisible = false;
    }

    private void OnConfirmPick(object sender, EventArgs e)
    {
        var s = AppState.Settings;
        if (s == null || _picked == null || _daySel.Count == 0) return;

        if (!s.Meals.Contains(_picked.Meal))
        {
            PickPanel.IsVisible = false;
            StatusLabel.Text = $"В параметрах не выбран приём пищи: {_picked.Meal.ToLower()}";
            StatusLabel.IsVisible = true;
            return;
        }

        int day = Array.IndexOf(Planner.DayNames, _daySel[0]);
        string prefix = $"{day}|{_picked.Meal}|";
        s.Overrides.RemoveAll(o => o.StartsWith(prefix));
        s.Overrides.Add(prefix + _picked.Name);
        SettingsStore.Save(s);

        AppState.RebuildPlan();

        StatusLabel.Text = $"✅ {_picked.Name} теперь в меню: {_daySel[0]}";
        StatusLabel.IsVisible = true;
        PickPanel.IsVisible = false;
    }
}
