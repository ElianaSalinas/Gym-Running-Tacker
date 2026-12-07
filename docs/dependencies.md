# Dependencias

Versiones fijadas al crear la solución (3 dic 2026).

| Paquete | Versión | Proyecto | Uso | Licencia |
|---|---|---|---|---|
| sqlite-net-base | 1.9.172 | Data | ORM ligero para SQLite | MIT |
| SQLite3MC.PCLRaw.bundle | 2.7.1 | Data | SQLite con cifrado (SQLite3 Multiple Ciphers), nativos para Android y Windows | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | App | MVVM (ObservableProperty, RelayCommand) | MIT |
| CommunityToolkit.Maui | 17.0.0 | App | Guardar archivos, conversores | MIT |
| Xamarin.AndroidX.Health.Connect.ConnectClient | 1.1.0.4 | App | Leer pasos, distancia, kcal activas y minutos de ejercicio de Health Connect | MIT (binding) / Apache 2.0 (AndroidX) |
| xunit | 2.9.3 | tests | Pruebas | Apache 2.0 |

## Datos incluidos

| Datos | Origen | Licencia | Dónde |
|---|---|---|---|
| Catálogo de 1.324 ejercicios (nombres en inglés, instrucciones en español) | hasaneyldrm/exercises-dataset, `data/exercises.json` (descargado el 6 dic 2026) | MIT (solo datos; las imágenes © Gym visual NO se incluyen) | `src/GymTracker.App/Resources/Raw/seed/exercises.json`, generado con `tools/build-exercise-seed.js` |

## Servicios externos (solo al pulsar "Buscar en internet")

| Servicio | Uso | Licencia / límites |
|---|---|---|
| USDA FoodData Central API (`api.nal.usda.gov/fdc/v1/foods/search`) | Alimentos genéricos y marcas de EE. UU. | Dominio público (CC0). Sin clave usa `DEMO_KEY` (pocas consultas por hora); clave propia opcional en Ajustes, guardada en SecureStorage |
| Open Food Facts Search API (`search.openfoodfacts.org/search`) | Productos envasados de muchos países | ODbL (atribución en Licencias). 10 búsquedas/min; User-Agent propio sin datos personales. El buscador antiguo `cgi/search.pl` ya exige cuenta |
| Animaciones de exercises-dataset (`raw.githubusercontent.com/hasaneyldrm/exercises-dataset/main/videos/`) | GIF 180×180 de cada ejercicio del catálogo | © Gym visual, no MIT. No se guardan en el repositorio ni en el APK: la app las descarga al mostrarlas y las guarda solo en el teléfono, para uso personal, con la atribución "© Gym visual — https://gymvisual.com/". `Resources/Raw/seed/exercise-media.json` solo guarda los nombres de archivo. Publicar la app en una tienda exigiría una licencia de Gym visual |

Previstas para módulos siguientes: SkiaSharp.Views.Maui (mapa corporal), escáner de código de barras (Etapa 2).

Gráficos (módulo 7): no se usa LiveChartsCore, aunque el plan lo preveía. El control propio `Controls/PeriodChart.cs`
(GraphicsView de MAUI, sin paquetes) ya cubre barras, líneas, media móvil, objetivo punteado y valor al tocar,
y evita depender de una librería que aún no publica soporte para .NET 11.
