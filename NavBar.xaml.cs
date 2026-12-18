namespace BudgetMeals;

public partial class NavBar : ContentView
{
    public static readonly BindableProperty ActiveProperty = BindableProperty.Create(
        nameof(Active), typeof(string), typeof(NavBar), "",
        propertyChanged: (bindable, oldValue, newValue) => ((NavBar)bindable).Paint());

    public string Active
    {
        get => (string)GetValue(ActiveProperty);
        set => SetValue(ActiveProperty, value);
    }

    public NavBar()
    {
        InitializeComponent();
        Paint();
        AppTheming.Changed += Paint;
    }

    private void Paint()
    {
        var green = AppTheming.Get("TAccent");
        var grey = AppTheming.Get("TInkMuted");
        var labels = new[] { NavLabel1, NavLabel2, NavLabel3, NavLabel4, NavLabel5 };
        var names = new[] { "Home", "Dishes", "Shopping", "Settings", "Profile" };
        for (int i = 0; i < labels.Length; i++)
        {
            bool on = Active == names[i];
            labels[i].TextColor = on ? green : grey;
            labels[i].FontAttributes = on ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    private async void OnHome(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("//Home");
    private async void OnDishes(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("//Dishes");
    private async void OnShopping(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("//Shopping");
    private async void OnSettings(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("//Onboarding");
    private async void OnProfile(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("//Profiles");
}
