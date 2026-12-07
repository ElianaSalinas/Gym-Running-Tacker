using CommunityToolkit.Maui.Alerts;
using GymTracker.App.Features.Nutrition.ViewModels;
using GymTracker.App.Services;
using GymTracker.Core.Nutrition;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;

namespace GymTracker.App.Features.Register;

/// <summary>
/// Pestaña central "+ Registrar": al tocarla abre un menú con lo que se puede registrar
/// y lleva a esa pantalla. Si se cancela, vuelve a la pestaña anterior.
/// Los módulos siguientes añaden opciones (comida, agua, entreno).
/// </summary>
public sealed class RegisterPage : ContentPage
{
    private readonly IRepository<MeasurementType> _types;
    private readonly SessionLauncher _launcher;
    private readonly INutritionRepository _nutrition;
    private readonly ProfileService _profiles;
    private bool _open;

    public RegisterPage(IRepository<MeasurementType> types, SessionLauncher launcher, INutritionRepository nutrition, ProfileService profiles)
    {
        _types = types;
        _launcher = launcher;
        _nutrition = nutrition;
        _profiles = profiles;
        Title = "Registrar";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_open) return;
        _open = true;
        try
        {
            var choice = await DisplayActionSheetAsync("¿Qué quieres registrar?", "Cancelar", null, "Comida", "Agua", "Entreno", "Carrera", "Caminadora", "Peso", "Medida corporal", "Pasos");
            if (choice == "Carrera")
            {
                await Shell.Current.GoToAsync("//workout/run");
                return;
            }
            if (choice == "Caminadora")
            {
                await Shell.Current.GoToAsync("//workout/run/runtreadmill");
                return;
            }
            if (choice == "Pasos")
            {
                await Shell.Current.GoToAsync("//home/activity");
                return;
            }
            if (choice == "Comida")
            {
                await Shell.Current.GoToAsync("//nutrition/foodsearch", new Dictionary<string, object>
                {
                    ["day"] = DateTime.Today, ["meal"] = NutritionMath.MealForTime(DateTime.Now.TimeOfDay),
                });
                return;
            }
            if (choice == "Agua")
            {
                await LogWaterAsync();
                await Shell.Current.GoToAsync(AppShell.LastTabRoute);
                return;
            }
            if (choice == "Entreno")
            {
                if (!await _launcher.PickAndStartAsync("//workout/"))
                    await Shell.Current.GoToAsync(AppShell.LastTabRoute);
                return;
            }
            Guid? typeId = choice switch
            {
                "Peso" => MeasurementCatalog.WeightId,
                "Medida corporal" => await PickMeasurementAsync(),
                _ => null,
            };

            if (typeId is { } id)
                await Shell.Current.GoToAsync("//progress/logmetric", new Dictionary<string, object> { ["typeId"] = id });
            else
                await Shell.Current.GoToAsync(AppShell.LastTabRoute);
        }
        finally
        {
            _open = false;
        }
    }

    /// <summary>Agua en 2 toques: elegir la cantidad y listo (HU-D4).</summary>
    private async Task LogWaterAsync()
    {
        var profile = await _profiles.GetAsync();
        var amounts = NutritionText.QuickWaterMl(profile);
        var labels = amounts.Select(ml => "+" + NutritionText.Water(ml, profile.WaterUnit)).ToArray();
        var choice = await DisplayActionSheetAsync("Agua", "Cancelar", null, labels);
        var index = Array.IndexOf(labels, choice);
        if (index < 0) return;

        var added = await _nutrition.AddWaterAsync(DateTime.Today, amounts[index]);
        var day = await _nutrition.GetDayAsync(DateTime.Today);
        var total = day.Value?.Water.Sum(w => w.Ml) ?? 0;
        var goal = day.Value?.Goal.WaterMl ?? 0;
        var text = added.IsSuccess
            ? $"Agua: {NutritionText.Water(total, profile.WaterUnit)} de {NutritionText.Water(goal, profile.WaterUnit)}"
            : added.Error!;
        await Toast.Make(text).Show();
    }

    private async Task<Guid?> PickMeasurementAsync()
    {
        var list = await _types.ListAsync();
        if (!list.IsSuccess) return null;
        var options = list.Value!.Where(t => t.Id != MeasurementCatalog.WeightId)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Name).ToList();
        var name = await DisplayActionSheetAsync("Medida", "Cancelar", null, options.Select(o => o.Name).ToArray());
        return options.FirstOrDefault(o => o.Name == name)?.Id;
    }
}
