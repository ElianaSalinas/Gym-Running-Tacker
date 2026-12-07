using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;

namespace GymTracker.App.Features.Nutrition.ViewModels;

public sealed record FoodResultRow(string Title, string Subtitle, string Tag, Food Food, IReadOnlyList<FoodServing>? RemoteServings);

/// <summary>
/// Buscar un alimento (HU-D1): primero en local mientras se escribe; en USDA y Open Food Facts solo al pulsar
/// "Buscar en internet" (sus límites no permiten buscar por cada tecla). El elegido se guarda en local.
/// </summary>
public partial class FoodSearchViewModel(
    INutritionRepository nutrition,
    IEnumerable<IRemoteFoodSource> remotes) : ObservableObject, IQueryAttributable
{
    private DateTime _day = DateTime.Today;
    private Meal _meal = NutritionMath.MealForTime(DateTime.Now.TimeOfDay);
    private CancellationTokenSource? _debounce;

    public ObservableCollection<FoodResultRow> Results { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "Añadir comida";

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    public partial string Header { get; set; } = "";

    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchOnlineCommand))]
    public partial bool IsBusy { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("day", out var d) && d is DateTime day) _day = day;
        if (query.TryGetValue("meal", out var m) && m is Meal meal) _meal = meal;
        Title = $"Añadir a {NutritionMath.MealName(_meal).ToLowerInvariant()}";
    }

    partial void OnQueryChanged(string value) => _ = DebouncedLocalAsync();

    private async Task DebouncedLocalAsync()
    {
        _debounce?.Cancel();
        var cts = _debounce = new CancellationTokenSource();
        try { await Task.Delay(250, cts.Token); }
        catch (TaskCanceledException) { return; }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var text = Query.Trim();
        var hits = text.Length == 0 ? await nutrition.FrequentAsync() : await nutrition.SearchLocalAsync(text);
        if (!hits.IsSuccess) { Status = hits.Error!; return; }

        Results.Clear();
        foreach (var h in hits.Value!)
            Results.Add(Row(h.Food, null, h.TimesLogged > 0 ? $"usado {h.TimesLogged} {(h.TimesLogged == 1 ? "vez" : "veces")}" : "guardado"));
        Header = text.Length == 0
            ? Results.Count == 0 ? "Escribe para buscar. Aún no tienes alimentos frecuentes." : "Frecuentes"
            : Results.Count == 0 ? "Nada guardado con ese nombre. Prueba «Buscar en internet» o crea el alimento." : "Guardados en el teléfono";
        Status = "";
    }

    private bool CanSearchOnline() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanSearchOnline))]
    private async Task SearchOnlineAsync()
    {
        var text = Query.Trim();
        if (text.Length < 2) { Status = "Escribe al menos 2 letras."; return; }
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet) { Status = "Sin conexión a internet."; return; }

        IsBusy = true;
        Status = "Buscando en USDA y Open Food Facts…";
        try
        {
            var tasks = remotes.Select(async r => (r.Name, Result: await r.SearchAsync(text))).ToList();
            var errors = new List<string>();
            var found = 0;
            foreach (var (name, result) in await Task.WhenAll(tasks))
            {
                if (!result.IsSuccess) { errors.Add(result.Error!); continue; }
                foreach (var item in result.Value!)
                {
                    Results.Add(Row(item.Food, item.Servings, name));
                    found++;
                }
            }
            Header = found > 0 ? "Resultados (los de USDA están en inglés)" : Header;
            Status = (found == 0 ? "No se encontró nada en internet. " : "") + string.Join(" ", errors);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static FoodResultRow Row(Food f, IReadOnlyList<FoodServing>? servings, string tag)
    {
        var basis = f.IsLiquid ? "100 ml" : "100 g";
        var brand = string.IsNullOrWhiteSpace(f.Brand) ? "" : f.Brand + " · ";
        return new FoodResultRow(f.Name,
            $"{brand}{NutritionText.Kcal(f.Kcal100)} kcal · P {NutritionText.Grams(f.Protein100)} · C {NutritionText.Grams(f.Carbs100)} · G {NutritionText.Grams(f.Fat100)} por {basis}",
            tag, f, servings);
    }

    [RelayCommand]
    private async Task SelectAsync(FoodResultRow row)
    {
        var food = row.Food;
        if (row.RemoteServings is not null)
        {
            var saved = await nutrition.SaveFoodAsync(food, row.RemoteServings);
            if (!saved.IsSuccess) { Status = saved.Error!; return; }
            food = saved.Value!;
        }
        await Shell.Current.GoToAsync("foodentry", new Dictionary<string, object>
        {
            ["foodId"] = food.Id, ["day"] = _day, ["meal"] = _meal,
        });
    }

    [RelayCommand]
    private Task NewFoodAsync() =>
        Shell.Current.GoToAsync("foodedit", new Dictionary<string, object> { ["day"] = _day, ["meal"] = _meal, ["name"] = Query.Trim() });
}
