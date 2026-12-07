using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Workout.ViewModels;

/// <summary>Una fila de serie. Lo que se escribe se guarda solo, medio segundo después de dejar de teclear (RNF-02).</summary>
public partial class SetRow : ObservableObject
{
    private readonly MassUnit _unit;
    private readonly Func<SetRow, Task> _save;
    private readonly bool _ready;
    private CancellationTokenSource? _debounce;

    public SetRow(SetEntry set, ExerciseGroup group, string previous, MassUnit unit, Func<SetRow, Task> save)
    {
        Set = set;
        Group = group;
        Previous = previous;
        _unit = unit;
        _save = save;
        WeightText = set.WeightKg is { } kg ? NumberText.Format(UnitConverter.MassFromSi(kg, unit), 2) : "";
        RepsText = set.Reps?.ToString() ?? "";
        Refresh();
        _ready = true;
    }

    public SetEntry Set { get; }
    public ExerciseGroup Group { get; }
    public string Previous { get; }

    [ObservableProperty]
    public partial string Label { get; set; } = "";

    [ObservableProperty]
    public partial string WeightText { get; set; }

    [ObservableProperty]
    public partial string RepsText { get; set; }

    [ObservableProperty]
    public partial bool IsDone { get; set; }

    [ObservableProperty]
    public partial string Extra { get; set; } = "";

    partial void OnWeightTextChanged(string value) => ScheduleSave();

    partial void OnRepsTextChanged(string value) => ScheduleSave();

    /// <summary>Pasa el texto a la serie. Devuelve un error si no es un número válido.</summary>
    public string? ApplyText()
    {
        if (string.IsNullOrWhiteSpace(WeightText)) Set.WeightKg = null;
        else if (NumberText.TryParse(WeightText, out var w)) Set.WeightKg = Math.Round(UnitConverter.MassToSi(w, _unit), 4);
        else return "El peso no es un número.";

        if (string.IsNullOrWhiteSpace(RepsText)) Set.Reps = null;
        else if (int.TryParse(RepsText.Trim(), out var r)) Set.Reps = r;
        else return "Las repeticiones deben ser un número entero.";
        return null;
    }

    public void Refresh()
    {
        Label = Set.Kind switch { SetKind.Warmup => "C", SetKind.Drop => "D", _ => (Set.SetIndex + 1).ToString() };
        IsDone = Set.IsDone;
        var parts = new List<string>();
        if (Set.Kind == SetKind.Warmup) parts.Add("Calentamiento");
        if (Set.Kind == SetKind.Drop) parts.Add("Drop set");
        if (Set.Rir is { } rir) parts.Add($"RIR {rir}");
        if (Set.Rpe is { } rpe) parts.Add($"RPE {NumberText.Format(rpe)}");
        if (!string.IsNullOrWhiteSpace(Set.Note)) parts.Add(Set.Note);
        Extra = string.Join(" · ", parts);
    }

    private async void ScheduleSave()
    {
        if (!_ready) return;
        _debounce?.Cancel();
        var cts = _debounce = new CancellationTokenSource();
        try { await Task.Delay(600, cts.Token); }
        catch (TaskCanceledException) { return; }
        if (ApplyText() is null) await _save(this);
    }
}

/// <summary>Un ejercicio de la sesión con sus series (grupo de la lista).</summary>
public sealed class ExerciseGroup(SessionExerciseDetail detail, string subtitle) : ObservableCollection<SetRow>
{
    public SessionExerciseDetail Detail { get; } = detail;
    public string Name => Detail.ExerciseName;
    public string Subtitle { get; } = subtitle;
}

/// <summary>
/// Entrenamiento en curso (HU-B1, B2, B3, B5). Cronómetro de la sesión, series con la marca anterior,
/// descanso con cuenta atrás que avisa aunque la pantalla esté bloqueada.
/// </summary>
public partial class ActiveSessionViewModel(
    ISessionRepository sessions,
    ProfileService profiles,
    IRestTimer restTimer,
    IClock clock) : ObservableObject, IQueryAttributable
{
    private const string Cancel = "Cancelar";
    private Guid _id;
    private WorkoutSession? _session;
    private MassUnit _unit;
    private DateTime? _restEnd;
    private IDispatcherTimer? _ticker;

    public ObservableCollection<ExerciseGroup> Groups { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "Entrenamiento";

    [ObservableProperty]
    public partial string Elapsed { get; set; } = "0:00";

    [ObservableProperty]
    public partial string Totals { get; set; } = "";

    [ObservableProperty]
    public partial string UnitLabel { get; set; } = "kg";

    [ObservableProperty]
    public partial bool IsResting { get; set; }

    [ObservableProperty]
    public partial string RestText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var profile = await profiles.GetAsync();
        _unit = profile.WeightUnit;
        UnitLabel = UnitConverter.Label(_unit);

        var result = await sessions.GetDetailAsync(_id);
        if (!result.IsSuccess) { Error = result.Error; return; }
        var detail = result.Value!;
        _session = detail.Session;
        Title = _session.Name;

        Groups.Clear();
        foreach (var x in detail.Exercises)
        {
            var subtitle = Target(x.Item) + (x.ReplacedName is null ? "" : $" · en lugar de {x.ReplacedName}");
            var group = new ExerciseGroup(x, subtitle);
            foreach (var set in x.Sets)
                group.Add(new SetRow(set, group, PreviousText(x.Previous.ElementAtOrDefault(set.SetIndex)), _unit, SaveRowAsync));
            Groups.Add(group);
        }
        IsEmpty = Groups.Count == 0;
        UpdateTotals();

        // Si la app se cerró durante un descanso, se retoma donde iba.
        _restEnd = _session.RestEndsAt is { } end && end > clock.UtcNow ? end : null;
        IsResting = _restEnd is not null;
        if (_restEnd is { } pending) await restTimer.StartAsync(pending, "Descanso");
        Tick();
    }

    public void StartTicking()
    {
        _ticker ??= Application.Current!.Dispatcher.CreateTimer();
        _ticker.Interval = TimeSpan.FromSeconds(1);
        _ticker.Tick -= OnTick;
        _ticker.Tick += OnTick;
        _ticker.Start();
    }

    public void StopTicking() => _ticker?.Stop();

    private void OnTick(object? sender, EventArgs e) => Tick();

    private void Tick()
    {
        if (_session is null) return;
        var now = clock.UtcNow;
        Elapsed = SessionCalculations.Clock(now - _session.StartedAt);
        if (_restEnd is not { } end) return;
        var left = end - now;
        if (left <= TimeSpan.Zero)
        {
            _restEnd = null;
            IsResting = false;
            _ = sessions.SetRestEndAsync(_session.Id, null);
            return;
        }
        RestText = SessionCalculations.Clock(left + TimeSpan.FromMilliseconds(999));
    }

    private async Task SaveRowAsync(SetRow row)
    {
        var saved = await sessions.SaveSetAsync(row.Set);
        Error = saved.IsSuccess ? null : saved.Error;
        UpdateTotals();
    }

    [RelayCommand]
    private async Task ToggleDoneAsync(SetRow row)
    {
        if (row.ApplyText() is { } textError) { Error = textError; return; }
        var wasDone = row.Set.IsDone;
        if (!wasDone && row.Set.WeightKg is null && row.Set.Reps is null)
        {
            Error = "Escribe el peso o las repeticiones antes de marcar la serie.";
            return;
        }

        row.Set.CompletedAt = wasDone ? null : clock.UtcNow;
        var saved = await sessions.SaveSetAsync(row.Set);
        if (!saved.IsSuccess)
        {
            row.Set.CompletedAt = wasDone ? clock.UtcNow : null;
            Error = saved.Error;
            return;
        }
        Error = null;
        row.Refresh();
        UpdateTotals();

        if (!wasDone && row.Set.RestSeconds > 0 && row.Set.Kind != SetKind.Warmup)
        {
            var next = row.Group.FirstOrDefault(r => !r.IsDone);
            var label = next is null ? $"{row.Group.Name} terminado" : $"{row.Group.Name} · serie {next.Set.SetIndex + 1}";
            await StartRestAsync(clock.UtcNow.AddSeconds(row.Set.RestSeconds), label);
        }
    }

    private async Task StartRestAsync(DateTime end, string label)
    {
        if (_session is null) return;
        _restEnd = end;
        IsResting = true;
        Tick();
        await sessions.SetRestEndAsync(_session.Id, end);
        await restTimer.StartAsync(end, label);
    }

    [RelayCommand]
    private async Task AdjustRestAsync(string seconds)
    {
        if (_restEnd is not { } end || !int.TryParse(seconds, out var delta)) return;
        var newEnd = end.AddSeconds(delta);
        if (newEnd <= clock.UtcNow) { await SkipRestAsync(); return; }
        await StartRestAsync(newEnd, "Descanso");
    }

    [RelayCommand]
    private async Task SkipRestAsync()
    {
        _restEnd = null;
        IsResting = false;
        restTimer.Cancel();
        if (_session is not null) await sessions.SetRestEndAsync(_session.Id, null);
    }

    [RelayCommand]
    private async Task SetMenuAsync(SetRow row)
    {
        var page = Shell.Current.CurrentPage;
        const string kind = "Tipo de serie", rir = "RIR (reps en reserva)", rpe = "RPE (esfuerzo 1–10)", note = "Nota", delete = "Borrar serie";
        var choice = await page.DisplayActionSheetAsync($"Serie {row.Label}", Cancel, delete, kind, rir, rpe, note);
        switch (choice)
        {
            case kind:
                var k = await page.DisplayActionSheetAsync("Tipo de serie", Cancel, null, "Efectiva", "Calentamiento", "Drop set");
                if (k is null or Cancel) return;
                row.Set.Kind = k switch { "Calentamiento" => SetKind.Warmup, "Drop set" => SetKind.Drop, _ => SetKind.Working };
                break;
            case rir:
                var r = await page.DisplayActionSheetAsync("Repeticiones en reserva", Cancel, "Quitar", "0", "1", "2", "3", "4", "5");
                if (r is null or Cancel) return;
                row.Set.Rir = r == "Quitar" ? null : int.Parse(r);
                break;
            case rpe:
                var e = await page.DisplayActionSheetAsync("Esfuerzo percibido", Cancel, "Quitar", "6", "7", "7,5", "8", "8,5", "9", "9,5", "10");
                if (e is null or Cancel) return;
                row.Set.Rpe = e == "Quitar" ? null : NumberText.TryParse(e, out var v) ? v : null;
                break;
            case note:
                var text = await page.DisplayPromptAsync("Nota de la serie", "Ej.: agarre cerrado, dolor de hombro",
                    "Guardar", Cancel, initialValue: row.Set.Note, maxLength: 120);
                if (text is null) return;
                row.Set.Note = text.Trim();
                break;
            case delete:
                await sessions.DeleteSetAsync(row.Set.Id);
                await LoadAsync();
                return;
            default:
                return;
        }
        row.ApplyText();
        await SaveRowAsync(row);
        row.Refresh();
    }

    [RelayCommand]
    private async Task AddSetAsync(ExerciseGroup group)
    {
        var added = await sessions.AddSetAsync(group.Detail.Item.Id);
        if (!added.IsSuccess) { Error = added.Error; return; }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ExerciseMenuAsync(ExerciseGroup group)
    {
        var x = group.Detail;
        var options = new List<string>();
        string? toAlternative = null, toOriginal = null;
        if (x.AlternativeExerciseId is { } alt && alt != x.Item.ExerciseId)
            options.Add(toAlternative = "Cambiar por la alternativa de la rutina");
        if (x.ReplacedName is not null)
            options.Add(toOriginal = $"Volver a {x.ReplacedName}");
        const string other = "Cambiar por otro ejercicio", info = "Ver ficha del ejercicio", remove = "Quitar del entreno";
        options.AddRange([other, info]);

        var choice = await Shell.Current.CurrentPage.DisplayActionSheetAsync(group.Name, Cancel, remove, options.ToArray());
        if (choice is null || choice == Cancel) return;
        if (choice == toAlternative)
            await Replace(x.Item.Id, x.AlternativeExerciseId!.Value);
        else if (choice == toOriginal)
            await Replace(x.Item.Id, x.Item.ReplacedExerciseId!.Value);
        else if (choice == other)
            await Shell.Current.GoToAsync("library", new Dictionary<string, object> { ["mode"] = "sessionswap", ["targetId"] = x.Item.Id });
        else if (choice == info)
            await Shell.Current.GoToAsync("exercise", new Dictionary<string, object> { ["id"] = x.Item.ExerciseId });
        else if (choice == remove)
        {
            var done = group.Count(r => r.IsDone);
            if (done > 0 && !await Shell.Current.DisplayAlertAsync("Quitar ejercicio",
                    $"Tiene {done} series hechas que también se quitarán.", "Quitar", Cancel))
                return;
            await sessions.RemoveExerciseAsync(x.Item.Id);
            await LoadAsync();
        }
    }

    private async Task Replace(Guid sessionExerciseId, Guid exerciseId)
    {
        var result = await sessions.ReplaceExerciseAsync(sessionExerciseId, exerciseId);
        if (!result.IsSuccess) { Error = result.Error; return; }
        await LoadAsync();
    }

    [RelayCommand]
    private Task AddExerciseAsync() =>
        Shell.Current.GoToAsync("library", new Dictionary<string, object> { ["mode"] = "sessionadd", ["targetId"] = _id });

    [RelayCommand]
    private async Task NotesAsync()
    {
        if (_session is null) return;
        var text = await Shell.Current.CurrentPage.DisplayPromptAsync("Notas del entrenamiento", "Cómo te sentiste, molestias, etc.",
            "Guardar", Cancel, initialValue: _session.Notes, maxLength: 500);
        if (text is null) return;
        _session.Notes = text.Trim();
        var saved = await sessions.SaveAsync(_session);
        Error = saved.IsSuccess ? null : saved.Error;
    }

    [RelayCommand]
    private async Task FinishAsync()
    {
        if (_session is null) return;
        // Guarda lo último que se haya tecleado antes de cerrar.
        foreach (var row in Groups.SelectMany(g => g))
            if (row.ApplyText() is null) await sessions.SaveSetAsync(row.Set);

        var rows = Groups.SelectMany(g => g).ToList();
        var pending = rows.Count(r => !r.IsDone);
        if (rows.All(r => !r.IsDone))
        {
            var discard = await Shell.Current.DisplayAlertAsync("Sin series hechas",
                "No has marcado ninguna serie. ¿Descartar el entrenamiento?", "Descartar", "Seguir entrenando");
            if (discard) await DiscardConfirmedAsync();
            return;
        }
        var message = pending == 0 ? "¿Terminar y guardar el entrenamiento?"
            : $"Hay {pending} series sin marcar; no se guardarán. ¿Terminar?";
        if (!await Shell.Current.DisplayAlertAsync("Terminar entrenamiento", message, "Terminar", Cancel)) return;

        var result = await sessions.FinishAsync(_session.Id, _session.Notes);
        if (!result.IsSuccess) { Error = result.Error; return; }
        restTimer.Cancel();
        var s = result.Value!;
        await Shell.Current.DisplayAlertAsync("¡Entrenamiento guardado!",
            $"{SessionCalculations.Duration(s.Duration)} · {s.SetsDone} series · {VolumeText(s.VolumeKg)} de volumen", "OK");
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task DiscardAsync()
    {
        if (await Shell.Current.DisplayAlertAsync("Descartar entrenamiento",
                "Se borra esta sesión (queda 30 días en la papelera).", "Descartar", Cancel))
            await DiscardConfirmedAsync();
    }

    private async Task DiscardConfirmedAsync()
    {
        restTimer.Cancel();
        await sessions.DiscardAsync(_id);
        await Shell.Current.GoToAsync("..");
    }

    private void UpdateTotals()
    {
        var sets = Groups.SelectMany(g => g).Select(r => r.Set).ToList();
        var done = sets.Count(s => s.IsDone);
        Totals = $"{done}/{sets.Count} series · {VolumeText(SessionCalculations.Volume(sets))}";
    }

    private string VolumeText(double kg) =>
        $"{NumberText.Format(UnitConverter.MassFromSi(kg, _unit), 0)} {UnitConverter.Label(_unit)}";

    private string PreviousText(SetEntry? previous)
    {
        if (previous is null) return "—";
        var reps = previous.Reps?.ToString() ?? "?";
        return previous.WeightKg is { } kg && kg > 0
            ? $"{NumberText.Format(UnitConverter.MassFromSi(kg, _unit), 2)} × {reps}"
            : $"{reps} rep.";
    }

    private static string Target(SessionExercise x)
    {
        var reps = x.TargetRepsMin == x.TargetRepsMax ? $"{x.TargetRepsMin}" : $"{x.TargetRepsMin}–{x.TargetRepsMax}";
        var rest = x.RestSeconds > 0 ? $" · descanso {TrainingText.Rest(x.RestSeconds)}" : "";
        return $"{x.TargetSets} × {reps}{rest}";
    }
}
