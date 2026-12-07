using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Settings.ViewModels;

public partial class SettingsViewModel(
    ProfileService profiles,
    IBodyMetricRepository metrics,
    IBackupService backup,
    IFileSaver fileSaver,
    IFilePicker filePicker,
    FoodSearchSettings foodSearch,
    ExerciseMedia media,
    IClock clock) : ObservableObject
{
    private CancellationTokenSource? _mediaCts;

    public string MediaAttribution => ExerciseMedia.Attribution;

    [ObservableProperty]
    public partial string MediaStatus { get; set; } = "";

    [ObservableProperty]
    public partial bool IsDownloadingMedia { get; set; }

    [ObservableProperty]
    public partial double MediaProgress { get; set; }

    private void UpdateMediaStatus()
    {
        var (count, total, bytes) = media.Usage();
        MediaStatus = $"{count:N0} de {total:N0} descargadas · {bytes / 1048576.0:N0} MB en el teléfono";
    }

    [RelayCommand]
    private async Task DownloadMediaAsync()
    {
        if (IsDownloadingMedia) return;
        if (Connectivity.Current.ConnectionProfiles.Contains(ConnectionProfile.Cellular)
            && !Connectivity.Current.ConnectionProfiles.Contains(ConnectionProfile.WiFi)
            && !await Shell.Current.DisplayAlertAsync("Sin Wi-Fi", "Faltan hasta unos 130 MB. ¿Descargar con datos móviles?", "Descargar", "Cancelar"))
            return;

        IsDownloadingMedia = true;
        _mediaCts = new CancellationTokenSource();
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            MediaProgress = p.Total == 0 ? 0 : (double)p.Done / p.Total;
            MediaStatus = $"Descargando… {p.Done:N0} de {p.Total:N0}";
        });
        try
        {
            var failed = await media.DownloadAllAsync(progress, _mediaCts.Token);
            UpdateMediaStatus();
            if (failed > 0) MediaStatus += $" · {failed} fallaron (vuelve a intentarlo)";
        }
        catch (OperationCanceledException)
        {
            UpdateMediaStatus();
        }
        finally
        {
            IsDownloadingMedia = false;
            _mediaCts = null;
        }
    }

    [RelayCommand]
    private void CancelMedia() => _mediaCts?.Cancel();

    [RelayCommand]
    private async Task DeleteMediaAsync()
    {
        if (IsDownloadingMedia) return;
        if (!await Shell.Current.DisplayAlertAsync("Borrar animaciones",
                "Se borran las animaciones descargadas. Se volverán a descargar al ver cada ejercicio.", "Borrar", "Cancelar"))
            return;
        media.DeleteAll();
        UpdateMediaStatus();
    }

    private UserProfile _profile = new();
    private bool _loading;

    public IReadOnlyList<string> WeightUnitOptions { get; } = ["Kilogramos (kg)", "Libras (lb)"];
    public IReadOnlyList<string> HeightUnitOptions { get; } = ["Centímetros (cm)", "Pies y pulgadas (ft, in)"];
    public IReadOnlyList<string> MeasureUnitOptions { get; } = ["Centímetros (cm)", "Pulgadas (in)"];
    public IReadOnlyList<string> ThemeOptions { get; } = ["Según el sistema", "Claro", "Oscuro"];

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string UsdaKey { get; set; } = "";

    [ObservableProperty]
    public partial string UsdaStatus { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeightLabel))]
    public partial int WeightUnitIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHeightCm), nameof(IsHeightFeet))]
    public partial int HeightUnitIndex { get; set; }

    [ObservableProperty]
    public partial int MeasureUnitIndex { get; set; }

    [ObservableProperty]
    public partial int ThemeIndex { get; set; } = (int)ThemePreference.Dark;

    [ObservableProperty]
    public partial string HeightCm { get; set; } = "";

    [ObservableProperty]
    public partial string HeightFeet { get; set; } = "";

    [ObservableProperty]
    public partial string HeightInches { get; set; } = "";

    [ObservableProperty]
    public partial string Weight { get; set; } = "";

    [ObservableProperty]
    public partial string LastWeight { get; set; } = "";

    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public bool IsHeightCm => (HeightUnit)HeightUnitIndex == HeightUnit.Cm;
    public bool IsHeightFeet => !IsHeightCm;
    public string WeightLabel => $"Peso de hoy ({UnitConverter.Label((MassUnit)WeightUnitIndex)})";

    // Al cambiar de unidad se convierte el número que ya está escrito.
    partial void OnHeightUnitIndexChanged(int oldValue, int newValue)
    {
        if (_loading || ReadHeightCm((HeightUnit)oldValue) is not { } cm) return;
        ShowHeight(cm, (HeightUnit)newValue);
    }

    partial void OnWeightUnitIndexChanged(int oldValue, int newValue)
    {
        if (_loading || !NumberText.TryParse(Weight, out var w)) return;
        Weight = NumberText.Format(UnitConverter.MassFromSi(UnitConverter.MassToSi(w, (MassUnit)oldValue), (MassUnit)newValue));
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _loading = true;
        try
        {
            _profile = await profiles.GetAsync();
            Name = _profile.Name;
            WeightUnitIndex = (int)_profile.WeightUnit;
            HeightUnitIndex = (int)_profile.HeightUnit;
            MeasureUnitIndex = (int)_profile.MeasureUnit;
            ThemeIndex = (int)_profile.Theme;
            HeightCm = HeightFeet = HeightInches = "";
            if (_profile.HeightCm is { } cm) ShowHeight(cm, _profile.HeightUnit);
            Weight = "";
            UsdaKey = await foodSearch.GetUsdaKeyAsync() ?? "";
            if (!IsDownloadingMedia) UpdateMediaStatus();

            var latest = await metrics.LatestPerTypeAsync();
            LastWeight = latest.IsSuccess && latest.Value!.TryGetValue(MeasurementCatalog.WeightId, out var m)
                ? $"Último registro: {NumberText.Format(UnitConverter.MassFromSi(m.ValueSi, _profile.WeightUnit))} {UnitConverter.Label(_profile.WeightUnit)} · {m.MeasuredAt.ToLocalTime():d MMM yyyy}"
                : "Aún no has registrado tu peso.";
        }
        finally
        {
            _loading = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var heightUnit = (HeightUnit)HeightUnitIndex;
        double? heightCm = null;
        var heightTyped = IsHeightCm ? HeightCm.Trim().Length > 0 : (HeightFeet + HeightInches).Trim().Length > 0;
        if (heightTyped)
        {
            heightCm = ReadHeightCm(heightUnit);
            if (heightCm is not (>= 50 and <= 272))
            {
                Status = IsHeightCm ? "Revisa la altura: entre 50 y 272 cm." : "Revisa la altura: pies entre 1 y 8, pulgadas entre 0 y 11,9.";
                return;
            }
        }

        double? weightKg = null;
        if (Weight.Trim().Length > 0)
        {
            if (!NumberText.TryParse(Weight, out var w) || UnitConverter.MassToSi(w, (MassUnit)WeightUnitIndex) is not (>= 1 and <= 500))
            {
                Status = "Revisa el peso: escribe un número, por ejemplo 62,5.";
                return;
            }
            weightKg = UnitConverter.MassToSi(w, (MassUnit)WeightUnitIndex);
        }

        _profile.Name = Name.Trim();
        _profile.HeightCm = heightCm;
        _profile.WeightUnit = (MassUnit)WeightUnitIndex;
        _profile.HeightUnit = heightUnit;
        _profile.MeasureUnit = (LengthUnit)MeasureUnitIndex;
        _profile.Theme = (ThemePreference)ThemeIndex;

        var saved = await profiles.SaveAsync(_profile);
        if (!saved.IsSuccess) { Status = $"No se pudo guardar: {saved.Error}"; return; }
        ThemeService.Apply(_profile.Theme);

        if (weightKg is { } kg)
        {
            var logged = await metrics.SaveAsync(new BodyMetric
            {
                MeasurementTypeId = MeasurementCatalog.WeightId,
                MeasuredAt = clock.UtcNow,
                ValueSi = kg,
            });
            if (!logged.IsSuccess) { Status = $"Perfil guardado, pero el peso no: {logged.Error}"; return; }
        }

        await LoadAsync();
        Status = weightKg is null ? "Perfil guardado." : "Perfil y peso guardados.";
    }

    [RelayCommand]
    private async Task SaveUsdaKeyAsync()
    {
        await foodSearch.SetUsdaKeyAsync(UsdaKey);
        UsdaStatus = string.IsNullOrWhiteSpace(UsdaKey) ? "Sin clave propia: se usa la de demostración (pocas búsquedas por hora)." : "Clave guardada.";
    }

    [RelayCommand]
    private Task OpenLicensesAsync() => Shell.Current.GoToAsync("licenses");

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
            if (result.IsSuccess) await LoadAsync();
            Status = result.IsSuccess ? $"Importados {result.Value} registros." : result.Error!;
        });
    }

    private double? ReadHeightCm(HeightUnit unit)
    {
        if (unit == HeightUnit.Cm)
            return NumberText.TryParse(HeightCm, out var cm) ? cm : null;

        var hasFeet = NumberText.TryParse(HeightFeet, out var feet);
        var hasInches = NumberText.TryParse(HeightInches, out var inches);
        if (!hasFeet && !hasInches) return null;
        if (!hasInches) inches = 0;
        if (!hasFeet) feet = 0;
        if (feet != Math.Floor(feet) || feet is < 0 or > 8 || inches is < 0 or >= 12) return null;
        return UnitConverter.FeetInchesToCm((int)feet, inches);
    }

    private void ShowHeight(double cm, HeightUnit unit)
    {
        if (unit == HeightUnit.Cm)
        {
            HeightCm = NumberText.Format(cm);
            return;
        }
        var (feet, inches) = UnitConverter.CmToFeetInches(cm);
        HeightFeet = feet.ToString();
        HeightInches = NumberText.Format(inches);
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
}
