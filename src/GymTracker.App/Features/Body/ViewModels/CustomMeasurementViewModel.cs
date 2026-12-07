using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;

namespace GymTracker.App.Features.Body.ViewModels;

/// <summary>Crear una medida propia: nombre y unidad libres (HU-C3).</summary>
public partial class CustomMeasurementViewModel(IRepository<MeasurementType> types) : ObservableObject
{
    public IReadOnlyList<string> KindOptions { get; } =
        ["Longitud (cm / in)", "Peso (kg / lb)", "Porcentaje (%)", "Otra unidad"];

    private static readonly MeasurementKind[] Kinds =
        [MeasurementKind.Length, MeasurementKind.Mass, MeasurementKind.Percent, MeasurementKind.Free];

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFree))]
    public partial int KindIndex { get; set; }

    [ObservableProperty]
    public partial string UnitLabel { get; set; } = "";

    [ObservableProperty]
    public partial string Error { get; set; } = "";

    public bool IsFree => Kinds[KindIndex] == MeasurementKind.Free;

    [RelayCommand]
    private async Task SaveAsync()
    {
        var name = Name.Trim();
        if (name.Length == 0) { Error = "Ponle un nombre."; return; }
        if (IsFree && UnitLabel.Trim().Length == 0) { Error = "Escribe la unidad (por ejemplo: pasos, mmHg)."; return; }

        var existing = await types.ListAsync();
        if (existing.IsSuccess && existing.Value!.Any(t => string.Equals(t.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            Error = "Ya existe una medida con ese nombre.";
            return;
        }

        var result = await types.SaveAsync(new MeasurementType
        {
            Name = name,
            Kind = Kinds[KindIndex],
            UnitLabel = IsFree ? UnitLabel.Trim() : "",
            IsCustom = true,
            SortOrder = 1000,
        });
        if (!result.IsSuccess) { Error = result.Error!; return; }
        await Shell.Current.GoToAsync("..");
    }
}
