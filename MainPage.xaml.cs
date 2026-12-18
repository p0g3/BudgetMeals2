namespace BudgetMeals;

public partial class MainPage : ContentPage
{
    public MainPage()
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
        Refresh();
    }

    private void Refresh()
    {
        var p = AppState.Plan!;
        var st = AppState.Settings!;

        var prof = ProfileStore.Active;
        AvatarLabel.Text = prof?.Avatar ?? "🙂";
        GreetLabel.Text = $"Привет, {prof?.Name}!";
        bool hasPhoto = !string.IsNullOrEmpty(prof?.PhotoPath) && File.Exists(prof!.PhotoPath);
        if (hasPhoto)
        {
            AvatarImage.Source = ImageSource.FromFile(prof!.PhotoPath);
        }
        AvatarImage.IsVisible = hasPhoto;
        AvatarLabel.IsVisible = !hasPhoto;

        SubLabel.Text = $"Твоя неделя · {p.Store} · {st.Region}";
        PositionsLabel.Text = Fmt.Positions(p.Positions);
        CostLabel.Text = Fmt.Money(p.Total);
        DetailLabel.Text = $"7 дней на {Fmt.People(st.PeopleCount)}" + (st.Diet != "Без ограничений" ? $" · {st.Diet.ToLower()}" : "");
        BudgetBar.Progress = p.Progress;
        BudgetLine.Text = p.Total <= p.Budget
            ? $"✅ В бюджете: {Fmt.Money(p.Budget)}"
            : $"⚠️ Бюджет: {Fmt.Money(p.Budget)}";
        KcalLine.IsVisible = st.CountKcal;
        NutritionCard.IsVisible = st.CountKcal;
        KcalLine.Text = $"🔥 Твоя норма {Fmt.Num(p.NormKcal)} ккал в день, в меню в среднем {Fmt.Num(p.AvgKcal)}";
        WarningLabel.Text = p.Warning;
        WarningLabel.IsVisible = p.HasWarning;

        bool hasOverrides = st.Overrides.Count > 0;
        ResetButton.IsVisible = hasOverrides;
        HintLabel.IsVisible = hasOverrides;

        BindableLayout.SetItemsSource(DaysLayout, p.Days);
    }

    private DateTime _lastBack = DateTime.MinValue;

    // Кнопка «назад» на главном экране: выходим только после второго нажатия
    protected override bool OnBackButtonPressed()
    {
        if ((DateTime.Now - _lastBack).TotalSeconds < 2)
        {
            return false;
        }
        _lastBack = DateTime.Now;
        BackHint.IsVisible = true;
        Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(2), () => BackHint.IsVisible = false);
        return true;
    }

    private async void OnOpenNutrition(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Nutrition");
    }

    private async void OnSwitchProfile(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Profiles");
    }

    private async void OnOpenShopping(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Shopping");
    }

    private async void OnOpenDishes(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Dishes");
    }

    private async void OnDayTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is DayCard card)
        {
            AppState.SelectedDay = card.Index;
            await Shell.Current.GoToAsync("//Day");
        }
    }

    private void Rebuild()
    {
        if (AppState.Settings == null) return;
        var p = Planner.Build(AppState.Settings, AppState.Variant);
        if (p.Days.Count > 0)
        {
            AppState.Plan = p;
            Refresh();
        }
    }

    private void OnAnotherClicked(object sender, EventArgs e)
    {
        AppState.Variant++;
        Rebuild();
    }

    private void OnResetOverrides(object sender, EventArgs e)
    {
        if (AppState.Settings == null) return;
        AppState.Settings.Overrides.Clear();
        SettingsStore.Save(AppState.Settings);
        Rebuild();
    }
}
