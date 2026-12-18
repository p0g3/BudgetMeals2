using System.Text.Json;

namespace BudgetMeals;

public class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Avatar { get; set; } = "🙂";
    public string PhotoPath { get; set; } = "";
    public UserSettings? Settings { get; set; }
    public List<WeightEntry> Weights { get; set; } = new();
    public decimal TargetKg { get; set; }
    public bool DarkTheme { get; set; }
}

public class ProfileData
{
    public List<Profile> Profiles { get; set; } = new();
    public string ActiveId { get; set; } = "";
}

public class ProfileCard
{
    public string Id { get; set; } = "";
    public string Avatar { get; set; } = "";
    public ImageSource? Photo { get; set; }
    public bool HasPhoto { get; set; }
    public bool ShowEmoji => !HasPhoto;
    public string Name { get; set; } = "";
    public string Info { get; set; } = "";
    public string ActiveText { get; set; } = "";
    public string DeleteText { get; set; } = "🗑";
}

public static class ProfileStore
{
    private const string Key = "profiles_v1";
    private const string LegacyKey = "settings_v3";

    private static readonly ProfileData Data = Load();

    public static IReadOnlyList<Profile> All => Data.Profiles;

    public static string ActiveId => Data.ActiveId;

    public static Profile? Active => Data.Profiles.FirstOrDefault(p => p.Id == Data.ActiveId);

    private static ProfileData Load()
    {
        try
        {
            var json = Preferences.Default.Get(Key, "");
            if (!string.IsNullOrEmpty(json))
            {
                var d = JsonSerializer.Deserialize<ProfileData>(json);
                if (d != null)
                {
                    foreach (var p in d.Profiles) p.Settings?.Normalize();
                    return d;
                }
            }

            // Если раньше были сохранены настройки без профилей, делаем из них первый профиль
            var old = Preferences.Default.Get(LegacyKey, "");
            if (!string.IsNullOrEmpty(old))
            {
                var s = JsonSerializer.Deserialize<UserSettings>(old);
                if (s != null)
                {
                    s.Normalize();
                    var p = new Profile { Name = "Я", Avatar = "🙂", Settings = s };
                    return new ProfileData { Profiles = { p }, ActiveId = p.Id };
                }
            }
        }
        catch
        {
        }
        return new ProfileData();
    }

    private static void Save()
    {
        try { Preferences.Default.Set(Key, JsonSerializer.Serialize(Data)); }
        catch { }
    }

    public static Profile Create(string name, string avatar, string photoPath)
    {
        var p = new Profile { Name = name, Avatar = avatar, PhotoPath = photoPath };
        Data.Profiles.Add(p);
        Save();
        return p;
    }

    public static void SetActive(string id)
    {
        Data.ActiveId = id;
        Save();
        AppState.Reset();
        AppTheming.Apply(Active?.DarkTheme ?? false);
    }

    public static void SetDark(bool dark)
    {
        var a = Active;
        if (a == null) return;
        a.DarkTheme = dark;
        Save();
        AppTheming.Apply(dark);
    }

    public static void SetPhoto(string id, string path)
    {
        var p = Data.Profiles.FirstOrDefault(x => x.Id == id);
        if (p == null) return;
        DeleteFile(p.PhotoPath);
        p.PhotoPath = path;
        Save();
    }

    public static void Delete(string id)
    {
        var p = Data.Profiles.FirstOrDefault(x => x.Id == id);
        if (p != null) DeleteFile(p.PhotoPath);

        Data.Profiles.RemoveAll(x => x.Id == id);
        if (Data.ActiveId == id)
        {
            Data.ActiveId = Data.Profiles.FirstOrDefault()?.Id ?? "";
        }
        Save();
        AppState.Reset();
        AppTheming.Apply(Active?.DarkTheme ?? false);
    }

    // Запись веса: обновляет и вес в параметрах, чтобы пересчиталась норма калорий
    public static void AddWeight(decimal kg, DateTime date)
    {
        var a = Active;
        if (a == null) return;
        a.Weights.Add(new WeightEntry { Date = date.Date, Kg = kg });
        a.Weights = a.Weights.OrderBy(w => w.Date).ToList();
        if (a.Settings != null)
        {
            a.Settings.Me.Weight = (int)Math.Clamp(Math.Round(a.Weights.Last().Kg), 30m, 250m);
            AppState.Plan = null;
        }
        Save();
    }

    public static void RemoveWeight(WeightEntry entry)
    {
        var a = Active;
        if (a == null) return;
        a.Weights.Remove(entry);
        Save();
    }

    public static void SetTarget(decimal kg)
    {
        var a = Active;
        if (a == null) return;
        a.TargetKg = kg;
        Save();
    }

    public static void SaveSettings(UserSettings s)
    {
        var a = Active;
        if (a != null)
        {
            a.Settings = s;
            Save();
        }
    }

    private static void DeleteFile(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
        }
        catch
        {
        }
    }

    // Выбор фото из галереи: файл копируется в папку приложения
    public static async Task<string?> PickPhotoAsync()
    {
        try
        {
            var result = await MediaPicker.Default.PickPhotoAsync();
            if (result == null) return null;

            var path = Path.Combine(FileSystem.AppDataDirectory, $"avatar_{Guid.NewGuid():N}.jpg");
            using var src = await result.OpenReadAsync();
            using var dst = File.Create(path);
            await src.CopyToAsync(dst);
            return path;
        }
        catch
        {
            return null;
        }
    }
}
