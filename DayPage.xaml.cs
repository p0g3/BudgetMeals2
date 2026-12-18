namespace BudgetMeals;

public partial class DayPage : ContentPage
{
    private IngredientLine? _editLine;

    public DayPage()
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
        ReplacePanel.IsVisible = false;
        ShowDay();
    }

    private void ShowDay()
    {
        var plan = AppState.Plan!;
        int i = Math.Clamp(AppState.SelectedDay, 0, plan.DayDetails.Count - 1);
        AppState.SelectedDay = i;
        var d = plan.DayDetails[i];

        DayTitle.Text = d.Title;
        DayTotal.Text = d.TotalText;
        DayPeople.Text = d.PeopleText;
        DayKcal.Text = d.KcalText;
        DayNutri.Text = d.NutriText;
        ErrorLabel.IsVisible = false;
        PrevButton.IsEnabled = i > 0;
        NextButton.IsEnabled = i < plan.DayDetails.Count - 1;

        BindableLayout.SetItemsSource(MealsLayout, null);
        BindableLayout.SetItemsSource(MealsLayout, d.Meals);
    }

    protected override bool OnBackButtonPressed()
    {
        if (ReplacePanel.IsVisible)
        {
            ReplacePanel.IsVisible = false;
            return true;
        }
        Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Home"));
        return true;
    }

    private async void OnBackTapped(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Home");
    }

    private void OnPrevDay(object sender, EventArgs e)
    {
        AppState.SelectedDay--;
        ReplacePanel.IsVisible = false;
        ShowDay();
    }

    private void OnNextDay(object sender, EventArgs e)
    {
        AppState.SelectedDay++;
        ReplacePanel.IsVisible = false;
        ShowDay();
    }

    private async void OnVideoClicked(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is MealDetail meal)
        {
            try
            {
                await Launcher.Default.OpenAsync(meal.VideoUrl);
            }
            catch
            {
                ErrorLabel.Text = "Не удалось открыть браузер";
                ErrorLabel.IsVisible = true;
            }
        }
    }

    // ---------- Замена и удаление продуктов ----------

    private void ApplyAndRefresh()
    {
        if (AppState.Settings == null) return;
        SettingsStore.Save(AppState.Settings);
        AppState.RebuildPlan();
        ReplacePanel.IsVisible = false;
        ShowDay();
    }

    private void OnRemoveIngredient(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is IngredientLine line && AppState.Settings != null)
        {
            Planner.SetEdit(AppState.Settings, line.Day, line.Meal, line.Orig, null);
            ApplyAndRefresh();
        }
    }

    private void OnRestoreIngredient(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is IngredientLine line && AppState.Settings != null)
        {
            Planner.ClearEdit(AppState.Settings, line.Day, line.Meal, line.Orig);
            ApplyAndRefresh();
        }
    }

    private void OnReplaceIngredient(object sender, EventArgs e)
    {
        if (sender is not BindableObject b || b.BindingContext is not IngredientLine line || AppState.Settings == null) return;
        var s = AppState.Settings;
        _editLine = line;

        var plan = AppState.Plan!;
        var meal = plan.DayDetails[line.Day].Meals.FirstOrDefault(m => m.Ingredients.Contains(line));
        var inDish = meal?.Ingredients.Select(i => i.Orig) ?? new[] { line.Orig };

        var options = Planner.ReplacementOptions(s, line.Orig, inDish);
        var views = new List<View>();
        foreach (var p in options)
        {
            var prod = p;
            views.Add(Chips.MakeChip($"{prod.Emoji} {prod.Name}", false, 12, () =>
            {
                if (_editLine == null || AppState.Settings == null) return;
                Planner.SetEdit(AppState.Settings, _editLine.Day, _editLine.Meal, _editLine.Orig, prod.Name);
                ApplyAndRefresh();
            }));
        }
        Chips.FillGrid(CandidatesGrid, views, 2);

        ReplaceTitle.Text = $"Чем заменить: {line.Name.ToLower()}?";
        ReplacePanel.IsVisible = true;
    }

    private void OnCancelReplace(object sender, EventArgs e)
    {
        ReplacePanel.IsVisible = false;
    }
}
