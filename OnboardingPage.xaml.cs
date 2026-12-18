using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;

namespace BudgetMeals;

public partial class OnboardingPage : ContentPage
{
    private const int LastStep = 8;

    private static readonly string[] Titles =
    {
        "Магазин и регион", "Состав", "Калории", "Питание", "Приёмы пищи",
        "Бюджет", "Стоп-продукты", "Что есть дома", "Кухня"
    };

    private static readonly string[] CountOptions = { "Нет, без подсчётов", "Да, у меня есть цель" };

    private static readonly string[] Diets =
    {
        "Без ограничений", "Вегетарианское", "Веганское", "С рыбой, без мяса", "Больше белка"
    };

    private static readonly Dictionary<string, string> DietHints = new()
    {
        { "Без ограничений", "Едим всё." },
        { "Вегетарианское", "Без мяса и рыбы, яйца и молочное можно." },
        { "Веганское", "Только растительное: без мяса, рыбы, яиц, молока и мёда." },
        { "С рыбой, без мяса", "Рыба можно, мясо нельзя." },
        { "Больше белка", "Выбираем блюда с большей долей белка." }
    };

    private const string FormulaText = "Посчитать по параметрам";
    private const string ManualText = "Задать вручную";

    private UserSettings _s = new();
    private List<string> _storeSel = new();
    private List<string> _regionSel = new();
    private List<string> _countSel = new();
    private List<string> _dietSel = new();
    private int _step;
    private bool _loadingBudget = true;
    private readonly List<BoxView> _bars = new();

    public OnboardingPage()
    {
        InitializeComponent();
        for (int i = 0; i <= LastStep; i++)
        {
            ProgressGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var bar = new BoxView { HeightRequest = 5, CornerRadius = 3, Color = AppTheming.Get("TLine") };
            ProgressGrid.Add(bar, i, 0);
            _bars.Add(bar);
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (ProfileStore.Active == null)
        {
            Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Profiles"));
            return;
        }

        _s = AppState.Settings ?? SettingsStore.Load() ?? new UserSettings();
        _s.EnsurePeople();
        ProfileLabel.Text = $"Умная корзина · {ProfileStore.Active.Name}";

        _storeSel = new List<string> { _s.Store };
        _regionSel = new List<string> { _s.Region };
        _countSel = new List<string> { _s.CountKcal ? CountOptions[1] : CountOptions[0] };
        _dietSel = new List<string> { Diets.Contains(_s.Diet) ? _s.Diet : Diets[0] };

        AdultsLabel.Text = _s.Adults.ToString();
        ChildrenLabel.Text = _s.Children.ToString();

        _loadingBudget = true;
        BudgetSlider.Value = (double)_s.WeeklyBudget;
        _loadingBudget = false;
        UpdateBudgetLabels();

        HomeSearch.Text = "";
        StopEntry.Text = "";
        RegionStatus.Text = "";
        LoadingPanel.IsVisible = false;
        ShowStep(0);
    }

    // ---------- Состав ----------

    private void OnAdultsMinus(object sender, EventArgs e)
    {
        if (_s.Adults > 1)
        {
            _s.Adults--;
            AdultsLabel.Text = _s.Adults.ToString();
            UpdateBudgetLabels();
        }
    }

    private void OnAdultsPlus(object sender, EventArgs e)
    {
        if (_s.Adults < 8)
        {
            _s.Adults++;
            AdultsLabel.Text = _s.Adults.ToString();
            UpdateBudgetLabels();
        }
    }

    private void OnChildrenMinus(object sender, EventArgs e)
    {
        if (_s.Children > 0)
        {
            _s.Children--;
            ChildrenLabel.Text = _s.Children.ToString();
            UpdateBudgetLabels();
        }
    }

    private void OnChildrenPlus(object sender, EventArgs e)
    {
        if (_s.Children < 8)
        {
            _s.Children++;
            ChildrenLabel.Text = _s.Children.ToString();
            UpdateBudgetLabels();
        }
    }

    // ---------- Регион ----------

    private async void OnDetectRegion(object sender, EventArgs e)
    {
        DetectButton.IsEnabled = false;
        RegionStatus.Text = "Определяем регион...";
        var region = await GeoService.DetectRegionAsync();
        DetectButton.IsEnabled = true;

        if (region == null)
        {
            RegionStatus.Text = "Не получилось определить. Выбери регион вручную.";
            return;
        }

        _regionSel.Clear();
        _regionSel.Add(region);
        Chips.Build(RegionFlex, Catalog.Regions, _regionSel, true);
        RegionStatus.Text = region == "Другой регион"
            ? "Регион не из списка, выбран «Другой регион». Можешь выбрать вручную."
            : $"Определено по интернет-адресу: {region}";
    }

    // ---------- Калории и люди ----------

    private void RebuildCount()
    {
        Chips.Build(CountFlex, CountOptions, _countSel, true, () =>
        {
            _s.CountKcal = _countSel[0] == CountOptions[1];
            RebuildPeople();
        });
        RebuildPeople();
    }

    private void RebuildPeople()
    {
        _s.EnsurePeople();
        PeopleLayout.Children.Clear();
        PeopleLayout.IsVisible = _s.CountKcal;
        CountHint.Text = _s.CountKcal
            ? "Выбери норму калорий для каждого человека: посчитаем по параметрам или зададим вручную."
            : "Без цифр: сытные сбалансированные блюда со средними порциями. Калории и БЖУ показывать не будем.";

        if (!_s.CountKcal) return;

        foreach (var spec in _s.PeopleSpecs)
        {
            PeopleLayout.Children.Add(MakePersonCard(spec));
        }
    }

    private View MakePersonCard(PersonSpec spec)
    {
        var accent = AppTheming.Get("TAccent");
        var ink = AppTheming.Get("TInk");

        var normLabel = new Label
        {
            FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = accent, HorizontalOptions = LayoutOptions.End
        };
        Action updateNorm = () => normLabel.Text = $"{Fmt.Num(spec.Kcal)} ккал";

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.Add(new Label { Text = spec.Name, FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = ink }, 0, 0);
        header.Add(normLabel, 1, 0);

        var body = new VerticalStackLayout { Spacing = 10 };
        body.Children.Add(header);

        if (spec.IsChild)
        {
            body.Children.Add(MakeKcalStepper(spec, updateNorm, 800, 3000));
            body.Children.Add(new Label
            {
                Text = "Ориентир по возрасту (можно поменять кнопками выше):",
                FontSize = 12, TextColor = AppTheming.Get("TInkMuted")
            });
            var presets = new FlexLayout { Wrap = FlexWrap.Wrap };
            var options = new (string Text, int Kcal)[]
            {
                ("до 3 лет · 1200", 1200), ("4-7 лет · 1600", 1600), ("8-12 лет · 2000", 2000), ("13-17 лет · 2300", 2300)
            };
            foreach (var o in options)
            {
                var kcal = o.Kcal;
                var chip = Chips.MakeChip(o.Text, spec.ManualKcal == kcal, 12, () =>
                {
                    spec.ManualKcal = kcal;
                    RebuildPeople();
                });
                chip.Margin = new Thickness(0, 0, 6, 6);
                presets.Children.Add(chip);
            }
            body.Children.Add(presets);
        }
        else
        {
            var modeSel = new List<string> { spec.Manual ? ManualText : FormulaText };
            var modeFlex = new FlexLayout { Wrap = FlexWrap.Wrap };
            Chips.Build(modeFlex, new[] { FormulaText, ManualText }, modeSel, true, () =>
            {
                spec.Manual = modeSel[0] == ManualText;
                RebuildPeople();
            });
            body.Children.Add(modeFlex);

            if (spec.Manual)
            {
                body.Children.Add(MakeKcalStepper(spec, updateNorm, 1200, 4000));
            }
            else
            {
                body.Children.Add(new Label { Text = "Пол", FontSize = 13, TextColor = AppTheming.Get("TInkSoft") });
                var sexSel = new List<string> { spec.Sex };
                var sexFlex = new FlexLayout { Wrap = FlexWrap.Wrap };
                Chips.Build(sexFlex, new[] { "Ж", "М" }, sexSel, true, () =>
                {
                    spec.Sex = sexSel[0];
                    updateNorm();
                });
                body.Children.Add(sexFlex);

                var grid = new Grid { ColumnSpacing = 8 };
                for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                grid.Add(MakeNumField("Возраст", spec.Age, 10, 100, v => spec.Age = v, updateNorm), 0, 0);
                grid.Add(MakeNumField("Рост, см", spec.Height, 100, 230, v => spec.Height = v, updateNorm), 1, 0);
                grid.Add(MakeNumField("Вес, кг", spec.Weight, 30, 250, v => spec.Weight = v, updateNorm), 2, 0);
                body.Children.Add(grid);

                body.Children.Add(new Label { Text = "Активность", FontSize = 13, TextColor = AppTheming.Get("TInkSoft") });
                var actSel = new List<string> { spec.Activity };
                var actFlex = new FlexLayout { Wrap = FlexWrap.Wrap };
                Chips.Build(actFlex, Nutrition.Activities, actSel, true, () =>
                {
                    spec.Activity = actSel[0];
                    updateNorm();
                });
                body.Children.Add(actFlex);

                body.Children.Add(new Label { Text = "Цель", FontSize = 13, TextColor = AppTheming.Get("TInkSoft") });
                var goalSel = new List<string> { spec.Goal };
                var goalFlex = new FlexLayout { Wrap = FlexWrap.Wrap };
                Chips.Build(goalFlex, Nutrition.Goals, goalSel, true, () =>
                {
                    spec.Goal = goalSel[0];
                    updateNorm();
                });
                body.Children.Add(goalFlex);

                body.Children.Add(new Label
                {
                    Text = "Формула Миффлина-Сан Жеора: основной обмен по полу, возрасту, росту и весу, умноженный на активность и цель.",
                    FontSize = 11, TextColor = AppTheming.Get("TInkMuted")
                });
            }
        }

        updateNorm();

        return new Border
        {
            BackgroundColor = AppTheming.Get("TCard"),
            StrokeThickness = 0,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(22) },
            Content = body
        };
    }

    private View MakeNumField(string title, int value, int min, int max, Action<int> setter, Action update)
    {
        var entry = new Entry
        {
            Text = value.ToString(),
            Keyboard = Keyboard.Numeric,
            MaxLength = 3,
            FontSize = 16,
            TextColor = AppTheming.Get("TInk"),
            HorizontalTextAlignment = TextAlignment.Center
        };
        entry.TextChanged += (sender, e) =>
        {
            if (int.TryParse(e.NewTextValue, out var v) && v >= min && v <= max)
            {
                setter(v);
                update();
            }
        };
        var stack = new VerticalStackLayout();
        stack.Children.Add(new Label { Text = title, FontSize = 12, TextColor = AppTheming.Get("TInkSoft") });
        stack.Children.Add(entry);
        return stack;
    }

    private View MakeKcalStepper(PersonSpec spec, Action update, int min, int max)
    {
        var valueLabel = new Label
        {
            Text = $"{Fmt.Num(spec.ManualKcal)} ккал",
            FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = AppTheming.Get("TAccent"),
            VerticalOptions = LayoutOptions.Center, HorizontalTextAlignment = TextAlignment.Center, WidthRequest = 120
        };
        var minus = new Button
        {
            Text = "−", WidthRequest = 48, HeightRequest = 48, CornerRadius = 24, Padding = 0, FontSize = 22,
            BackgroundColor = AppTheming.Get("TChip"), TextColor = AppTheming.Get("TAccent")
        };
        var plus = new Button
        {
            Text = "+", WidthRequest = 48, HeightRequest = 48, CornerRadius = 24, Padding = 0, FontSize = 22,
            BackgroundColor = AppTheming.Get("TChip"), TextColor = AppTheming.Get("TAccent")
        };
        minus.Clicked += (sender, e) =>
        {
            spec.ManualKcal = Math.Max(min, spec.ManualKcal - 100);
            valueLabel.Text = $"{Fmt.Num(spec.ManualKcal)} ккал";
            update();
        };
        plus.Clicked += (sender, e) =>
        {
            spec.ManualKcal = Math.Min(max, spec.ManualKcal + 100);
            valueLabel.Text = $"{Fmt.Num(spec.ManualKcal)} ккал";
            update();
        };

        var row = new HorizontalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.Center };
        row.Children.Add(minus);
        row.Children.Add(valueLabel);
        row.Children.Add(plus);
        return row;
    }

    // ---------- Питание ----------

    private void RebuildDiet()
    {
        Chips.Build(DietFlex, Diets, _dietSel, true, () =>
        {
            _s.Diet = _dietSel[0];
            DietHint.Text = DietHints.TryGetValue(_s.Diet, out var h) ? h : "";
        });
        DietHint.Text = DietHints.TryGetValue(_dietSel[0], out var hint) ? hint : "";
        Chips.Build(AllergyFlex, Catalog.Allergies, _s.Allergies, false);
    }

    // ---------- Бюджет ----------

    private void OnBudgetChanged(object sender, ValueChangedEventArgs e)
    {
        if (_loadingBudget) return;
        double snapped = Math.Round(e.NewValue / 250) * 250;
        if (Math.Abs(snapped - e.NewValue) > 0.01)
        {
            BudgetSlider.Value = snapped;
            return;
        }
        _s.WeeklyBudget = (decimal)snapped;
        UpdateBudgetLabels();
    }

    private void UpdateBudgetLabels()
    {
        BudgetLabel.Text = Fmt.Money(_s.WeeklyBudget);
        PerPersonLabel.Text = $"≈ {Fmt.Money(_s.WeeklyBudget / Math.Max(1, _s.PeopleCount))} на человека в неделю";
    }

    // ---------- Стоп-продукты (сетка, чтобы кнопки всегда были видны) ----------

    private void RebuildStops()
    {
        var selected = new List<View>();
        foreach (var w in _s.StopWords.ToList())
        {
            var word = w;
            selected.Add(Chips.MakeChip(word + " ✕", true, 12, () =>
            {
                _s.StopWords.Remove(word);
                RebuildStops();
            }));
        }
        StopSelectedTitle.IsVisible = selected.Count > 0;
        StopSelectedGrid.IsVisible = selected.Count > 0;
        Chips.FillGrid(StopSelectedGrid, selected, 2);

        var suggest = new List<View>();
        foreach (var w in Catalog.FrequentStops.Where(x => !_s.StopWords.Contains(x)))
        {
            var word = w;
            suggest.Add(Chips.MakeChip(word, false, 12, () =>
            {
                _s.StopWords.Add(word);
                RebuildStops();
            }));
        }
        Chips.FillGrid(StopSuggestGrid, suggest, 3);
    }

    private void OnAddStopClicked(object sender, EventArgs e)
    {
        var text = StopEntry.Text?.Trim();
        if (!string.IsNullOrEmpty(text) && !_s.StopWords.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase)))
        {
            _s.StopWords.Add(text);
            RebuildStops();
        }
        StopEntry.Text = "";
    }

    // ---------- Что есть дома ----------

    private void OnHomeSearchChanged(object? sender, TextChangedEventArgs e)
    {
        RebuildHome();
    }

    private void RebuildHome()
    {
        var q = (HomeSearch.Text ?? "").Trim().ToLower();
        var cards = new List<View>();
        foreach (var p in Catalog.Products.Where(p => q.Length == 0 || p.Name.ToLower().Contains(q)))
        {
            var prod = p;
            bool sel = _s.HomeItems.ContainsKey(prod.Name);
            cards.Add(Chips.MakeProductCard(prod.Emoji, prod.Name, sel, () =>
            {
                if (_s.HomeItems.ContainsKey(prod.Name))
                {
                    _s.HomeItems.Remove(prod.Name);
                }
                else
                {
                    _s.HomeItems[prod.Name] = Math.Max(prod.Unit.Step, 1m);
                }
                RebuildHome();
            }));
        }
        Chips.FillGrid(HomeGrid, cards, 3);

        HomeQtyLayout.Children.Clear();
        int shown = 0;
        foreach (var kv in _s.HomeItems.ToList())
        {
            var prod = Catalog.TryFind(kv.Key);
            if (prod == null)
            {
                _s.HomeItems.Remove(kv.Key);
                continue;
            }
            HomeQtyLayout.Children.Add(MakeHomeRow(prod));
            shown++;
        }
        HomeQtyTitle.IsVisible = shown > 0;
    }

    private View MakeHomeRow(Product prod)
    {
        var qtyLabel = new Label
        {
            Text = Fmt.Units(_s.HomeItems[prod.Name], prod.Unit),
            FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = AppTheming.Get("TAccent"),
            VerticalOptions = LayoutOptions.Center, HorizontalTextAlignment = TextAlignment.Center, WidthRequest = 90
        };
        var minus = new Button
        {
            Text = "−", WidthRequest = 40, HeightRequest = 40, CornerRadius = 20, Padding = 0, FontSize = 20,
            BackgroundColor = AppTheming.Get("TChip"), TextColor = AppTheming.Get("TAccent")
        };
        var plus = new Button
        {
            Text = "+", WidthRequest = 40, HeightRequest = 40, CornerRadius = 20, Padding = 0, FontSize = 20,
            BackgroundColor = AppTheming.Get("TChip"), TextColor = AppTheming.Get("TAccent")
        };
        var remove = new Button
        {
            Text = "✕", WidthRequest = 40, HeightRequest = 40, CornerRadius = 20, Padding = 0, FontSize = 16,
            BackgroundColor = AppTheming.Get("TBg"), TextColor = AppTheming.Get("TDanger")
        };
        minus.Clicked += (sender, e) =>
        {
            decimal q = _s.HomeItems[prod.Name] - prod.Unit.Step;
            if (q < prod.Unit.Step)
            {
                _s.HomeItems.Remove(prod.Name);
                RebuildHome();
            }
            else
            {
                _s.HomeItems[prod.Name] = q;
                qtyLabel.Text = Fmt.Units(q, prod.Unit);
            }
        };
        plus.Clicked += (sender, e) =>
        {
            decimal q = _s.HomeItems[prod.Name] + prod.Unit.Step;
            _s.HomeItems[prod.Name] = q;
            qtyLabel.Text = Fmt.Units(q, prod.Unit);
        };
        remove.Clicked += (sender, e) =>
        {
            _s.HomeItems.Remove(prod.Name);
            RebuildHome();
        };

        var grid = new Grid { ColumnSpacing = 6 };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.Add(new Label
        {
            Text = $"{prod.Emoji} {prod.Name}", FontSize = 15, TextColor = AppTheming.Get("TInk"),
            VerticalOptions = LayoutOptions.Center
        }, 0, 0);
        grid.Add(minus, 1, 0);
        grid.Add(qtyLabel, 2, 0);
        grid.Add(plus, 3, 0);
        grid.Add(remove, 4, 0);

        return new Border
        {
            BackgroundColor = AppTheming.Get("TCard"),
            StrokeThickness = 0,
            Padding = new Thickness(12, 8),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
            Content = grid
        };
    }

    // ---------- Шаги ----------

    private void ShowStep(int i)
    {
        _step = i;
        var panels = new View[] { Step1, Step2, Step3, Step4, Step5, Step6, Step7, Step8, Step9 };
        for (int k = 0; k < panels.Length; k++)
        {
            panels[k].IsVisible = k == i;
        }
        StepTitle.Text = Titles[i];
        StepCount.Text = $"Шаг {i + 1} из {LastStep + 1}";
        for (int k = 0; k < _bars.Count; k++)
        {
            _bars[k].Color = k <= i ? AppTheming.Get("TAccent") : AppTheming.Get("TLine");
        }
        BackButton.IsVisible = i > 0;
        NextButton.Text = i == LastStep ? "Составить рацион" : "Дальше";
        ErrorLabel.IsVisible = false;
        RefreshStep(i);
    }

    // Содержимое шага собираем в момент показа, чтобы всё сразу отрисовывалось
    private void RefreshStep(int i)
    {
        switch (i)
        {
            case 0:
                Chips.Build(StoreFlex, Catalog.Stores, _storeSel, true);
                Chips.Build(RegionFlex, Catalog.Regions, _regionSel, true);
                break;
            case 2:
                RebuildCount();
                break;
            case 3:
                RebuildDiet();
                break;
            case 4:
                Chips.Build(MealsFlex, Catalog.MealNames, _s.Meals, false, null, true);
                break;
            case 5:
                UpdateBudgetLabels();
                break;
            case 6:
                RebuildStops();
                break;
            case 7:
                RebuildHome();
                break;
            case 8:
                Chips.Build(EquipFlex, Catalog.Equipment, _s.Equipment, false);
                break;
        }
    }

    private async void OnTopBack(object? sender, TappedEventArgs e)
    {
        if (_step > 0)
        {
            ShowStep(_step - 1);
        }
        else
        {
            await Shell.Current.GoToAsync(SettingsStore.HasSaved ? "//Home" : "//Profiles");
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (ProfileStore.Active == null) return false;
        if (LoadingPanel.IsVisible) return true;
        if (_step > 0)
        {
            ShowStep(_step - 1);
        }
        else
        {
            Dispatcher.Dispatch(async () =>
                await Shell.Current.GoToAsync(SettingsStore.HasSaved ? "//Home" : "//Profiles"));
        }
        return true;
    }

    private void OnBackClicked(object sender, EventArgs e)
    {
        if (_step > 0) ShowStep(_step - 1);
    }

    private async void OnNextClicked(object sender, EventArgs e)
    {
        if (_step == 0 && (_storeSel.Count == 0 || _regionSel.Count == 0))
        {
            ShowError("Выбери магазин и регион");
            return;
        }
        if (_step == 4 && _s.Meals.Count == 0)
        {
            ShowError("Отметь хотя бы один приём пищи");
            return;
        }

        if (_step < LastStep)
        {
            ShowStep(_step + 1);
        }
        else
        {
            await Finish();
        }
    }

    private void ShowError(string text)
    {
        ErrorLabel.Text = text;
        ErrorLabel.IsVisible = true;
    }

    private async Task Finish()
    {
        _s.Store = _storeSel.FirstOrDefault() ?? "Магнит";
        _s.Region = _regionSel.FirstOrDefault() ?? "Другой регион";
        _s.CountKcal = _countSel.FirstOrDefault() == CountOptions[1];
        _s.Diet = _dietSel.FirstOrDefault() ?? "Без ограничений";
        _s.EnsurePeople();

        var plan = Planner.Build(_s, 0);
        if (plan.Days.Count == 0)
        {
            ShowError(plan.Message);
            return;
        }

        var lines = new[] { LoadLine1, LoadLine2, LoadLine3, LoadLine4 };
        var texts = new[]
        {
            "Смотрим цены в магазине",
            _s.CountKcal ? "Считаем порции под норму каждого" : "Подбираем порции",
            "Убираем стоп-продукты",
            "Собираем блюда на неделю"
        };
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].Text = "○   " + texts[i];
            lines[i].Opacity = 0.45;
        }
        LoadingPanel.IsVisible = true;

        for (int i = 0; i < lines.Length; i++)
        {
            await Task.Delay(450);
            lines[i].Text = "✓   " + texts[i];
            lines[i].Opacity = 1;
        }
        await Task.Delay(300);

        AppState.Settings = _s;
        AppState.Variant = 0;
        AppState.Plan = plan;
        SettingsStore.Save(_s);

        await Shell.Current.GoToAsync("//Home");
    }
}
