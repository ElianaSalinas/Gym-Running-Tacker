using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;

namespace GymTracker.App.Features.Nutrition.ViewModels;

/// <summary>
/// Crear un alimento propio (HU-D2) o corregir la copia local de uno de internet.
/// Kcal y macros obligatorios; fibra, azúcar y sodio opcionales; una porción opcional.
/// </summary>
public partial class FoodEditViewModel(INutritionRepository nutrition) : ObservableObject, IQueryAttributable
{
    private Food _food = new();
    private FoodServing? _serving;
    private Guid? _id;
    private DateTime? _day;
    private Meal _meal;
    private bool _loaded;

    public IReadOnlyList<string> BasisOptions { get; } = ["Por 100 g (sólido)", "Por 100 ml (líquido)"];

    [ObservableProperty]
    public partial string Title { get; set; } = "Nuevo alimento";

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Brand { get; set; } = "";
    [ObservableProperty] public partial int BasisIndex { get; set; }
    [ObservableProperty] public partial string Kcal { get; set; } = "";
    [ObservableProperty] public partial string Protein { get; set; } = "";
    [ObservableProperty] public partial string Carbs { get; set; } = "";
    [ObservableProperty] public partial string Fat { get; set; } = "";
    [ObservableProperty] public partial string Fiber { get; set; } = "";
    [ObservableProperty] public partial string Sugar { get; set; } = "";
    [ObservableProperty] public partial string Sodium { get; set; } = "";
    [ObservableProperty] public partial string ServingLabel { get; set; } = "";
    [ObservableProperty] public partial string ServingGrams { get; set; } = "";
    [ObservableProperty] public partial string SourceText { get; set; } = "";
    [ObservableProperty] public partial bool IsExisting { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }

    public string Unit => BasisIndex == 1 ? "ml" : "g";

    partial void OnBasisIndexChanged(int value) => OnPropertyChanged(nameof(Unit));

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var i) && i is Guid id) _id = id;
        if (query.TryGetValue("day", out var d) && d is DateTime day) _day = day;
        if (query.TryGetValue("meal", out var m) && m is Meal meal) _meal = meal;
        if (query.TryGetValue("name", out var n) && n is string name && !_loaded) Name = name;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;
        if (_id is not { } id) return;

        var food = await nutrition.GetFoodAsync(id);
        if (!food.IsSuccess) { Error = food.Error; return; }
        _food = food.Value!;
        IsExisting = true;
        Title = "Editar alimento";
        Name = _food.Name;
        Brand = _food.Brand;
        BasisIndex = _food.IsLiquid ? 1 : 0;
        Kcal = Num(_food.Kcal100);
        Protein = Num(_food.Protein100);
        Carbs = Num(_food.Carbs100);
        Fat = Num(_food.Fat100);
        Fiber = Num(_food.Fiber100);
        Sugar = Num(_food.Sugar100);
        Sodium = Num(_food.SodiumMg100);
        SourceText = $"Fuente: {NutritionText.Source(_food)}. Los cambios solo afectan a lo que registres desde ahora.";

        _serving = (await nutrition.ServingsAsync(id)).Value?.FirstOrDefault();
        if (_serving is not null)
        {
            ServingLabel = _serving.Label;
            ServingGrams = Num(_serving.Grams);
        }
    }

    private static string Num(double? v) => v is { } x ? NumberText.Format(x, 2) : "";

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!Required(Kcal, out var kcal) || !Required(Protein, out var p) || !Required(Carbs, out var c) || !Required(Fat, out var f))
        {
            Error = "Kcal, proteína, carbohidratos y grasa son obligatorios (pon 0 si no tiene).";
            return;
        }
        if (!Optional(Fiber, out var fiber) || !Optional(Sugar, out var sugar) || !Optional(Sodium, out var sodium))
        {
            Error = "Fibra, azúcar y sodio deben ser números o quedar vacíos.";
            return;
        }

        _food.Name = Name.Trim();
        _food.Brand = Brand.Trim();
        _food.IsLiquid = BasisIndex == 1;
        (_food.Kcal100, _food.Protein100, _food.Carbs100, _food.Fat100) = (kcal, p, c, f);
        (_food.Fiber100, _food.Sugar100, _food.SodiumMg100) = (fiber, sugar, sodium);
        if (NutritionMath.Validate(_food) is { } invalid) { Error = invalid; return; }

        var servings = new List<FoodServing>();
        if (ServingLabel.Trim().Length > 0 || ServingGrams.Trim().Length > 0)
        {
            if (ServingLabel.Trim().Length == 0 || !NumberText.TryParse(ServingGrams, out var grams) || grams is <= 0 or > 5000)
            {
                Error = $"Para la porción escribe un nombre (p. ej. «unidad») y cuántos {Unit} son.";
                return;
            }
            _serving ??= new FoodServing();
            _serving.Label = ServingLabel.Trim();
            _serving.Grams = grams;
            servings.Add(_serving);
        }

        var saved = await nutrition.SaveFoodAsync(_food, servings);
        if (!saved.IsSuccess) { Error = saved.Error; return; }

        if (!IsExisting && _day is { } day)
            await Shell.Current.GoToAsync("../foodentry", new Dictionary<string, object>
            {
                ["foodId"] = saved.Value!.Id, ["day"] = day, ["meal"] = _meal,
            });
        else
            await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!IsExisting) return;
        if (!await Shell.Current.DisplayAlertAsync("Borrar alimento",
                $"¿Borrar «{_food.Name}»? Lo ya registrado en el diario se mantiene. Queda 30 días en la papelera.", "Borrar", "Cancelar"))
            return;
        await nutrition.DeleteFoodAsync(_food.Id);
        await Shell.Current.GoToAsync("//nutrition");
    }

    private static bool Required(string text, out double value) => NumberText.TryParse(text, out value);

    private static bool Optional(string text, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!NumberText.TryParse(text, out var v)) return false;
        value = v;
        return true;
    }
}
