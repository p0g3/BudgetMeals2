using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Serialization;

namespace BudgetMeals;

public static class Nutrition
{
    public static readonly string[] Activities = { "Сидячая", "Лёгкая", "Средняя", "Высокая" };
    public static readonly string[] Goals = { "Похудеть", "Держать вес", "Набрать" };

    // Формула Миффлина-Сан Жеора: основной обмен, умноженный на активность и цель
    public static decimal Calc(PersonSpec p)
    {
        double bmr = 10.0 * p.Weight + 6.25 * p.Height - 5.0 * p.Age + (p.Sex == "М" ? 5 : -161);
        double act = p.Activity switch
        {
            "Сидячая" => 1.2,
            "Лёгкая" => 1.375,
            "Средняя" => 1.55,
            "Высокая" => 1.725,
            _ => 1.375
        };
        double goal = p.Goal switch
        {
            "Похудеть" => 0.85,
            "Набрать" => 1.15,
            _ => 1.0
        };
        double kcal = Math.Clamp(bmr * act * goal, 1200.0, 4000.0);
        return Math.Round((decimal)kcal);
    }
}

public record PersonInfo(string Label, decimal Kcal)
{
    public decimal Factor => Math.Clamp(Kcal / 1700m, 0.4m, 1.8m);
}

public readonly record struct Macros(decimal Kcal, decimal Protein, decimal Fat, decimal Carbs)
{
    public static Macros operator +(Macros a, Macros b) =>
        new(a.Kcal + b.Kcal, a.Protein + b.Protein, a.Fat + b.Fat, a.Carbs + b.Carbs);

    public Macros Scale(decimal f) => new(Kcal * f, Protein * f, Fat * f, Carbs * f);
}

// Единица покупки: кг, литр, десяток, штука, пачка...
public record UnitInfo(string One, string Few, string Many, string Per, decimal Grams, decimal Step, bool Countable);

// Один человек, на которого готовим
public class PersonSpec
{
    public string Name { get; set; } = "";
    public bool IsChild { get; set; }
    public bool Manual { get; set; }
    public int ManualKcal { get; set; } = 2000;
    public string Sex { get; set; } = "Ж";
    public int Age { get; set; } = 25;
    public int Height { get; set; } = 170;
    public int Weight { get; set; } = 65;
    public string Activity { get; set; } = "Лёгкая";
    public string Goal { get; set; } = "Держать вес";

    [JsonIgnore]
    public decimal Kcal => (IsChild || Manual) ? ManualKcal : Nutrition.Calc(this);
}

// Продукт, который пользователь добавил в корзину сам
public class ExtraItem
{
    public string Emoji { get; set; } = "🛍";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "шт";
    public decimal Qty { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}

public class UserSettings
{
    public string Store { get; set; } = "Магнит";
    public string Region { get; set; } = "Другой регион";
    public int Adults { get; set; } = 2;
    public int Children { get; set; }
    public bool Kids { get; set; } // старое поле, нужно только для совместимости
    public bool Vegetarian { get; set; } // старое поле, заменено на Diet
    public string Diet { get; set; } = "Без ограничений";
    public bool CountKcal { get; set; } = true;

    // Старые поля для первого человека, нужны только для перехода со старых версий
    public string Sex { get; set; } = "Ж";
    public int Age { get; set; } = 25;
    public int Height { get; set; } = 170;
    public int Weight { get; set; } = 65;
    public string Activity { get; set; } = "Лёгкая";
    public string Goal { get; set; } = "Держать вес";
    public List<int> AdultKcal { get; set; } = new();
    public List<int> ChildKcal { get; set; } = new();

    public List<PersonSpec> PeopleSpecs { get; set; } = new();

    public List<string> Meals { get; set; } = new() { "Завтрак", "Обед", "Ужин" };
    public decimal WeeklyBudget { get; set; } = 6500;
    public List<string> Allergies { get; set; } = new();
    public List<string> StopWords { get; set; } = new();
    public List<string> Equipment { get; set; } = new() { "Плита", "Духовка", "Микроволновка" };

    // Блюда, которые пользователь выбрал сам. Формат: "день|приём пищи|название блюда"
    public List<string> Overrides { get; set; } = new();

    // Замены и удаления продуктов в блюде. Формат: "день|приём пищи|продукт|чем заменить (пусто = убрать)"
    public List<string> IngredientEdits { get; set; } = new();

    // Что уже есть дома: продукт -> сколько единиц покупки
    public Dictionary<string, decimal> HomeItems { get; set; } = new();

    // Свои продукты, которые всегда попадают в корзину
    public List<ExtraItem> Extras { get; set; } = new();

    [JsonIgnore]
    public PersonSpec Me
    {
        get
        {
            if (PeopleSpecs.Count == 0) EnsurePeople();
            return PeopleSpecs[0];
        }
    }

    [JsonIgnore]
    public decimal DailyKcal => Me.Kcal;

    // Все люди, на которых готовим. Без подсчёта калорий берём средние нормы.
    public List<PersonInfo> People()
    {
        EnsurePeople();
        return PeopleSpecs
            .Select(p => new PersonInfo(p.Name, CountKcal ? p.Kcal : (p.IsChild ? 1500 : 2000)))
            .ToList();
    }

    // Размер порции для тебя относительно базовой (около 1700 ккал в день)
    [JsonIgnore]
    public decimal KcalFactor => People()[0].Factor;

    // Сумма размеров порций всех людей
    [JsonIgnore]
    public decimal PersonFactor => People().Sum(p => p.Factor);

    [JsonIgnore]
    public int PeopleCount => Adults + Children;

    // Приводим список людей в соответствие с числом взрослых и детей
    public void EnsurePeople()
    {
        if (Adults < 1) Adults = 1;
        if (Children < 0) Children = 0;

        if (PeopleSpecs.Count == 0)
        {
            PeopleSpecs.Add(new PersonSpec
            {
                Sex = Sex, Age = Age, Height = Height, Weight = Weight, Activity = Activity, Goal = Goal
            });
            for (int i = 0; i < Adults - 1; i++)
            {
                PeopleSpecs.Add(new PersonSpec { Manual = true, ManualKcal = i < AdultKcal.Count ? AdultKcal[i] : 2000 });
            }
            for (int i = 0; i < Children; i++)
            {
                PeopleSpecs.Add(new PersonSpec { IsChild = true, Manual = true, ManualKcal = i < ChildKcal.Count ? ChildKcal[i] : 1500 });
            }
        }

        var adults = PeopleSpecs.Where(p => !p.IsChild).ToList();
        var kids = PeopleSpecs.Where(p => p.IsChild).ToList();
        while (adults.Count < Adults) adults.Add(new PersonSpec { Manual = true, ManualKcal = 2000 });
        while (adults.Count > Adults) adults.RemoveAt(adults.Count - 1);
        while (kids.Count < Children) kids.Add(new PersonSpec { IsChild = true, Manual = true, ManualKcal = 1500 });
        while (kids.Count > Children) kids.RemoveAt(kids.Count - 1);

        PeopleSpecs = adults.Concat(kids).ToList();
        for (int i = 0; i < adults.Count; i++) adults[i].Name = i == 0 ? "Ты" : $"Взрослый {i + 1}";
        for (int i = 0; i < kids.Count; i++) { kids[i].Name = $"Ребёнок {i + 1}"; kids[i].IsChild = true; }
    }

    public void Normalize()
    {
        if (Kids && Children == 0) Children = 1;
        Kids = false;
        if (Vegetarian && Diet == "Без ограничений") Diet = "Вегетарианское";
        Vegetarian = false;
        EnsurePeople();
    }
}

public class WeightEntry
{
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal Kg { get; set; }
}

public class WeightRow
{
    public WeightEntry Entry { get; set; } = new();
    public string DateText { get; set; } = "";
    public string KgText { get; set; } = "";
    public string DeltaText { get; set; } = "";
    public Color DeltaColor { get; set; } = Colors.Gray;
}

public class NutriSlot
{
    public int Day { get; set; }
    public string Meal { get; set; } = "";
    public Macros Base { get; set; }
}

public class SimpleRow
{
    public string Title { get; set; } = "";
    public string Main { get; set; } = "";
    public string Sub { get; set; } = "";
}

public class Product
{
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal PricePerKg { get; set; }
    public int Kcal { get; set; }
    public decimal Protein { get; set; }
    public decimal Fat { get; set; }
    public decimal Carbs { get; set; }
    public bool Meat { get; set; }
    public string[] Allergens { get; set; } = Array.Empty<string>();
    public UnitInfo Unit { get; set; } = new("кг", "кг", "кг", "кг", 1000m, 0.5m, false);
}

public record Ingredient(string Product, int Grams);

public class Dish
{
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    public string Meal { get; set; } = "";
    public string Recipe { get; set; } = "";
    public string[] Needs { get; set; } = Array.Empty<string>();
    public List<Ingredient> Ingredients { get; set; } = new();

    public bool IsVegetarian => Ingredients.All(i => !Catalog.Find(i.Product).Meat);

    public bool IsVegan => Ingredients.All(i =>
    {
        var p = Catalog.Find(i.Product);
        return !p.Meat && !p.Allergens.Contains("Яйца") && !p.Allergens.Contains("Молоко") && !p.Allergens.Contains("Мёд");
    });
}

public class DishCard
{
    public Dish Dish { get; set; } = new();
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    public string MealText { get; set; } = "";
    public string VegText { get; set; } = "";
    public string PriceText { get; set; } = "";
    public string KcalText { get; set; } = "";
    public string MacroText { get; set; } = "";
    public string IngText { get; set; } = "";
}

public class SlotLine
{
    public string Emoji { get; set; } = "";
    public string Text { get; set; } = "";
    public string CostText { get; set; } = "";
}

public class DayCard
{
    public int Index { get; set; }
    public string DayName { get; set; } = "";
    public string TotalText { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<SlotLine> Lines { get; set; } = new();
}

public class IngredientLine
{
    public int Day { get; set; }
    public string Meal { get; set; } = "";
    public string Orig { get; set; } = "";
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    public string StateText { get; set; } = "";
    public bool HasState => !string.IsNullOrEmpty(StateText);
    public string QtyText { get; set; } = "";
    public string CostText { get; set; } = "";
    public bool IsRemoved { get; set; }
    public bool IsReplaced { get; set; }
    public bool CanEdit => !IsRemoved;
    public bool CanRestore => IsRemoved || IsReplaced;
}

public class MealDetail
{
    public string Emoji { get; set; } = "";
    public string MealName { get; set; } = "";
    public string DishName { get; set; } = "";
    public string VegText { get; set; } = "";
    public string CostText { get; set; } = "";
    public string NutriText { get; set; } = "";
    public bool HasNutri => !string.IsNullOrEmpty(NutriText);
    public string Recipe { get; set; } = "";
    public string VideoUrl { get; set; } = "";
    public List<IngredientLine> Ingredients { get; set; } = new();
}

public class DayDetail
{
    public string Title { get; set; } = "";
    public string TotalText { get; set; } = "";
    public string KcalText { get; set; } = "";
    public string NutriText { get; set; } = "";
    public string PeopleText { get; set; } = "";
    public List<MealDetail> Meals { get; set; } = new();
}

public class ShoppingItem : INotifyPropertyChanged
{
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    public string QtyText { get; set; } = "";
    public string UnitPriceText { get; set; } = "";
    public string NoteText { get; set; } = "";
    public bool HasNote => !string.IsNullOrEmpty(NoteText);
    public string DetailText => string.IsNullOrEmpty(UnitPriceText) ? QtyText : $"{QtyText} · {UnitPriceText}";
    public decimal Cost { get; set; }
    public string CostText => Fmt.Money(Cost);
    public bool IsExtra { get; set; }
    public ExtraItem? Extra { get; set; }

    private bool _isBought;
    public bool IsBought
    {
        get => _isBought;
        set
        {
            if (_isBought != value)
            {
                _isBought = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsBought)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public class ShoppingGroup : INotifyPropertyChanged
{
    public string Title { get; set; } = "";
    public List<ShoppingItem> Items { get; set; } = new();
    public string Counter => $"{Items.Count(i => i.IsBought)}/{Items.Count}";

    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Counter)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public class PlanResult
{
    public List<DayCard> Days { get; set; } = new();
    public List<DayDetail> DayDetails { get; set; } = new();
    public List<NutriSlot> NutriSlots { get; set; } = new();
    public List<ShoppingGroup> Groups { get; set; } = new();
    public decimal Total { get; set; }
    public decimal Budget { get; set; }
    public decimal AvgKcal { get; set; }
    public decimal NormKcal { get; set; }
    public int Positions { get; set; }
    public double Progress { get; set; }
    public string Store { get; set; } = "";
    public string Message { get; set; } = "";
    public string Warning { get; set; } = "";
    public bool HasWarning => !string.IsNullOrEmpty(Warning);
}

public static class AppState
{
    public static UserSettings? Settings { get; set; }
    public static PlanResult? Plan { get; set; }
    public static int Variant { get; set; }
    public static int SelectedDay { get; set; }

    // Куда отправить пользователя, если плана ещё нет
    public static string FallbackRoute => ProfileStore.Active == null ? "//Profiles" : "//Onboarding";

    public static void Reset()
    {
        Settings = null;
        Plan = null;
        Variant = 0;
        SelectedDay = 0;
    }

    public static bool EnsurePlan()
    {
        if (ProfileStore.Active == null) return false;
        if (Plan != null && Plan.Days.Count > 0) return true;
        Settings ??= SettingsStore.Load();
        if (Settings == null) return false;
        var p = Planner.Build(Settings, Variant);
        if (p.Days.Count == 0) return false;
        Plan = p;
        return true;
    }

    // Пересобираем план, сохраняя отметки «куплено» в корзине
    public static void RebuildPlan()
    {
        if (Settings == null) return;
        var bought = new HashSet<string>();
        if (Plan != null)
        {
            foreach (var g in Plan.Groups)
                foreach (var i in g.Items)
                    if (i.IsBought) bought.Add(i.Name);
        }
        var p = Planner.Build(Settings, Variant);
        if (p.Days.Count == 0) return;
        foreach (var g in p.Groups)
            foreach (var i in g.Items)
                if (bought.Contains(i.Name)) i.IsBought = true;
        Plan = p;
    }
}

public static class Fmt
{
    public static string Num(decimal v)
    {
        return Math.Round(v).ToString("N0", CultureInfo.InvariantCulture).Replace(",", "\u00A0");
    }

    public static string Money(decimal v) => Num(v) + "\u00A0₽";

    public static string Qty(decimal grams)
    {
        if (grams >= 1000)
        {
            return (grams / 1000m).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + " кг";
        }
        return Math.Round(grams).ToString(CultureInfo.InvariantCulture) + " г";
    }

    // Количество в единицах покупки: «2 десятка», «1,5 кг», «3 шт»
    public static string Units(decimal q, UnitInfo u)
    {
        if (q == Math.Floor(q))
        {
            long n = (long)q;
            bool few = n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 12 && n % 100 <= 14);
            string word = (n % 10 == 1 && n % 100 != 11) ? u.One : (few ? u.Few : u.Many);
            return $"{n} {word}";
        }
        return q.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + " " + u.Many;
    }

    public static string Kg(decimal v)
    {
        return v.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " кг";
    }

    public static string KgSigned(decimal v)
    {
        if (v > 0) return "+" + Kg(v);
        if (v < 0) return "−" + Kg(-v);
        return Kg(0);
    }

    public static string MacroLine(Macros m)
    {
        return $"{Num(m.Kcal)} ккал · Б {Num(m.Protein)} г · Ж {Num(m.Fat)} г · У {Num(m.Carbs)} г";
    }

    public static string People(int n)
    {
        bool few = n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 12 && n % 100 <= 14);
        return n == 1 || few ? $"{n} человека" : $"{n} человек";
    }

    public static string Positions(int n)
    {
        if (n % 10 == 1 && n % 100 != 11) return $"{n} позиция";
        bool few = n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 12 && n % 100 <= 14);
        return few ? $"{n} позиции" : $"{n} позиций";
    }
}
