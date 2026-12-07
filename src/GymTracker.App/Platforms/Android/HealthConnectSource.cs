using Android.Content;
using Android.Runtime;
using AndroidX.Health.Connect.Client;
using AndroidX.Health.Connect.Client.Aggregate;
using AndroidX.Health.Connect.Client.Records;
using AndroidX.Health.Connect.Client.Request;
using AndroidX.Health.Connect.Client.Time;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Activity;
using GymTracker.Core.Common;
using Kotlin.Coroutines;

namespace GymTracker.App;

/// <summary>
/// Lee de Health Connect los totales diarios de pasos, distancia, kcal activas y minutos de ejercicio (RF-09).
/// Las funciones de Health Connect son "suspend" de Kotlin: se llaman con un IContinuation propio.
/// </summary>
public sealed class HealthConnectSource : IHealthDataSource
{
    private const string ProviderPackage = "com.google.android.apps.healthdata";
    private const int PermissionRequestCode = 4711;

    public static readonly string[] Permissions =
    [
        "android.permission.health.READ_STEPS",
        "android.permission.health.READ_DISTANCE",
        "android.permission.health.READ_ACTIVE_CALORIES_BURNED",
        "android.permission.health.READ_EXERCISE",
    ];

    private static Context Ctx => Platform.AppContext;

    public async Task<HealthStatus> GetStatusAsync()
    {
        var sdk = HealthConnectClient.GetSdkStatus(Ctx, ProviderPackage);
        if (sdk == HealthConnectClient.SdkUnavailable) return HealthStatus.Unavailable;
        if (sdk == HealthConnectClient.SdkUnavailableProviderUpdateRequired) return HealthStatus.NeedsInstall;
        try
        {
            var granted = await GrantedAsync();
            return granted.Contains(Permissions[0]) ? HealthStatus.Ready : HealthStatus.NoPermission;
        }
        catch
        {
            return HealthStatus.NoPermission;
        }
    }

    private static async Task<HashSet<string>> GrantedAsync()
    {
        var client = HealthConnectClient.GetOrCreate(Ctx, ProviderPackage);
        var result = await Suspend.Call(c => client.PermissionController.GetGrantedPermissions(c));
        var set = new HashSet<string>();
        if (result is null) return set;
        var it = result.JavaCast<Java.Lang.IIterable>().Iterator();
        while (it.HasNext) set.Add(it.Next()?.ToString() ?? "");
        return set;
    }

    public async Task<HealthStatus> RequestPermissionAsync()
    {
        var status = await GetStatusAsync();
        if (status != HealthStatus.NoPermission) return status;
        if (Platform.CurrentActivity is not { } activity) return status;

        var contract = PermissionController.CreateRequestPermissionResultContract(ProviderPackage);
        var input = new JavaSet<string>(Permissions);
        var intent = contract.CreateIntent(activity, input);

        var done = new TaskCompletionSource();
        void OnResult(int code, Android.App.Result _, Intent? __)
        {
            if (code == PermissionRequestCode) done.TrySetResult();
        }
        MainActivity.ActivityResult += OnResult;
        try
        {
            activity.StartActivityForResult(intent, PermissionRequestCode);
            await done.Task;
        }
        finally
        {
            MainActivity.ActivityResult -= OnResult;
        }
        return await GetStatusAsync();
    }

    public void OpenInstall()
    {
        var uri = Android.Net.Uri.Parse($"market://details?id={ProviderPackage}&url=healthconnect%3A%2F%2Fonboarding");
        var intent = new Intent(Intent.ActionView, uri).SetPackage("com.android.vending").AddFlags(ActivityFlags.NewTask);
        try { Ctx.StartActivity(intent); }
        catch (ActivityNotFoundException)
        {
            Ctx.StartActivity(new Intent(Intent.ActionView,
                Android.Net.Uri.Parse($"https://play.google.com/store/apps/details?id={ProviderPackage}")).AddFlags(ActivityFlags.NewTask));
        }
    }

    public void OpenSettings()
    {
        var action = OperatingSystem.IsAndroidVersionAtLeast(34)
            ? "android.health.connect.action.HEALTH_HOME_SETTINGS"
            : "androidx.health.ACTION_HEALTH_CONNECT_SETTINGS";
        try { Ctx.StartActivity(new Intent(action).AddFlags(ActivityFlags.NewTask)); }
        catch (ActivityNotFoundException) { OpenInstall(); }
    }

    public async Task<Result<IReadOnlyList<ActivitySample>>> ReadDailyAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        try
        {
            var client = HealthConnectClient.GetOrCreate(Ctx, ProviderPackage);
            var metrics = new JavaSet<AggregateMetric>(new[]
            {
                StepsRecord.CountTotal,
                DistanceRecord.DistanceTotal,
                ActiveCaloriesBurnedRecord.ActiveCaloriesTotal,
                ExerciseSessionRecord.ExerciseDurationTotal,
            });
            var start = Java.Time.LocalDateTime.Of(from.Year, from.Month, from.Day, 0, 0)!;
            var end = Java.Time.LocalDateTime.Of(to.Year, to.Month, to.Day, 0, 0)!.PlusDays(1)!;
            var request = new AggregateGroupByPeriodRequest(metrics, TimeRangeFilter.Between(start, end),
                Java.Time.Period.OfDays(1)!, new JavaSet<AndroidX.Health.Connect.Client.Records.Metadata.DataOrigin>());

            var raw = await Suspend.Call(c => client.AggregateGroupByPeriod(request, c));
            var list = new List<ActivitySample>();
            if (raw is null) return Result<IReadOnlyList<ActivitySample>>.Ok(list);

            var items = raw.JavaCast<Java.Util.IList>();
            for (var i = 0; i < items.Size(); i++)
            {
                var group = items.Get(i)!.JavaCast<AggregationResultGroupedByPeriod>();
                var r = group.Result;
                var day = group.StartTime;
                var steps = (r.Get(StepsRecord.CountTotal) as Java.Lang.Number)?.LongValue() ?? 0;
                var meters = (r.Get(DistanceRecord.DistanceTotal) as AndroidX.Health.Connect.Client.Units.Length)?.Meters ?? 0;
                var kcal = (r.Get(ActiveCaloriesBurnedRecord.ActiveCaloriesTotal) as AndroidX.Health.Connect.Client.Units.Energy)?.Kilocalories ?? 0;
                var minutes = (r.Get(ExerciseSessionRecord.ExerciseDurationTotal) as Java.Time.Duration)?.ToMinutes() ?? 0;
                list.Add(new ActivitySample(new DateTime(day.Year, day.MonthValue, day.DayOfMonth), steps, meters, kcal, minutes));
            }
            return Result<IReadOnlyList<ActivitySample>>.Ok(list);
        }
        catch (Java.Lang.SecurityException)
        {
            return Result<IReadOnlyList<ActivitySample>>.Fail("Health Connect no dio permiso para leer los pasos.");
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<ActivitySample>>.Fail($"No se pudo leer Health Connect: {ex.Message}");
        }
    }
}

/// <summary>Puente entre las funciones suspend de Kotlin y Task de .NET.</summary>
internal static class Suspend
{
    public static Task<Java.Lang.Object?> Call(Func<IContinuation, Java.Lang.Object?> call)
    {
        var tcs = new TaskCompletionSource<Java.Lang.Object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var continuation = new TaskContinuation(tcs);
        var immediate = call(continuation);
        // Si no quedó suspendida, la función ya devolvió el resultado.
        if (immediate is not null && immediate.Class.Name != "kotlin.coroutines.intrinsics.CoroutineSingletons")
            tcs.TrySetResult(immediate);
        return tcs.Task;
    }

    private sealed class TaskContinuation(TaskCompletionSource<Java.Lang.Object?> tcs) : Java.Lang.Object, IContinuation
    {
        public ICoroutineContext Context => EmptyCoroutineContext.Instance;

        public void ResumeWith(Java.Lang.Object result)
        {
            // Un fallo llega como kotlin.Result$Failure con el campo "exception".
            if (result is not null && result.Class.Name == "kotlin.Result$Failure")
            {
                var field = result.Class.GetDeclaredField("exception");
                field.Accessible = true;
                var error = field.Get(result)?.JavaCast<Java.Lang.Throwable>();
                tcs.TrySetException(error is null ? new InvalidOperationException("Health Connect falló.") : error);
                return;
            }
            tcs.TrySetResult(result);
        }
    }
}
