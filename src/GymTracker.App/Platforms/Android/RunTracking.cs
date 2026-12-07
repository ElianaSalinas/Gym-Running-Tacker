using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Hardware;
using Android.Locations;
using Android.OS;
using Android.Runtime;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;
using AndroidLocation = Android.Locations.Location;
using Application = Android.App.Application;

namespace GymTracker.App;

/// <summary>
/// Seguimiento de la carrera en Android: GPS del sistema (LocationManager, 1 lectura por segundo),
/// contador de pasos del teléfono y un servicio en primer plano de tipo "location"
/// para que Android no corte el GPS con la pantalla apagada.
/// Los puntos aceptados se guardan cada 5 s: si la app se cierra, la carrera se recupera.
/// </summary>
public sealed class AndroidRunTracker(IRunRepository runs) : IRunTracker
{
    private const int FlushSeconds = 5;

    private readonly List<GeoSample> _points = [];
    private readonly List<GeoSample> _pending = [];
    private RunAccumulator _acc = new();
    private RunSession? _run;
    private int _segment;
    private double _elapsedBefore;
    private DateTime? _spanStart;
    private long _stepsBefore;
    private float? _stepBaseline;
    private long _stepsNow;
    private double? _accuracy;
    private DateTime _lastFlush = DateTime.UtcNow;
    private IDispatcherTimer? _ticker;
    private GpsListener? _gps;
    private StepListener? _stepListener;
    private bool _flushing;

    public RunLive? Current { get; private set; }
    public event Action<RunLive>? Updated;

    private static Context Ctx => Application.Context;
    private static LocationManager Locations => (LocationManager)Ctx.GetSystemService(Context.LocationService)!;

    public async Task<string?> EnsureReadyAsync()
    {
        if (await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted
            && await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
            return "Sin permiso de ubicación no se puede seguir la ruta. Actívalo en Ajustes del teléfono > Apps > Gym Running Tracker > Permisos.";
        if (!Locations.IsProviderEnabled(LocationManager.GpsProvider))
            return "La ubicación del teléfono está apagada. Actívala en los ajustes rápidos y vuelve a intentarlo.";

        if (OperatingSystem.IsAndroidVersionAtLeast(29)
            && await Permissions.CheckStatusAsync<ActivityRecognitionPermission>() != PermissionStatus.Granted)
            await Permissions.RequestAsync<ActivityRecognitionPermission>(); // si lo niega, la carrera va sin pasos
        if (OperatingSystem.IsAndroidVersionAtLeast(33)
            && await Permissions.CheckStatusAsync<Permissions.PostNotifications>() != PermissionStatus.Granted)
            await Permissions.RequestAsync<Permissions.PostNotifications>();
        return null;
    }

    public async Task<Result<RunSession>> StartAsync()
    {
        var started = await runs.StartAsync($"Carrera {DateTime.Now:d MMM, HH:mm}");
        if (!started.IsSuccess) return started;
        Begin(started.Value!, [], paused: false);
        return started;
    }

    public async Task ResumeActiveAsync()
    {
        if (_run is not null) return;
        var active = (await runs.GetActiveAsync()).Value;
        if (active is null) return;
        var points = (await runs.GetPointsAsync(active.Id)).Value ?? [];
        Begin(active, points, paused: active.Status == RunStatus.Paused, recovered: true);
    }

    private void Begin(RunSession run, IReadOnlyList<GeoSample> points, bool paused, bool recovered = false)
    {
        _run = run;
        _points.Clear();
        _pending.Clear();
        _acc = new RunAccumulator();
        foreach (var p in points) { _acc.Add(p); _points.Add(p); }
        // Tras recuperar la carrera se empieza un tramo nuevo: el hueco no se une con una línea.
        _segment = points.Count == 0 ? 0 : points[^1].Segment + (recovered ? 1 : 0);
        _elapsedBefore = run.ElapsedSeconds;
        _stepsBefore = run.Steps;
        _stepsNow = run.Steps;
        _accuracy = null;
        _spanStart = paused ? null : DateTime.UtcNow;

        RunTrackingService.Start(Ctx);
        if (!paused) StartSensors();
        _ticker ??= CreateTicker();
        _ticker.Start();
        Publish();
    }

    private IDispatcherTimer CreateTicker()
    {
        var timer = Microsoft.Maui.Controls.Application.Current!.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += async (_, _) =>
        {
            Publish();
            if ((DateTime.UtcNow - _lastFlush).TotalSeconds >= FlushSeconds) await FlushAsync();
        };
        return timer;
    }

    public void Pause()
    {
        if (_run is null || _spanStart is null) return;
        _elapsedBefore = Elapsed();
        _spanStart = null;
        _run.Status = RunStatus.Paused;
        StopSensors();
        _ = FlushAsync();
        Publish();
    }

    public void Resume()
    {
        if (_run is null || _spanStart is not null) return;
        _segment++;
        _spanStart = DateTime.UtcNow;
        _run.Status = RunStatus.Active;
        StartSensors();
        Publish();
    }

    public async Task<Result<RunSession>> FinishAsync()
    {
        if (_run is null) return Result<RunSession>.Fail("No hay ninguna carrera en curso.");
        Pause();
        while (_flushing) await Task.Delay(50); // que termine el guardado que lanzó Pause
        await FlushAsync();
        var id = _run.Id;
        var done = await runs.FinishAsync(id);
        if (done.IsSuccess) Stop();
        return done;
    }

    public async Task DiscardAsync()
    {
        if (_run is null) return;
        var id = _run.Id;
        Stop();
        await runs.DeleteAsync(id);
    }

    private void Stop()
    {
        StopSensors();
        _ticker?.Stop();
        RunTrackingService.Stop(Ctx);
        _run = null;
        Current = null;
    }

    private double Elapsed() => _elapsedBefore + (_spanStart is { } s ? (DateTime.UtcNow - s).TotalSeconds : 0);

    private void StartSensors()
    {
        _gps ??= new GpsListener(this);
        try
        {
            Locations.RequestLocationUpdates(LocationManager.GpsProvider, 1000, 0, _gps, Looper.MainLooper);
        }
        catch (Java.Lang.SecurityException) { /* sin permiso: la pantalla lo indica (sin señal) */ }

        var sensors = (SensorManager)Ctx.GetSystemService(Context.SensorService)!;
        if (sensors.GetDefaultSensor(SensorType.StepCounter) is { } counter
            && (!OperatingSystem.IsAndroidVersionAtLeast(29)
                || Ctx.CheckSelfPermission("android.permission.ACTIVITY_RECOGNITION") == Permission.Granted))
        {
            _stepListener ??= new StepListener(this);
            _stepBaseline = null;
            _stepsBefore = _stepsNow;
            sensors.RegisterListener(_stepListener, counter, SensorDelay.Normal);
        }
    }

    private void StopSensors()
    {
        if (_gps is not null) Locations.RemoveUpdates(_gps);
        if (_stepListener is not null)
            ((SensorManager)Ctx.GetSystemService(Context.SensorService)!).UnregisterListener(_stepListener);
    }

    private void OnLocation(AndroidLocation location)
    {
        if (_run is null || _spanStart is null) return;
        _accuracy = location.HasAccuracy ? location.Accuracy : null;
        var sample = new GeoSample(
            DateTimeOffset.FromUnixTimeMilliseconds(location.Time).UtcDateTime,
            location.Latitude,
            location.Longitude,
            location.HasAltitude ? location.Altitude : null,
            location.HasAccuracy ? location.Accuracy : 50,
            _segment);
        if (!_acc.Add(sample)) { Publish(); return; }
        _points.Add(sample);
        _pending.Add(sample);
        Publish();
    }

    private void OnSteps(float total)
    {
        _stepBaseline ??= total;
        _stepsNow = _stepsBefore + (long)(total - _stepBaseline.Value);
    }

    private async Task FlushAsync()
    {
        if (_run is null || _flushing) return;
        _flushing = true;
        try
        {
            var batch = _pending.ToList();
            _run.DistanceM = _acc.DistanceM;
            _run.MovingSeconds = _acc.MovingSeconds;
            _run.ElevationGainM = _acc.ElevationGainM;
            _run.ElapsedSeconds = Elapsed();
            _run.Steps = _stepsNow;
            if ((await runs.AppendAsync(_run, batch)).IsSuccess) _pending.RemoveRange(0, batch.Count);
            _lastFlush = DateTime.UtcNow;
            RunTrackingService.Update(Ctx, _run);
        }
        finally { _flushing = false; }
    }

    private void Publish()
    {
        if (_run is null) return;
        var recent = _points.Count > 60 ? _points.GetRange(_points.Count - 60, 60) : _points.ToList();
        Current = new RunLive(
            _run.Id,
            _acc.DistanceM,
            _acc.MovingSeconds,
            Elapsed(),
            _stepsNow,
            _spanStart is null ? null : RunMath.CurrentPace(recent, Core.Units.DistanceUnit.Km),
            _spanStart is null,
            _points.Count > 0 && _acc.Last is { } last && (DateTime.UtcNow - last.TimeUtc).TotalSeconds < 15,
            _accuracy,
            _points.ToList());
        Updated?.Invoke(Current);
    }

    private sealed class GpsListener(AndroidRunTracker owner) : Java.Lang.Object, ILocationListener
    {
        public void OnLocationChanged(AndroidLocation location) => owner.OnLocation(location);
        public void OnProviderDisabled(string provider) { }
        public void OnProviderEnabled(string provider) { }
        public void OnStatusChanged(string? provider, [GeneratedEnum] Availability status, Bundle? extras) { }
    }

    private sealed class StepListener(AndroidRunTracker owner) : Java.Lang.Object, ISensorEventListener
    {
        public void OnSensorChanged(SensorEvent? e)
        {
            if (e?.Values is { Count: > 0 } values) owner.OnSteps(values[0]);
        }

        public void OnAccuracyChanged(Sensor? sensor, [GeneratedEnum] SensorStatus accuracy) { }
    }
}

/// <summary>Permiso de "actividad física" (contador de pasos) de Android 10+.</summary>
public sealed class ActivityRecognitionPermission : Permissions.BasePlatformPermission
{
    public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
        [("android.permission.ACTIVITY_RECOGNITION", true)];
}

/// <summary>
/// Servicio en primer plano de la carrera (tipo location). Solo mantiene viva la app y muestra
/// la notificación "Carrera en curso"; el GPS lo gestiona <see cref="AndroidRunTracker"/>.
/// Se declara a mano en AndroidManifest.xml.
/// </summary>
[Register("com.elianasalinas.gymrunningtracker.RunTrackingService")]
public sealed class RunTrackingService : Service
{
    private const string Channel = "run_tracking";
    private const int NotificationId = 51;
    private PowerManager.WakeLock? _wakeLock;

    public static void Start(Context ctx)
    {
        var intent = new Intent(ctx, typeof(RunTrackingService));
        if (OperatingSystem.IsAndroidVersionAtLeast(26)) ctx.StartForegroundService(intent);
        else ctx.StartService(intent);
    }

    public static void Stop(Context ctx) => ctx.StopService(new Intent(ctx, typeof(RunTrackingService)));

    public static void Update(Context ctx, RunSession run)
    {
        var text = $"{run.DistanceM / 1000:0.00} km · {RunMath.FormatDuration(run.ElapsedSeconds)}" +
                   (run.Status == RunStatus.Paused ? " · en pausa" : "");
        ((NotificationManager)ctx.GetSystemService(NotificationService)!).Notify(NotificationId, Build(ctx, text));
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var manager = (NotificationManager)GetSystemService(NotificationService)!;
        if (manager.GetNotificationChannel(Channel) is null)
        {
            var channel = new NotificationChannel(Channel, "Carrera en curso", NotificationImportance.Low)
            {
                Description = "Distancia y tiempo mientras corres",
            };
            channel.SetShowBadge(false);
            manager.CreateNotificationChannel(channel);
        }

        var notification = Build(this, "Buscando señal GPS…");
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            StartForeground(NotificationId, notification, ForegroundService.TypeLocation);
        else
            StartForeground(NotificationId, notification);

        // La CPU no debe dormirse mientras se corre (tope de 6 h por seguridad).
        if (_wakeLock is null)
        {
            var power = (PowerManager)GetSystemService(PowerService)!;
            _wakeLock = power.NewWakeLock(WakeLockFlags.Partial, "GymTracker:run");
            _wakeLock!.Acquire(6 * 60 * 60 * 1000L);
        }
        return StartCommandResult.NotSticky;
    }

    public override void OnDestroy()
    {
        if (_wakeLock is { IsHeld: true }) _wakeLock.Release();
        _wakeLock = null;
        StopForeground(StopForegroundFlags.Remove);
        base.OnDestroy();
    }

    private static Notification Build(Context ctx, string text)
    {
        var launch = ctx.PackageManager!.GetLaunchIntentForPackage(ctx.PackageName!)!;
        launch.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var open = PendingIntent.GetActivity(ctx, 1, launch, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        return new Notification.Builder(ctx, Channel)
            .SetSmallIcon(Resource.Mipmap.appicon)
            .SetContentTitle("Carrera en curso")
            .SetContentText(text)
            .SetOngoing(true)
            .SetOnlyAlertOnce(true)
            .SetContentIntent(open)
            .Build();
    }
}
