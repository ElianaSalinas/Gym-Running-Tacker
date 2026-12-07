using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Nutrition.ViewModels;

public sealed record FoodLogRow(Guid Id, string Name, string Amount, string Kcal);

public sealed record MealSection(Meal Meal, string Name, string Kcal, IReadOnlyList<FoodLogRow> Items)
{
    public bool IsEmpty => Items.Count == 0;
}

public sealed record WaterButton(string Label, double Ml);

public sealed record MacroBar(string Name, string Text, double Progress);

/// <summary>Textos compartidos del módulo de nutrición.</summary>
public static class NutritionText
{
    public static string Kcal(double kcal) => NumberText.Format(kcal, 0);

    public static string Grams(double g) => NumberText.Format(g, g < 10 ? 1 : 0) + " g";

    public static string Water(double ml, VolumeUnit unit) =>
        $"{NumberText.Format(UnitConverter.VolumeFromSi(ml, unit), unit == VolumeUnit.Ml ? 0 : 1)} {UnitConverter.Label(unit)}";

    public static string Day(DateTime day)
    {
        var today = DateTime.Today;
        if (day.Date == today) return "Hoy";
        if (day.Date == today.AddDays(-1)) return "Ayer";
        if (day.Date == today.AddDays(1)) return "Mañana";
        return day.ToString("ddd d MMM", CultureInfo.CurrentCulture);
    }

    public static double Ratio(double value, double goal) => goal <= 0 ? 0 : Math.Clamp(value / goal, 0, 1);

    public static IReadOnlyList<double> QuickWaterMl(UserProfile p) =>
        p.WaterQuickMl.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0)
            .Where(v => v > 0).Take(4).DefaultIfEmpty(250).ToList();

    public static string Source(Food f) => f.Source switch
    {
        FoodSource.Usda => "USDA FoodData Central",
        FoodSource.OpenFoodFacts => "Open Food Facts (ODbL)",
        _ => "Creado por ti",
    };
}

/// <summary>Pestaña Nutrición: diario del día por comidas, macros frente al objetivo y agua (HU-D1, D3, D4).</summary>
public partial class NutritionViewModel(INutritionRepository nutrition, ProfileService profiles) : ObservableObject
{
    private UserProfile _profile = new();

    public ObservableCollection<MealSection> Meals { get; } = [];
    public ObservableCollection<MacroBar> Macros { get; } = [];
    public ObservableCollection<WaterButton> WaterButtons { get; } = [];

    [ObservableProperty]
    public partial DateTime Day { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial string DayTitle { get; set; } = "Hoy";

    [ObservableProperty]
    public partial string KcalText { get; set; } = "";

    [ObservableProperty]
    public partial string KcalLeft { get; set; } = "";

    [ObservableProperty]
    public partial double KcalProgress { get; set; }

    [ObservableProperty]
    public partial string WaterText { get; set; } = "";

    [ObservableProperty]
    public partial double WaterProgress { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _profile = await profiles.GetAsync();
        var result = await nutrition.GetDayAsync(Day);
        if (!result.IsSuccess) { Error = result.Error; return; }
        Error = null;
        var d = result.Value!;
        DayTitle = NutritionText.Day(Day);

        var total = NutritionMath.Total(d.Logs);
        KcalText = $"{NutritionText.Kcal(total.Kcal)} / {NutritionText.Kcal(d.Goal.Kcal)} kcal";
        KcalProgress = NutritionText.Ratio(total.Kcal, d.Goal.Kcal);
        var left = d.Goal.Kcal - total.Kcal;
        KcalLeft = left >= 0 ? $"Quedan {NutritionText.Kcal(left)} kcal" : $"Te pasaste {NutritionText.Kcal(-left)} kcal";

        Macros.Clear();
        Macros.Add(Bar("Proteína", total.Protein, d.Goal.ProteinG));
        Macros.Add(Bar("Carbohidratos", total.Carbs, d.Goal.CarbsG));
        Macros.Add(Bar("Grasa", total.Fat, d.Goal.FatG));

        var water = d.Water.Sum(w => w.Ml);
        WaterText = $"{NutritionText.Water(water, _profile.WaterUnit)} / {NutritionText.Water(d.Goal.WaterMl, _profile.WaterUnit)}";
        WaterProgress = NutritionText.Ratio(water, d.Goal.WaterMl);
        WaterButtons.Clear();
        foreach (var ml in NutritionText.QuickWaterMl(_profile))
            WaterButtons.Add(new WaterButton("+" + NutritionText.Water(ml, _profile.WaterUnit), ml));

        Meals.Clear();
        foreach (var meal in NutritionMath.Meals)
        {
            var logs = d.Logs.Where(l => l.Meal == meal).ToList();
            Meals.Add(new MealSection(meal, NutritionMath.MealName(meal),
                logs.Count == 0 ? "" : $"{NutritionText.Kcal(NutritionMath.Total(logs).Kcal)} kcal",
                logs.Select(l => new FoodLogRow(l.Id, l.FoodName, $"{NumberText.Format(l.Quantity, 2)} {l.Unit}",
                    $"{NutritionText.Kcal(l.Kcal)} kcal")).ToList()));
        }
    }

    private static MacroBar Bar(string name, double value, double goal) =>
        new(name, $"{NutritionText.Grams(value)} / {NutritionText.Grams(goal)}", NutritionText.Ratio(value, goal));

    [RelayCommand]
    private async Task PreviousDayAsync() { Day = Day.AddDays(-1); await LoadAsync(); }

    [RelayCommand]
    private async Task NextDayAsync() { Day = Day.AddDays(1); await LoadAsync(); }

    [RelayCommand]
    private async Task TodayAsync() { Day = DateTime.Today; await LoadAsync(); }

    [RelayCommand]
    private Task AddFoodAsync(MealSection section) =>
        Shell.Current.GoToAsync("foodsearch", new Dictionary<string, object> { ["day"] = Day, ["meal"] = section.Meal });

    [RelayCommand]
    private Task EditLogAsync(FoodLogRow row) =>
        Shell.Current.GoToAsync("foodentry", new Dictionary<string, object> { ["logId"] = row.Id });

    [RelayCommand]
    private async Task MealMenuAsync(MealSection section)
    {
        const string yesterday = "Copiar de ayer", other = "Copiar desde otro día…";
        var choice = await Shell.Current.CurrentPage.DisplayActionSheetAsync(section.Name, "Cancelar", null, yesterday, other);
        DateTime? from = choice switch
        {
            yesterday => Day.AddDays(-1),
            other => await AskDayAsync(),
            _ => null,
        };
        if (from is not { } fromDay) return;

        var copied = await nutrition.CopyMealAsync(fromDay, section.Meal, Day, section.Meal);
        if (!copied.IsSuccess) { Error = copied.Error; return; }
        Error = copied.Value == 0 ? $"No había nada en {section.Name.ToLowerInvariant()} ese día." : null;
        await LoadAsync();
    }

    private async Task<DateTime?> AskDayAsync()
    {
        var options = Enumerable.Range(2, 6).Select(i => Day.AddDays(-i)).ToList();
        var choice = await Shell.Current.CurrentPage.DisplayActionSheetAsync("¿De qué día?", "Cancelar", null,
            options.Select(NutritionText.Day).ToArray());
        var index = options.Select(NutritionText.Day).ToList().IndexOf(choice ?? "");
        return index >= 0 ? options[index] : null;
    }

    [RelayCommand]
    private async Task AddWaterAsync(WaterButton button)
    {
        var added = await nutrition.AddWaterAsync(Day, button.Ml);
        Error = added.IsSuccess ? null : added.Error;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task CustomWaterAsync()
    {
        var unit = UnitConverter.Label(_profile.WaterUnit);
        var text = await Shell.Current.CurrentPage.DisplayPromptAsync("Agua", $"Cantidad en {unit}", "Añadir", "Cancelar",
            keyboard: Keyboard.Numeric, maxLength: 6);
        if (text is null) return;
        if (!NumberText.TryParse(text, out var v)) { Error = "Escribe un número."; return; }
        await AddWaterAsync(new WaterButton("", UnitConverter.VolumeToSi(v, _profile.WaterUnit)));
    }

    [RelayCommand]
    private async Task UndoWaterAsync()
    {
        await nutrition.UndoWaterAsync(Day);
        await LoadAsync();
    }

    [RelayCommand]
    private Task GoalsAsync() => Shell.Current.GoToAsync("nutritiongoals");
}
