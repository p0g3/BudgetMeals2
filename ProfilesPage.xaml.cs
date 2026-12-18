namespace BudgetMeals;

public partial class ProfilesPage : ContentPage
{
    private static readonly string[] Avatars =
    {
        "🙂", "👩", "👨", "👧", "👦", "👵", "👴", "🐱", "🐶", "🦊", "🌿", "🍎"
    };

    private readonly List<string> _avatarSel = new() { "🙂" };
    private string? _confirmDeleteId;
    private string _pendingPhoto = "";

    public ProfilesPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _confirmDeleteId = null;
        _pendingPhoto = "";
        PhotoStatus.Text = "";
        NameEntry.Text = "";
        ErrorLabel.IsVisible = false;
        Chips.Build(AvatarFlex, Avatars, _avatarSel, true);
        UpdateLayoutState();
        LoadList();
    }

    private void UpdateLayoutState()
    {
        bool hasProfiles = ProfileStore.All.Count > 0;
        IntroLabel.Text = hasProfiles
            ? "Выбери, кто сегодня планирует меню"
            : "Создай первый профиль, чтобы начать";
        AddButton.IsVisible = hasProfiles && !FormPanel.IsVisible;
        if (!hasProfiles)
        {
            FormPanel.IsVisible = true;
            AddButton.IsVisible = false;
        }
        CancelButton.IsVisible = hasProfiles;
    }

    private void LoadList()
    {
        UpdateStatsCard();
        var cards = ProfileStore.All.Select(p =>
        {
            bool hasPhoto = !string.IsNullOrEmpty(p.PhotoPath) && File.Exists(p.PhotoPath);
            return new ProfileCard
            {
                Id = p.Id,
                Avatar = p.Avatar,
                HasPhoto = hasPhoto,
                Photo = hasPhoto ? ImageSource.FromFile(p.PhotoPath) : null,
                Name = p.Name,
                Info = p.Settings == null
                    ? "Параметры ещё не заданы"
                    : $"Бюджет {Fmt.Money(p.Settings.WeeklyBudget)} · {p.Settings.Store}",
                ActiveText = p.Id == ProfileStore.ActiveId ? "✓ сейчас выбран" : "",
                DeleteText = p.Id == _confirmDeleteId ? "Точно?" : "🗑"
            };
        }).ToList();

        BindableLayout.SetItemsSource(ProfilesLayout, null);
        BindableLayout.SetItemsSource(ProfilesLayout, cards);
    }

    private bool _themeLoading;

    private void OnThemeToggled(object sender, ToggledEventArgs e)
    {
        if (_themeLoading) return;
        ProfileStore.SetDark(e.Value);
        Chips.Build(AvatarFlex, Avatars, _avatarSel, true);
    }

    private void UpdateStatsCard()
    {
        var a = ProfileStore.Active;
        StatsCard.IsVisible = a != null;
        ThemeCard.IsVisible = a != null;
        if (a == null) return;

        _themeLoading = true;
        ThemeSwitch.IsToggled = a.DarkTheme;
        _themeLoading = false;
        ThemeHint.Text = $"Настройка сохраняется в профиле «{a.Name}»";

        StatsTitle.Text = $"Моя статистика · {a.Name}";
        if (a.Weights.Count == 0)
        {
            StatsSummary.Text = "Записывай вес и смотри, сколько сбросил или набрал";
        }
        else
        {
            var list = a.Weights.OrderBy(w => w.Date).ToList();
            decimal net = list.Last().Kg - list.First().Kg;
            StatsSummary.Text = list.Count == 1
                ? $"Сейчас {Fmt.Kg(list.Last().Kg)}"
                : $"Сейчас {Fmt.Kg(list.Last().Kg)} · {Fmt.KgSigned(net)} с начала";
        }
    }

    private async void OnOpenStats(object? sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Stats");
    }

    protected override bool OnBackButtonPressed()
    {
        if (FormPanel.IsVisible && ProfileStore.All.Count > 0)
        {
            OnCancelForm(this, EventArgs.Empty);
            return true;
        }
        if (ProfileStore.Active != null && SettingsStore.HasSaved)
        {
            Dispatcher.Dispatch(async () => await Shell.Current.GoToAsync("//Home"));
            return true;
        }
        return false;
    }

    private async void OnProfileTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is ProfileCard card)
        {
            ProfileStore.SetActive(card.Id);
            await Shell.Current.GoToAsync(SettingsStore.HasSaved ? "//Home" : "//Onboarding");
        }
    }

    private async void OnPhotoForProfile(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is ProfileCard card)
        {
            var path = await ProfileStore.PickPhotoAsync();
            if (path != null)
            {
                ProfileStore.SetPhoto(card.Id, path);
                LoadList();
            }
        }
    }

    private void OnDeleteClicked(object sender, EventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is ProfileCard card)
        {
            if (_confirmDeleteId == card.Id)
            {
                ProfileStore.Delete(card.Id);
                _confirmDeleteId = null;
                UpdateLayoutState();
            }
            else
            {
                _confirmDeleteId = card.Id;
            }
            LoadList();
        }
    }

    private void OnAddClicked(object sender, EventArgs e)
    {
        FormPanel.IsVisible = true;
        AddButton.IsVisible = false;
    }

    private void OnCancelForm(object sender, EventArgs e)
    {
        FormPanel.IsVisible = false;
        NameEntry.Text = "";
        _pendingPhoto = "";
        PhotoStatus.Text = "";
        ErrorLabel.IsVisible = false;
        UpdateLayoutState();
    }

    private async void OnPhotoForNew(object sender, EventArgs e)
    {
        var path = await ProfileStore.PickPhotoAsync();
        if (path != null)
        {
            _pendingPhoto = path;
            PhotoStatus.Text = "Фото выбрано ✓";
        }
        else
        {
            PhotoStatus.Text = "Фото не выбрано";
        }
    }

    private async void OnCreateClicked(object sender, EventArgs e)
    {
        var name = NameEntry.Text?.Trim() ?? "";
        if (name.Length == 0)
        {
            ErrorLabel.Text = "Введи имя профиля";
            ErrorLabel.IsVisible = true;
            return;
        }

        var profile = ProfileStore.Create(name, _avatarSel.FirstOrDefault() ?? "🙂", _pendingPhoto);
        ProfileStore.SetActive(profile.Id);
        await Shell.Current.GoToAsync("//Onboarding");
    }
}
