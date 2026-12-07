using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace GymTracker.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <summary>Resultados de pantallas del sistema abiertas con StartActivityForResult (permisos de Health Connect).</summary>
    public static event Action<int, Result, Intent?>? ActivityResult;

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        ActivityResult?.Invoke(requestCode, resultCode, data);
    }
}
