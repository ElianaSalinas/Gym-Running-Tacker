using Android.App;
using Android.OS;
using Android.Runtime;
using Android.Widget;

namespace GymTracker.App;

/// <summary>
/// Pantalla que Health Connect abre desde "Política de privacidad" del diálogo de permisos.
/// Es obligatoria: sin ella Health Connect no muestra el diálogo.
/// </summary>
/// Se declara a mano en AndroidManifest.xml, antes del alias que la usa en Android 14+.
[Android.Runtime.Register("com.elianasalinas.gymrunningtracker.HealthPermissionsRationaleActivity")]
public sealed class HealthPermissionsRationaleActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var text = new Android.Widget.TextView(this) { TextSize = 16 };
        text.SetPadding(48, 64, 48, 48);
        text.Text = """
            Gym Running Tracker — uso de tus datos de salud

            La app solo LEE de Health Connect tus pasos, distancia, calorías activas y minutos de ejercicio, para mostrarte el resumen diario y tus objetivos.

            • Los datos se guardan únicamente en este teléfono, en una base de datos cifrada.
            • No se envían a ningún servidor ni a terceros, y no hay analítica.
            • La app no escribe nada en Health Connect.
            • Puedes quitar el permiso cuando quieras en los ajustes de Health Connect; lo ya guardado se puede borrar exportando y reinstalando la app.
            """;
        SetContentView(new Android.Widget.ScrollView(this).Also(s => s.AddView(text)));
    }
}

internal static class ViewExtensions
{
    public static T Also<T>(this T value, Action<T> action) { action(value); return value; }
}
