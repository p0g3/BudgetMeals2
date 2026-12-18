namespace BudgetMeals;

public static class Planner
{
    public static readonly string[] DayNames = { "ПН", "ВТ", "СР", "ЧТ", "ПТ", "СБ", "ВС" };

    private static readonly string[] DayFull =
    {
        "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота", "Воскресенье"
    };

    private record Slot(int Day, string Meal, Dish Dish, bool Manual, List<Ingredient> Ings);

    private record Need(decimal RawGrams, decimal HomeUnits, decimal Units);

    public static decimal Factor(UserSettings s)
    {
        return Catalog.StoreFactor(s.Store) * Catalog.RegionFactor(s.Region);
    }

    // Цена одной единицы покупки (десятка, литра, пачки...)
    public static decimal UnitPrice(Product p, decimal factor)
    {
        return p.PricePerKg * p.Unit.Grams / 1000m * factor;
    }

    private static string Stem(string w)
    {
        w = w.Trim().ToLower();
        return w.Length <= 4 ? w : w.Substring(0, Math.Max(4, w.Length - 2));
    }

    public static bool ProductAllowed(Product p, UserSettings s)
    {
        switch (s.Diet)
        {
            case "Вегетарианское":
                if (p.Meat) return false;
                break;
            case "Веганское":
                if (p.Meat || p.Allergens.Contains("Яйца") || p.Allergens.Contains("Молоко") || p.Allergens.Contains("Мёд")) return false;
                break;
            case "С рыбой, без мяса":
                if (p.Meat && !p.Allergens.Contains("Рыба")) return false;
                break;
        }

        if (p.Allergens.Any(a => s.Allergies.Contains(a))) return false;

        var name = p.Name.ToLower();
        foreach (var stop in s.StopWords)
        {
            var stem = Stem(stop);
            if (stem.Length > 0 && name.Contains(stem)) return false;
        }
        return true;
    }

    public static bool IsAllowed(Dish d, UserSettings s)
    {
        foreach (var n in d.Needs)
        {
            if (!s.Equipment.Contains(n)) return false;
        }

        var dishName = d.Name.ToLower();
        foreach (var stop in s.StopWords)
        {
            var stem = Stem(stop);
            if (stem.Length > 0 && dishName.Contains(stem)) return false;
        }
        return d.Ingredients.All(i => ProductAllowed(Catalog.Find(i.Product), s));
    }

    public static List<Dish> AllowedDishes(UserSettings s)
    {
        return Catalog.Dishes.Where(d => IsAllowed(d, s)).ToList();
    }

    // Чем можно заменить продукт: сначала из той же категории
    public static List<Product> ReplacementOptions(UserSettings s, string orig, IEnumerable<string> inDish)
    {
        var origProd = Catalog.Find(orig);
        var skip = new HashSet<string>(inDish);
        return Catalog.Products
            .Where(p => !skip.Contains(p.Name) && ProductAllowed(p, s))
            .OrderBy(p => p.Category == origProd.Category ? 0 : 1)
            .ThenBy(p => p.Name)
            .Take(24)
            .ToList();
    }

    // ---------- Замены продуктов в блюде ----------

    private static Dictionary<(int, string, string), string> ParseEdits(UserSettings s)
    {
        var d = new Dictionary<(int, string, string), string>();
        foreach (var e in s.IngredientEdits)
        {
            var parts = e.Split('|');
            if (parts.Length == 4 && int.TryParse(parts[0], out var day))
            {
                d[(day, parts[1], parts[2])] = parts[3];
            }
        }
        return d;
    }

    public static void SetEdit(UserSettings s, int day, string meal, string orig, string? replacement)
    {
        string prefix = $"{day}|{meal}|{orig}|";
        s.IngredientEdits.RemoveAll(x => x.StartsWith(prefix));
        s.IngredientEdits.Add(prefix + (replacement ?? ""));
    }

    public static void ClearEdit(UserSettings s, int day, string meal, string orig)
    {
        s.IngredientEdits.RemoveAll(x => x.StartsWith($"{day}|{meal}|{orig}|"));
    }

    private static List<Ingredient> Effective(Dish d, int day, string meal, Dictionary<(int, string, string), string> edits)
    {
        var res = new List<Ingredient>();
        foreach (var ing in d.Ingredients)
        {
            if (edits.TryGetValue((day, meal, ing.Product), out var rep))
            {
                if (string.IsNullOrEmpty(rep)) continue;
                if (Catalog.TryFind(rep) == null) { res.Add(ing); continue; }
                res.Add(new Ingredient(rep, ing.Grams));
            }
            else
            {
                res.Add(ing);
            }
        }
        return res;
    }

    // ---------- Калории и БЖУ ----------

    private static Macros MacrosOf(IEnumerable<Ingredient> ings)
    {
        decimal k = 0, p = 0, f = 0, c = 0;
        foreach (var ing in ings)
        {
            var pr = Catalog.Find(ing.Product);
            decimal g = ing.Grams / 100m;
            k += g * pr.Kcal;
            p += g * pr.Protein;
            f += g * pr.Fat;
            c += g * pr.Carbs;
        }
        return new Macros(k, p, f, c);
    }

    private static Macros BaseMacros(Dish d) => MacrosOf(d.Ingredients);

    public static decimal PortionKcal(Dish d, UserSettings s)
    {
        return BaseMacros(d).Kcal * s.KcalFactor;
    }

    // Калории и БЖУ одной порции для тебя
    public static Macros PortionMacros(Dish d, UserSettings s)
    {
        return BaseMacros(d).Scale(s.KcalFactor);
    }

    // Цена одной порции на одного человека (с учётом его нормы)
    public static decimal PortionPrice(Dish d, UserSettings s)
    {
        return DishCost(d, Factor(s)) * s.KcalFactor;
    }

    private static decimal DishCost(Dish d, decimal factor)
    {
        return d.Ingredients.Sum(i => i.Grams / 1000m * Catalog.Find(i.Product).PricePerKg) * factor;
    }

    private static decimal ProteinShare(Dish d)
    {
        var m = BaseMacros(d);
        return m.Kcal > 0 ? m.Protein * 4m / m.Kcal : 0m;
    }

    private static int HomeScore(Dish d, UserSettings s)
    {
        return d.Ingredients.Count(i => s.HomeItems.ContainsKey(i.Product));
    }

    // ---------- Подбор блюд ----------

    private static List<Slot> Assign(
        Dictionary<string, List<Dish>> pools, List<string> meals, Dictionary<string, decimal> weights,
        decimal wsum, decimal budget, decimal persons, decimal factor, decimal scale, int variant,
        Dictionary<(int, string), string> overrides, UserSettings s)
    {
        var usage = new Dictionary<Dish, int>();
        foreach (var pool in pools.Values)
            foreach (var d in pool)
                usage[d] = 0;

        var list = new List<Slot>();
        for (int day = 0; day < 7; day++)
        {
            foreach (var m in meals)
            {
                decimal target = budget / 7m / persons * (weights[m] / wsum) * scale;
                var pool = pools[m];
                int min = pool.Min(d => usage[d]);
                var least = pool.Where(d => usage[d] == min).ToList();
                var fits = least.Where(d => DishCost(d, factor) <= target)
                                .OrderByDescending(d => HomeScore(d, s))
                                .ThenByDescending(d => DishCost(d, factor)).ToList();
                Dish pick = fits.Count > 0
                    ? fits[(variant + day) % Math.Min(3, fits.Count)]
                    : least.OrderBy(d => DishCost(d, factor)).First();

                bool manual = false;
                if (overrides.TryGetValue((day, m), out var dishName))
                {
                    var chosen = pool.FirstOrDefault(d => d.Name == dishName);
                    if (chosen != null)
                    {
                        pick = chosen;
                        manual = true;
                    }
                }

                usage[pick]++;
                list.Add(new Slot(day, m, pick, manual, new List<Ingredient>()));
            }
        }
        return list;
    }

    // Сколько нужно купить: учитываем, что уже есть дома, и округляем до упаковок
    private static Dictionary<string, Need> Needs(List<Slot> slots, decimal persons, UserSettings s)
    {
        var raw = new Dictionary<string, decimal>();
        foreach (var sl in slots)
        {
            foreach (var ing in sl.Ings)
            {
                raw[ing.Product] = (raw.TryGetValue(ing.Product, out var g) ? g : 0m) + ing.Grams * persons;
            }
        }

        var res = new Dictionary<string, Need>();
        foreach (var kv in raw)
        {
            var u = Catalog.Find(kv.Key).Unit;
            s.HomeItems.TryGetValue(kv.Key, out var homeUnits);
            decimal need = Math.Max(0m, kv.Value - homeUnits * u.Grams);
            decimal units = need <= 0m ? 0m : Math.Max(u.Step, Math.Ceiling(need / u.Grams / u.Step) * u.Step);
            res[kv.Key] = new Need(kv.Value, homeUnits, units);
        }
        return res;
    }

    private static decimal TotalCost(Dictionary<string, Need> needs, decimal factor, UserSettings s)
    {
        decimal items = needs.Sum(kv => kv.Value.Units * UnitPrice(Catalog.Find(kv.Key), factor));
        decimal extras = s.Extras.Sum(e => e.Qty * e.UnitPrice);
        return items + extras;
    }

    private static string QtyNum(decimal q)
    {
        return q.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }

    public static PlanResult Build(UserSettings s, int variant)
    {
        s.EnsurePeople();
        var r = new PlanResult { Store = s.Store, Budget = s.WeeklyBudget, NormKcal = s.DailyKcal };
        decimal factor = Factor(s);
        decimal persons = s.PersonFactor;

        var meals = Catalog.MealNames.Where(m => s.Meals.Contains(m)).ToList();
        if (meals.Count == 0)
        {
            r.Message = "Выбери хотя бы один приём пищи.";
            return r;
        }

        var allowed = AllowedDishes(s);
        var pools = new Dictionary<string, List<Dish>>();
        foreach (var m in meals)
        {
            var pool = allowed.Where(d => d.Meal == m).ToList();
            if (pool.Count == 0)
            {
                r.Message = $"Не нашлось блюд для приёма: {m}. Убери часть аллергий или стоп-продуктов, смени тип питания или отметь больше техники на кухне.";
                return r;
            }

            if (s.Diet == "Больше белка" && pool.Count > 3)
            {
                pool = pool.OrderByDescending(ProteinShare).Take(Math.Max(3, pool.Count / 2)).ToList();
            }
            pools[m] = pool;
        }

        var overrides = new Dictionary<(int, string), string>();
        foreach (var o in s.Overrides)
        {
            var parts = o.Split('|');
            if (parts.Length == 3 && int.TryParse(parts[0], out var dd))
            {
                overrides[(dd, parts[1])] = parts[2];
            }
        }
        var edits = ParseEdits(s);

        var weights = new Dictionary<string, decimal>
        {
            { "Завтрак", 0.25m }, { "Обед", 0.35m }, { "Перекус", 0.10m }, { "Ужин", 0.30m }
        };
        decimal wsum = meals.Sum(m => weights[m]);

        decimal scale = 1m;
        var slots = new List<Slot>();
        var needs = new Dictionary<string, Need>();
        decimal total = 0;

        for (int attempt = 0; attempt < 8; attempt++)
        {
            slots = Assign(pools, meals, weights, wsum, s.WeeklyBudget, persons, factor, scale, variant, overrides, s)
                .Select(sl => sl with { Ings = Effective(sl.Dish, sl.Day, sl.Meal, edits) })
                .ToList();
            needs = Needs(slots, persons, s);
            total = TotalCost(needs, factor, s);
            if (total <= s.WeeklyBudget) break;
            scale *= (s.WeeklyBudget / total) * 0.97m;
        }

        if (total > s.WeeklyBudget)
        {
            r.Warning = $"Бюджета маловато: корзина выходит на {Fmt.Money(total)}. Увеличь бюджет, замени дорогие блюда или убери часть своих продуктов.";
        }

        decimal totalKcal = 0;
        for (int day = 0; day < 7; day++)
        {
            var card = new DayCard { Index = day, DayName = DayNames[day] };
            var detail = new DayDetail { Title = DayFull[day], PeopleText = $"на {Fmt.People(s.PeopleCount)}" };
            decimal dayCost = 0;
            Macros dayBase = new Macros();

            foreach (var sl in slots.Where(x => x.Day == day))
            {
                var meal = new MealDetail
                {
                    Emoji = sl.Dish.Emoji,
                    MealName = sl.Meal.ToUpper(),
                    DishName = sl.Dish.Name + (sl.Manual ? "  ★" : ""),
                    VegText = sl.Dish.IsVegetarian ? "🌱 вегетарианское" : "",
                    Recipe = sl.Dish.Recipe,
                    VideoUrl = "https://rutube.ru/search/?query=" + Uri.EscapeDataString("рецепт " + sl.Dish.Name)
                };

                decimal mealCost = 0;
                foreach (var ing in sl.Dish.Ingredients)
                {
                    bool hasEdit = edits.TryGetValue((sl.Day, sl.Meal, ing.Product), out var rep);
                    bool removed = hasEdit && string.IsNullOrEmpty(rep);
                    var shown = Catalog.Find(hasEdit && !removed && Catalog.TryFind(rep!) != null ? rep! : ing.Product);
                    decimal g = ing.Grams * persons;
                    decimal c = removed ? 0m : g / 1000m * shown.PricePerKg * factor;
                    mealCost += c;
                    meal.Ingredients.Add(new IngredientLine
                    {
                        Day = sl.Day,
                        Meal = sl.Meal,
                        Orig = ing.Product,
                        Emoji = shown.Emoji,
                        Name = shown.Name,
                        StateText = removed ? "убрано" : (hasEdit ? $"вместо: {ing.Product.ToLower()}" : ""),
                        QtyText = Fmt.Qty(g),
                        CostText = removed ? "—" : Fmt.Money(c),
                        IsRemoved = removed,
                        IsReplaced = hasEdit && !removed
                    });
                }
                meal.CostText = Fmt.Money(mealCost);

                var baseM = MacrosOf(sl.Ings);
                if (s.CountKcal)
                {
                    meal.NutriText = "для тебя ≈ " + Fmt.MacroLine(baseM.Scale(s.KcalFactor));
                }
                detail.Meals.Add(meal);
                r.NutriSlots.Add(new NutriSlot { Day = day, Meal = sl.Meal, Base = baseM });

                dayCost += mealCost;
                dayBase = dayBase + baseM;
                card.Lines.Add(new SlotLine
                {
                    Emoji = sl.Dish.Emoji,
                    Text = $"{sl.Meal}: {sl.Dish.Name}" + (sl.Manual ? "  ★" : ""),
                    CostText = meal.CostText
                });
            }

            var dayUser = dayBase.Scale(s.KcalFactor);
            totalKcal += dayUser.Kcal;
            card.TotalText = Fmt.Money(dayCost);
            detail.TotalText = Fmt.Money(dayCost);
            if (s.CountKcal)
            {
                card.Summary = $"≈ {Fmt.Num(dayUser.Kcal)} ккал для тебя";
                detail.KcalText = $"Для тебя ≈ {Fmt.Num(dayUser.Kcal)} ккал, твоя норма {Fmt.Num(s.DailyKcal)}";
                detail.NutriText = $"Белки {Fmt.Num(dayUser.Protein)} г · Жиры {Fmt.Num(dayUser.Fat)} г · Углеводы {Fmt.Num(dayUser.Carbs)} г";
            }
            r.Days.Add(card);
            r.DayDetails.Add(detail);
        }
        r.AvgKcal = totalKcal / 7m;

        // Корзина по упаковкам
        int positions = 0;
        foreach (var cat in Catalog.CategoryOrder)
        {
            var items = needs
                .Where(kv => kv.Value.Units > 0 && Catalog.Find(kv.Key).Category == cat)
                .Select(kv =>
                {
                    var prod = Catalog.Find(kv.Key);
                    var up = UnitPrice(prod, factor);
                    var n = kv.Value;
                    return new ShoppingItem
                    {
                        Emoji = prod.Emoji,
                        Name = prod.Name,
                        QtyText = Fmt.Units(n.Units, prod.Unit),
                        UnitPriceText = $"{Fmt.Money(up)} за {prod.Unit.Per}",
                        NoteText = n.HomeUnits > 0 ? $"нужно {Fmt.Qty(n.RawGrams)}, дома есть {Fmt.Units(n.HomeUnits, prod.Unit)}" : "",
                        Cost = n.Units * up
                    };
                })
                .OrderByDescending(i => i.Cost)
                .ToList();
            if (items.Count > 0)
            {
                positions += items.Count;
                r.Groups.Add(new ShoppingGroup { Title = cat.ToUpper(), Items = items });
            }
        }

        if (s.Extras.Count > 0)
        {
            var extras = s.Extras.Select(e => new ShoppingItem
            {
                Emoji = e.Emoji,
                Name = e.Name,
                QtyText = $"{QtyNum(e.Qty)} {e.Unit}",
                UnitPriceText = $"{Fmt.Money(e.UnitPrice)} за {e.Unit}",
                Cost = e.Qty * e.UnitPrice,
                IsExtra = true,
                Extra = e
            }).ToList();
            positions += extras.Count;
            r.Groups.Add(new ShoppingGroup { Title = "МОИ ПРОДУКТЫ", Items = extras });
        }

        r.Total = total;
        r.Positions = positions;
        r.Progress = s.WeeklyBudget <= 0 ? 0 : Math.Min(1.0, (double)(total / s.WeeklyBudget));
        return r;
    }
}
