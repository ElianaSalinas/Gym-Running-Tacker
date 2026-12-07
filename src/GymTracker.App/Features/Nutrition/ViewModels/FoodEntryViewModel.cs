using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;

namespace GymTracker.App.Features.Nutrition.ViewModels;

/// <summary>Cantidad y unidad de un alimento en una comida; nueva línea o edición de una existente (RF-05).</summary>
public partial class FoodEntryViewModel(INutritionRepository nutrition) : ObservableObject, IQueryAttributable
{
    private Guid? _foodId;
    private Guid? _logId;
    private FoodLog? _log;
    private Food? _food;
    private DateTime _day = DateTime.Today;
    private List<FoodUnit> _units = [];
    private bool _loaded;

    public ObservableCollection<string> UnitOptions { get; } = [];
    public IReadOnlyList<string> MealOptions { get; } = NutritionMath.Meals.Select(NutritionMath.MealName).ToList();

    [ObservableProperty]
    public partial string FoodName { get; set; } = "";

    [ObservableProperty]
    public partial string Details { get; set; } = "";

    [ObservableProperty]
    public partial string Quantity { get; set; } = "";

    [ObservableProperty]
    public partial int UnitIndex { get; set; }

    [ObservableProperty]
    public partial int MealIndex { get; set; }

    [ObservableProperty]
    public partial string Preview { get; set; } = "";

    [ObservableProperty]
    public partial string MacroPreview { get; set; } = "";

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEdit { get; set; }

    [ObservableProperty]
    public partial bool CanEditFood { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("foodId", out var f) && f is Guid food) _foodId = food;
        if (query.TryGetValue("logId", out var l) && l is Guid log) _logId = log;
        if (query.TryGetValue("day", out var d) && d is DateTime day) _day = day;
        if (query.TryGetValue("meal", out var m) && m is Meal meal) MealIndex = NutritionMath.Meals.ToList().IndexOf(meal);
        _loaded = false;
    }

    partial void OnQuantityChanged(string value) => UpdatePreview();

    partial void OnUnitIndexChanged(int value) => UpdatePreview();

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_logId is { } logId)
        {
            var found = await nutrition.GetLogAsync(logId);
            if (!found.IsSuccess) { Error = found.Error; return; }
            _log = found.Value!;
            _day = _log.Day;
            _foodId = _log.FoodId;
            IsEdit = true;
        }

        _food = null;
        if (_foodId is { } id && (await nutrition.GetFoodAsync(id)).Value is { IsDeleted: false } stored)
            _food = stored;
        CanEditFood = _food is not null;
        if (_food is null && _log is not null)
        {
            // El alimento se borró: se reconstruye por 100 g desde la copia guardada en la línea.
            var k = 100 / _log.Grams;
            _food = new Food
            {
                Name = _log.FoodName, Kcal100 = _log.Kcal * k, Protein100 = _log.Protein * k, Carbs100 = _log.Carbs * k,
                Fat100 = _log.Fat * k, Fiber100 = _log.Fiber * k, Sugar100 = _log.Sugar * k, SodiumMg100 = _log.SodiumMg * k,
            };
        }
        if (_food is null) { Error = "El alimento no existe."; return; }

        var servings = CanEditFood ? (await nutrition.ServingsAsync(_food.Id)).Value ?? [] : [];
        _units = NutritionMath.UnitsFor(_food, servings).ToList();
        var keep = UnitIndex;
        UnitOptions.Clear();
        foreach (var u in _units) UnitOptions.Add(u.Label);

        FoodName = string.IsNullOrWhiteSpace(_food.Brand) ? _food.Name : $"{_food.Name} · {_food.Brand}";
        var basis = _food.IsLiquid ? "100 ml" : "100 g";
        Details = $"Por {basis}: {NutritionText.Kcal(_food.Kcal100)} kcal · P {NutritionText.Grams(_food.Protein100)} · " +
                  $"C {NutritionText.Grams(_food.Carbs100)} · G {NutritionText.Grams(_food.Fat100)}\nFuente: {NutritionText.Source(_food)}";

        if (!_loaded)
        {
            _loaded = true;
            if (_log is not null)
            {
                MealIndex = NutritionMath.Meals.ToList().IndexOf(_log.Meal);
                var unit = _units.FindIndex(u => u.Label == _log.Unit);
                UnitIndex = unit >= 0 ? unit : 0;
                Quantity = NumberText.Format(unit >= 0 ? _log.Quantity : _log.Grams, 2);
            }
            else
            {
                // Por defecto: la porción guardada si la hay; si no, 100 g/ml.
                var serving = _units.FindIndex(u => u.Label.StartsWith("porción") || u.Label.StartsWith("unidad"));
                UnitIndex = serving >= 0 ? serving : 0;
                Quantity = serving >= 0 ? "1" : "100";
            }
        }
        else
        {
            UnitIndex = Math.Clamp(keep, 0, _units.Count - 1);
        }
        UpdatePreview();
    }

    private FoodUnit? CurrentUnit => UnitIndex >= 0 && UnitIndex < _units.Count ? _units[UnitIndex] : null;

    private void UpdatePreview()
    {
        if (_food is null || CurrentUnit is not { } unit) return;
        if (!NumberText.TryParse(Quantity, out var q) || q <= 0) { Preview = "—"; MacroPreview = ""; return; }
        var grams = q * unit.Grams;
        var m = NutritionMath.Scale(_food, grams);
        Preview = $"{NutritionText.Kcal(m.Kcal)} kcal";
        MacroPreview = $"Proteína {NutritionText.Grams(m.Protein)} · Carbohidratos {NutritionText.Grams(m.Carbs)} · Grasa {NutritionText.Grams(m.Fat)}" +
                       $" · {NumberText.Format(grams, 0)} {(_food.IsLiquid ? "ml" : "g")}";
        Note = unit.Approximate ? "Medida casera aproximada. Si sabes cuánto pesa, añade una porción al alimento." : "";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_food is null || CurrentUnit is not { } unit) return;
        if (!NumberText.TryParse(Quantity, out var q) || q <= 0) { Error = "Escribe una cantidad mayor que 0."; return; }

        var log = _log ?? new FoodLog { Day = _day };
        log.Meal = NutritionMath.Meals[Math.Clamp(MealIndex, 0, 3)];
        NutritionMath.Fill(log, _food, q, unit);
        if (!CanEditFood && _log is not null) log.FoodId = _log.FoodId;
        var saved = await nutrition.SaveLogAsync(log);
        if (!saved.IsSuccess) { Error = saved.Error; return; }
        await Shell.Current.GoToAsync("//nutrition");
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_log is null) return;
        if (!await Shell.Current.DisplayAlertAsync("Quitar del diario", $"¿Quitar «{_log.FoodName}»?", "Quitar", "Cancelar")) return;
        await nutrition.DeleteLogAsync(_log.Id);
        await Shell.Current.GoToAsync("//nutrition");
    }

    [RelayCommand]
    private Task EditFoodAsync() => _food is null
        ? Task.CompletedTask
        : Shell.Current.GoToAsync("foodedit", new Dictionary<string, object> { ["id"] = _food.Id });
}
