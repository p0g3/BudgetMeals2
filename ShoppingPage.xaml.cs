using System.Globalization;

namespace BudgetMeals;

public partial class ShoppingPage : ContentPage
{
    private static readonly string[] Units = { "шт", "кг", "л", "пачка", "десяток" };

    private readonly List<string> _unitSel = new() { "шт" };
    private decimal _qty = 1;

    public ShoppingPage()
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
        Chips.Build(UnitFlex, Units, _unitSel, true, UpdateQtyLabel);
        UpdateQtyLabel();
        Bind();
    }

    private void Bind()
    {
        BindableLayout.SetItemsSource(GroupsLayout, null);
        BindableLayout.SetItemsSource(GroupsLayout, AppState.Plan!.Groups);
        UpdateInfo();
    }

    protected override bool OnBackButtonPressed()
    {
        Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Home"));
        return true;
    }

    private void OnCheckChanged(object sender, CheckedChangedEventArgs e)
    {
        UpdateInfo();
    }

    private void OnResetClicked(object sender, EventArgs e)
    {
        var p = AppState.Plan;
        if (p == null) return;
        foreach (var item in p.Groups.SelectMany(g => g.Items))
        {
            item.IsBought = false;
        }
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        var p = AppState.Plan;
        if (p == null) return;

        foreach (var g in p.Groups) g.Refresh();

        var items = p.Groups.SelectMany(g => g.Items).ToList();
        int total = items.Count;
        int bought = items.Count(i => i.IsBought);
        CounterLabel.Text = $"{bought} из {total}";
        BoughtBar.Progress = total == 0 ? 0 : (double)bought / total;
        TotalLabel.Text = $"Всего: {Fmt.Money(p.Total)}  ·  в корзине: {Fmt.Money(items.Where(i => i.IsBought).Sum(i => i.Cost))}";
    }

    // ---------- Свои продукты ----------

    private decimal QtyStep()
    {
        var unit = _unitSel.FirstOrDefault() ?? "шт";
        return unit == "кг" || unit == "л" ? 0.5m : 1m;
    }

    private void UpdateQtyLabel()
    {
        if (_qty < QtyStep()) _qty = QtyStep();
        ExtraQtyLabel.Text = _qty.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private void OnQtyMinus(object sender, EventArgs e)
    {
        _qty = Math.Max(QtyStep(), _qty - QtyStep());
        UpdateQtyLabel();
    }

    private void OnQtyPlus(object sender, EventArgs e)
    {
        _qty += QtyStep();
        UpdateQtyLabel();
    }

    private void OnAddExtra(object sender, EventArgs e)
    {
        ExtraError.IsVisible = false;
        var s = AppState.Settings;
        if (s == null) return;

        var name = ExtraName.Text?.Trim() ?? "";
        var priceText = (ExtraPrice.Text ?? "").Trim().Replace(',', '.');
        if (name.Length == 0)
        {
            ExtraError.Text = "Введи название продукта";
            ExtraError.IsVisible = true;
            return;
        }
        if (!decimal.TryParse(priceText, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) || price < 0 || price > 100000)
        {
            ExtraError.Text = "Введи цену за единицу, например 120";
            ExtraError.IsVisible = true;
            return;
        }

        s.Extras.Add(new ExtraItem
        {
            Name = name,
            Unit = _unitSel.FirstOrDefault() ?? "шт",
            Qty = _qty,
            UnitPrice = price
        });
        SettingsStore.Save(s);
        AppState.RebuildPlan();

        ExtraName.Text = "";
        ExtraPrice.Text = "";
        _qty = QtyStep();
        UpdateQtyLabel();
        Bind();
    }

    private void OnDeleteExtra(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is ShoppingItem item && item.Extra != null && AppState.Settings != null)
        {
            AppState.Settings.Extras.Remove(item.Extra);
            SettingsStore.Save(AppState.Settings);
            AppState.RebuildPlan();
            Bind();
        }
    }
}
