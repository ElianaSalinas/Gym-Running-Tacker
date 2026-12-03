# ADR 0001 — .NET MAUI, solo Android, .NET 11

**Estado:** aceptada · 3 dic 2026

El plan fijaba .NET MAUI + C# + XAML/MVVM, solo Android 9+, y empezar en .NET 10 para migrar a .NET 11
"cuando salga". Al reconstruir el proyecto .NET 11 ya está instalado y es la versión actual, así que se
empieza directamente en .NET 11 (`net11.0` / `net11.0-android`).

La lógica vive en `GymTracker.Core` y `GymTracker.Data` (sin MAUI) para poder reutilizarla en una web futura.
