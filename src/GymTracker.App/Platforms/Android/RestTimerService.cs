using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using GymTracker.App.Services;

namespace GymTracker.App;

/// <summary>
/// Servicio en primer plano del descanso. Mantiene la CPU despierta (WakeLock parcial con tope)
/// hasta el final, vibra y deja una notificación "Descanso terminado".
/// Se declara a mano en AndroidManifest.xml (tipo specialUse).
/// </summary>
[Register("com.elianasalinas.gymrunningtracker.RestTimerService")]
public sealed class RestTimerService : Service
{
    public const string ActionStart = "com.elianasalinas.gymrunningtracker.REST_START";
    public const string ExtraEndMs = "endMs";
    public const string ExtraTitle = "title";
    public const string ChannelRunning = "rest_running";
    public const string ChannelDone = "rest_done_v1";
    public const int NotificationRunning = 41;
    public const int NotificationDone = 42;

    private static readonly long[] Pattern = [0, 500, 250, 500, 250, 800];

    private Handler? _handler;
    private PowerManager.WakeLock? _wakeLock;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        EnsureChannels(this);
        var endMs = intent?.GetLongExtra(ExtraEndMs, 0) ?? 0;
        var title = intent?.GetStringExtra(ExtraTitle) ?? "Descanso";
        var delay = endMs - Java.Lang.JavaSystem.CurrentTimeMillis();

        var notification = BuildRunning(endMs, title);
        if (OperatingSystem.IsAndroidVersionAtLeast(34))
            StartForeground(NotificationRunning, notification, ForegroundService.TypeSpecialUse);
        else
            StartForeground(NotificationRunning, notification);

        Manager(this).Cancel(NotificationDone);
        if (delay <= 0) { Finish(); return StartCommandResult.NotSticky; }

        _handler ??= new Handler(Looper.MainLooper!);
        _handler.RemoveCallbacksAndMessages(null);
        _handler.PostDelayed(Finish, delay);

        ReleaseWakeLock();
        var power = (PowerManager)GetSystemService(PowerService)!;
        _wakeLock = power.NewWakeLock(WakeLockFlags.Partial, "GymTracker:rest");
        _wakeLock!.Acquire(delay + 15_000);
        return StartCommandResult.NotSticky;
    }

    public override void OnDestroy()
    {
        _handler?.RemoveCallbacksAndMessages(null);
        ReleaseWakeLock();
        base.OnDestroy();
    }

    private void Finish()
    {
        Vibrate(this);
        var done = new Notification.Builder(this, ChannelDone)
            .SetSmallIcon(Resource.Mipmap.appicon)
            .SetContentTitle("Descanso terminado")
            .SetContentText("A por la siguiente serie")
            .SetCategory(Notification.CategoryAlarm)
            .SetAutoCancel(true)
            .SetContentIntent(OpenApp(this))
            .Build();
        Manager(this).Notify(NotificationDone, done);

        StopForeground(StopForegroundFlags.Remove);
        StopSelf();
        ReleaseWakeLock();
    }

    private Notification BuildRunning(long endMs, string title) =>
        new Notification.Builder(this, ChannelRunning)
            .SetSmallIcon(Resource.Mipmap.appicon)
            .SetContentTitle("Descansando")
            .SetContentText(title)
            .SetWhen(endMs)
            .SetShowWhen(true)
            .SetUsesChronometer(true)
            .SetChronometerCountDown(true)
            .SetOngoing(true)
            .SetOnlyAlertOnce(true)
            .SetCategory(Notification.CategoryStopwatch)
            .SetContentIntent(OpenApp(this))
            .Build();

    private void ReleaseWakeLock()
    {
        if (_wakeLock is { IsHeld: true }) _wakeLock.Release();
        _wakeLock = null;
    }

    private static NotificationManager Manager(Context ctx) => (NotificationManager)ctx.GetSystemService(NotificationService)!;

    private static PendingIntent OpenApp(Context ctx)
    {
        var launch = ctx.PackageManager!.GetLaunchIntentForPackage(ctx.PackageName!)!;
        launch.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        return PendingIntent.GetActivity(ctx, 0, launch, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static void EnsureChannels(Context ctx)
    {
        var manager = Manager(ctx);
        if (manager.GetNotificationChannel(ChannelRunning) is null)
        {
            var running = new NotificationChannel(ChannelRunning, "Descanso en curso", NotificationImportance.Low)
            {
                Description = "Cuenta atrás del descanso entre series",
            };
            running.SetShowBadge(false);
            manager.CreateNotificationChannel(running);
        }
        if (manager.GetNotificationChannel(ChannelDone) is null)
        {
            var done = new NotificationChannel(ChannelDone, "Fin del descanso", NotificationImportance.High)
            {
                Description = "Avisa y vibra cuando termina el descanso",
            };
            done.EnableVibration(true);
            done.SetVibrationPattern(Pattern);
            manager.CreateNotificationChannel(done);
        }
    }

    private static void Vibrate(Context ctx)
    {
        Vibrator? vibrator = OperatingSystem.IsAndroidVersionAtLeast(31)
            ? ((VibratorManager?)ctx.GetSystemService(VibratorManagerService))?.DefaultVibrator
            : (Vibrator?)ctx.GetSystemService(VibratorService);
        if (vibrator is null || !vibrator.HasVibrator) return;
        var effect = VibrationEffect.CreateWaveform(Pattern, -1)!;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            vibrator.Vibrate(effect, VibrationAttributes.CreateForUsage((int)VibrationAttributesUsageType.Alarm));
        else
            vibrator.Vibrate(effect);
    }
}

public sealed class AndroidRestTimer : IRestTimer
{
    private static Context Ctx => Platform.AppContext;

    public async Task StartAsync(DateTime endsAtUtc, string title)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33)
            && await Permissions.CheckStatusAsync<Permissions.PostNotifications>() != PermissionStatus.Granted)
            await Permissions.RequestAsync<Permissions.PostNotifications>(); // si lo niega, igual vibra

        var endMs = new DateTimeOffset(DateTime.SpecifyKind(endsAtUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        var intent = new Intent(Ctx, typeof(RestTimerService))
            .SetAction(RestTimerService.ActionStart)
            .PutExtra(RestTimerService.ExtraEndMs, endMs)
            .PutExtra(RestTimerService.ExtraTitle, title);
        Ctx.StartForegroundService(intent);
    }

    public void Cancel()
    {
        Ctx.StopService(new Intent(Ctx, typeof(RestTimerService)));
        ((NotificationManager)Ctx.GetSystemService(Context.NotificationService)!).Cancel(RestTimerService.NotificationDone);
    }
}
