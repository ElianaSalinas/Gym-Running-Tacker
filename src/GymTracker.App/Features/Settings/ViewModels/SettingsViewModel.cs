using System.Globalization;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Settings.ViewModels;

public partial class SettingsViewModel(
    IRepository<UserProfile> profiles,
    IBackupService backup,
    IFileSaver fileSaver,
    IFilePicker filePicker,
    IClock clock) : ObservableObject
{
    private UserProfile _profile = new();

    public IReadOnlyList<string> UnitOptions { get; } = ["Métrico (kg, cm)", "Imperial (lb, in)"];
    public IReadOnlyList<string> ThemeOptions { get; } = ["Según el sistema", "Claro", "Oscuro"];

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Height { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeightLabel))]
    public partial int UnitIndex { get; set; }

    [ObservableProperty]
    public partial int ThemeIndex { get; set; } = (int)ThemePreference.Dark;

    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public string HeightLabel => $"Altura ({UnitConverter.LengthUnit((UnitSystem)UnitIndex)})";

    // Al cambiar de unidad, convierte el número que ya está escrito.
    partial void OnUnitIndexChanged(int oldValue, int newValue)
    {
        if (!TryParse(Height, out var value)) return;
        var cm = UnitConverter.LengthToSi(value, (UnitSystem)oldValue);
        Height = FormatNumber(UnitConverter.LengthFromSi(cm, (UnitSystem)newValue));
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var result = await profiles.ListAsync();
        if (!result.IsSuccess) { Status = result.Error!; return; }

        _profile = result.Value!.FirstOrDefault() ?? new UserProfile();
        Name = _profile.Name;
        // Primero la unidad (sin convertir), luego la altura en esa unidad.
        Height = "";
        UnitIndex = (int)_profile.UnitSystem;
        ThemeIndex = (int)_profile.Theme;
        Height = _profile.HeightCm is { } cm
            ? FormatNumber(UnitConverter.LengthFromSi(cm, _profile.UnitSystem))
            : "";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        double? heightCm = null;
        if (!string.IsNullOrWhiteSpace(Height))
        {
            if (!TryParse(Height, out var h) || h <= 0)
            {
                Status = "La altura debe ser un número mayor que cero.";
                return;
            }
            heightCm = UnitConverter.LengthToSi(h, (UnitSystem)UnitIndex);
        }

        _profile.Name = Name.Trim();
        _profile.HeightCm = heightCm;
        _profile.UnitSystem = (UnitSystem)UnitIndex;
        _profile.Theme = (ThemePreference)ThemeIndex;

        var result = await profiles.SaveAsync(_profile);
        Status = result.IsSuccess ? "Perfil guardado." : $"No se pudo guardar: {result.Error}";
        if (result.IsSuccess) ThemeService.Apply(_profile.Theme);
    }

    [RelayCommand]
    private Task ExportJsonAsync() => ExportAsync("json", backup.ExportJsonAsync);

    [RelayCommand]
    private Task ExportCsvAsync() => ExportAsync("zip", backup.ExportCsvZipAsync);

    [RelayCommand]
    private async Task ImportJsonAsync()
    {
        var confirmed = await Shell.Current.DisplayAlertAsync(
            "Importar copia",
            "Los datos de la copia se agregarán a los de este teléfono. Si un registro existe en ambos, gana el de la copia. ¿Continuar?",
            "Importar", "Cancelar");
        if (!confirmed) return;

        var file = await filePicker.PickAsync(new PickOptions { PickerTitle = "Elige la copia (.json)" });
        if (file is null) return;

        await Busy(async () =>
        {
            await using var stream = await file.OpenReadAsync();
            var result = await backup.ImportJsonAsync(stream);
            Status = result.IsSuccess ? $"Importados {result.Value} registros." : result.Error!;
            if (result.IsSuccess) await LoadAsync();
        });
    }

    private Task ExportAsync(string extension, Func<Stream, Task<Core.Common.Result>> write) => Busy(async () =>
    {
        using var buffer = new MemoryStream();
        var result = await write(buffer);
        if (!result.IsSuccess) { Status = result.Error!; return; }

        buffer.Position = 0;
        var fileName = $"gym-running-tracker-{clock.UtcNow.ToLocalTime():yyyyMMdd-HHmm}.{extension}";
        var saved = await fileSaver.SaveAsync(fileName, buffer);
        Status = saved.IsSuccessful
            ? $"Copia guardada en {saved.FilePath}"
            : $"No se guardó la copia: {saved.Exception?.Message ?? "cancelado"}";
    });

    private async Task Busy(Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await action(); }
        catch (Exception ex) { Status = ex.Message; }
        finally { IsBusy = false; }
    }

    private static bool TryParse(string text, out double value) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string FormatNumber(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.CurrentCulture);
}
