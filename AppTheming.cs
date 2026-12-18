namespace BudgetMeals;

// Светлая и тёмная тема. Цвета лежат в ресурсах приложения и подхватываются через DynamicResource.
public static class AppTheming
{
    private static readonly Dictionary<string, (string Light, string Dark)> Palette = new()
    {
        { "TBg",       ("#EEF6EF", "#0F1712") },
        { "TCard",     ("#FFFFFF", "#1A241D") },
        { "TInk",      ("#1B2A1F", "#EAF2EB") },
        { "TInkSoft",  ("#5B6F5F", "#B5C4B8") },
        { "TInkMuted", ("#8A9A8D", "#8FA093") },
        { "TAccent",   ("#2E7D32", "#66BB6A") },
        { "TDanger",   ("#D32F2F", "#EF5350") },
        { "TBadge",    ("#E3F1E4", "#243B2A") },
        { "TChip",     ("#C8E6C9", "#2E5233") },
        { "TLine",     ("#D5E6D7", "#2C3B30") },
    };

    public static bool IsDark { get; private set; }

    public static event Action? Changed;

    public static void Apply(bool dark)
    {
        IsDark = dark;
        var app = Application.Current;
        if (app == null) return;

        foreach (var kv in Palette)
        {
            app.Resources[kv.Key] = Color.FromArgb(dark ? kv.Value.Dark : kv.Value.Light);
        }
        app.Resources["TLineBrush"] = new SolidColorBrush(Get("TLine"));
        app.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;
        Changed?.Invoke();
    }

    public static Color Get(string key)
    {
        var app = Application.Current;
        if (app != null && app.Resources.TryGetValue(key, out var v) && v is Color c) return c;
        return Color.FromArgb(Palette.TryGetValue(key, out var p) ? p.Light : "#000000");
    }
}
