using System.Text.Json;

namespace BudgetMeals;

// Определение региона по IP-адресу через бесплатный сервис
public static class GeoService
{
    public static async Task<string?> DetectRegionAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
            var json = await http.GetStringAsync("https://ipwho.is/?lang=ru&fields=success,region,city");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.False) return null;

            string region = root.TryGetProperty("region", out var r) ? r.GetString() ?? "" : "";
            string city = root.TryGetProperty("city", out var c) ? c.GetString() ?? "" : "";
            return MapRegion(region, city);
        }
        catch
        {
            return null;
        }
    }

    private static string MapRegion(string region, string city)
    {
        string text = (region + " " + city).ToLower();
        if (text.Trim().Length == 0) return "Другой регион";

        if (text.Contains("московск")) return "Московская область";
        if (text.Contains("москва")) return "Москва";
        if (text.Contains("санкт") || text.Contains("ленинградск")) return "Санкт-Петербург";
        if (text.Contains("казань")) return "Татарстан";
        if (text.Contains("уфа")) return "Башкортостан";
        if (text.Contains("екатеринбург")) return "Свердловская область";
        if (text.Contains("владивосток")) return "Приморский край";

        foreach (var name in Catalog.Regions)
        {
            if (name == "Москва" || name == "Московская область" || name == "Санкт-Петербург" || name == "Другой регион") continue;
            string first = name.Split(' ', '-')[0].ToLower();
            string stem = first.Length > 7 ? first.Substring(0, 7) : first;
            if (text.Contains(stem)) return name;
        }
        return "Другой регион";
    }
}
