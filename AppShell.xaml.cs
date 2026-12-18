namespace BudgetMeals;

public partial class AppShell : Shell
{
    public AppShell()
    {
        AppTheming.Apply(ProfileStore.Active?.DarkTheme ?? false);

        InitializeComponent();

        // Порядок страниц: 0 Профили, 1 Настройка, 2 Меню, 3 Блюда, 4 Корзина
        if (ProfileStore.Active != null)
        {
            try { CurrentItem = Items[SettingsStore.HasSaved ? 2 : 1]; }
            catch { }
        }
    }
}
