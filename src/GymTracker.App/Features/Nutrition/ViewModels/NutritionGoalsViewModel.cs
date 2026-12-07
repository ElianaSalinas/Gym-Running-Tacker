using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Nutrition.ViewModels;

/// <summary>
/// Objetivos diarios de kcal, macros y agua (RF-07), con sugerencia por Mifflin-St Jeor.
/// Guardar crea una versión desde hoy; los días anteriores conservan su objetivo.
/// </summary>
public partial class NutritionGoalsViewModel(
    INutritionRepository nutrition,
    ProfileService profiles,
    IBodyMetricRepository metrics) : ObservableObject
{
    private UserProfile _profile = new();
    private VolumeUnit _shownUnit;
    private bool _loading;

    public IReadOnlyList<string> WaterUnitOptions { get; } = ["Mililitros (ml)", "Onzas líquidas (fl oz)"];
    public IReadOnlyList<string> SexOptions { get; } = ["Prefiero no decirlo", "Mujer", "Hombre"];
    public IReadOnlyList<string> ActivityOptions { get; } =
        ["Sedentaria (poco o nada de ejercicio)", "Ligera (1–3 días/semana)", "Moderada (3–5 días/semana)", "Alta (6–7 días/semana)", "Muy alta (2 veces al día)"];

    [ObservableProperty] public partial string Kcal { get; set; } = "";
    [ObservableProperty] public partial string Protein { get; set; } = "";
    [ObservableProperty] public partial string Carbs { get; set; } = "";
    [ObservableProperty] public partial string Fat { get; set; } = "";
    [ObservableProperty] public partial string Water { get; set; } = "";
    [ObservableProperty] public partial int WaterUnitIndex { get; set; }
    [ObservableProperty] public partial string QuickWater { get; set; } = "";
    [ObservableProperty] public partial string WaterUnitLabel { get; set; } = "ml";
    [ObservableProperty] public partial string MacroCheck { get; set; } = "";
    [ObservableProperty] public partial int SexIndex { get; set; }
    [ObservableProperty] public partial DateTime BirthDate { get; set; } = new(1995, 1, 1);
    [ObservableProperty] public partial int ActivityIndex { get; set; } = 2;
    [ObservableProperty] public partial string SuggestionInfo { get; set; } = "";
    [ObservableProperty] public partial string? Status { get; set; }

    partial void OnKcalChanged(string value) => Check();
    partial void OnProteinChanged(string value) => Check();
    partial void OnCarbsChanged(string value) => Check();
    partial void OnFatChanged(string value) => Check();

    partial void OnWaterUnitIndexChanged(int value)
    {
        if (_loading) return;
        // Convierte lo escrito a la nueva unidad.
        var newUnit = (VolumeUnit)value;
        Water = Convert(Water, _shownUnit, newUnit);
        QuickWater = string.Join(", ", QuickWater.Split(',').Select(s => Convert(s, _shownUnit, newUnit)).Where(s => s.Length > 0));
        _shownUnit = newUnit;
        WaterUnitLabel = UnitConverter.Label(newUnit);
    }

    private static string Convert(string text, VolumeUnit from, VolumeUnit to) =>
        NumberText.TryParse(text, out var v)
            ? NumberText.Format(UnitConverter.VolumeFromSi(UnitConverter.VolumeToSi(v, from), to), to == VolumeUnit.Ml ? 0 : 1)
            : "";

    [RelayCommand]
    private async Task LoadAsync()
    {
        _loading = true;
        try
        {
            _profile = await profiles.GetAsync();
            var goal = (await nutrition.CurrentGoalAsync(DateTime.Today)).Value ?? new NutritionGoal();
            _shownUnit = _profile.WaterUnit;
            WaterUnitIndex = (int)_shownUnit;
            WaterUnitLabel = UnitConverter.Label(_shownUnit);
            Kcal = NumberText.Format(goal.Kcal, 0);
            Protein = NumberText.Format(goal.ProteinG, 0);
            Carbs = NumberText.Format(goal.CarbsG, 0);
            Fat = NumberText.Format(goal.FatG, 0);
            Water = NumberText.Format(UnitConverter.VolumeFromSi(goal.WaterMl, _shownUnit), _shownUnit == VolumeUnit.Ml ? 0 : 1);
            QuickWater = string.Join(", ", NutritionText.QuickWaterMl(_profile)
                .Select(ml => NumberText.Format(UnitConverter.VolumeFromSi(ml, _shownUnit), _shownUnit == VolumeUnit.Ml ? 0 : 1)));
            SexIndex = (int)_profile.Sex;
            if (_profile.BirthDate is { } b) BirthDate = b;
        }
        finally
        {
            _loading = false;
        }
        Check();
    }

    private void Check()
    {
        if (!NumberText.TryParse(Kcal, out var kcal) || !NumberText.TryParse(Protein, out var p)
            || !NumberText.TryParse(Carbs, out var c) || !NumberText.TryParse(Fat, out var f))
        {
            MacroCheck = "";
            return;
        }
        var fromMacros = p * 4 + c * 4 + f * 9;
        MacroCheck = $"Los macros suman {NumberText.Format(fromMacros, 0)} kcal " +
                     $"(proteína {Pct(p * 4)} · carbohidratos {Pct(c * 4)} · grasa {Pct(f * 9)})" +
                     (Math.Abs(fromMacros - kcal) > kcal * 0.05 ? $". No cuadra con {NumberText.Format(kcal, 0)} kcal." : ".");

        string Pct(double part) => fromMacros <= 0 ? "0 %" : $"{Math.Round(part / fromMacros * 100)} %";
    }

    [RelayCommand]
    private async Task SuggestAsync()
    {
        var latest = await metrics.LatestPerTypeAsync();
        double? weight = latest.IsSuccess && latest.Value!.TryGetValue(MeasurementCatalog.WeightId, out var m) ? m.ValueSi : null;
        if (weight is null || _profile.HeightCm is null)
        {
            SuggestionInfo = "Para sugerir necesito tu altura (Ajustes) y tu peso (Progreso o Ajustes).";
            return;
        }
        var today = DateTime.Today;
        var age = today.Year - BirthDate.Year - (BirthDate.Date > today.AddYears(-(today.Year - BirthDate.Year)) ? 1 : 0);
        var tdee = NutritionMath.EstimateTdee(weight.Value, _profile.HeightCm.Value, age, (Sex)SexIndex, (ActivityLevel)ActivityIndex);
        if (tdee is null) { SuggestionInfo = "Revisa la fecha de nacimiento."; return; }

        var kcal = Math.Round(tdee.Value / 10) * 10;
        var (p, c, f) = NutritionMath.SuggestMacros(kcal, weight.Value);
        (Kcal, Protein, Carbs, Fat) = (NumberText.Format(kcal, 0), NumberText.Format(p, 0), NumberText.Format(c, 0), NumberText.Format(f, 0));
        SuggestionInfo = $"Mantenimiento estimado: {NumberText.Format(kcal, 0)} kcal/día (Mifflin-St Jeor, {age} años). " +
                         "Para bajar de peso resta 300–500 kcal; para subir, suma 200–300. Es una estimación, no consejo médico.";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!NumberText.TryParse(Kcal, out var kcal) || !NumberText.TryParse(Protein, out var p)
            || !NumberText.TryParse(Carbs, out var c) || !NumberText.TryParse(Fat, out var f)
            || !NumberText.TryParse(Water, out var water))
        {
            Status = "Revisa los números: todos los objetivos son obligatorios.";
            return;
        }
        var unit = (VolumeUnit)WaterUnitIndex;
        var quick = QuickWater.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => NumberText.TryParse(s, out var v) ? UnitConverter.VolumeToSi(v, unit) : -1).ToList();
        if (quick.Count is 0 or > 4 || quick.Any(v => v is <= 0 or > 3000))
        {
            Status = "Botones de agua: de 1 a 4 cantidades separadas por comas, p. ej. 250, 500, 750.";
            return;
        }

        var saved = await nutrition.SaveGoalAsync(new NutritionGoal
        {
            EffectiveFrom = DateTime.Today, Kcal = kcal, ProteinG = p, CarbsG = c, FatG = f,
            WaterMl = UnitConverter.VolumeToSi(water, unit),
        });
        if (!saved.IsSuccess) { Status = saved.Error; return; }

        _profile.WaterUnit = unit;
        _profile.WaterQuickMl = string.Join(",", quick.Select(v => Math.Round(v).ToString(CultureInfo.InvariantCulture)));
        _profile.Sex = (Sex)SexIndex;
        _profile.BirthDate = BirthDate.Date;
        var profile = await profiles.SaveAsync(_profile);
        if (!profile.IsSuccess) { Status = profile.Error; return; }
        await Shell.Current.GoToAsync("..");
    }
}
