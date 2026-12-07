using System.Globalization;
using System.Text.Json;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Data.Nutrition;

/// <summary>
/// USDA FoodData Central (dominio público). Alimentos genéricos verificados (nombres en inglés) y marcas de EE. UU.
/// Sin clave propia se usa DEMO_KEY, que tiene un límite bajo de consultas por hora.
/// </summary>
public sealed class UsdaFoodSource(HttpClient http, Func<Task<string?>> apiKey) : IRemoteFoodSource
{
    public const string DemoKey = "DEMO_KEY";
    public string Name => "USDA";

    public async Task<Result<IReadOnlyList<RemoteFood>>> SearchAsync(string query, CancellationToken ct = default)
    {
        try
        {
            var key = await apiKey();
            var url = "https://api.nal.usda.gov/fdc/v1/foods/search?pageSize=25"
                + "&dataType=" + Uri.EscapeDataString("Foundation,SR Legacy,Branded")
                + "&query=" + Uri.EscapeDataString(query)
                + "&api_key=" + Uri.EscapeDataString(string.IsNullOrWhiteSpace(key) ? DemoKey : key.Trim());
            using var response = await http.GetAsync(url, ct);
            if ((int)response.StatusCode == 429) return Fail("USDA: se alcanzó el límite de consultas. Prueba en un rato o pon tu propia clave en Ajustes.");
            if ((int)response.StatusCode == 403) return Fail("USDA: la clave no es válida.");
            if (!response.IsSuccessStatusCode) return Fail($"USDA respondió {(int)response.StatusCode}.");
            return Result<IReadOnlyList<RemoteFood>>.Ok(Parse(await response.Content.ReadAsStringAsync(ct)));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Fail("Sin conexión con USDA.");
        }
    }

    private static Result<IReadOnlyList<RemoteFood>> Fail(string message) => Result<IReadOnlyList<RemoteFood>>.Fail(message);

    public static IReadOnlyList<RemoteFood> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<RemoteFood>();
        if (!doc.RootElement.TryGetProperty("foods", out var foods)) return list;
        foreach (var f in foods.EnumerateArray())
        {
            var nutrients = new Dictionary<int, double>();
            if (f.TryGetProperty("foodNutrients", out var ns))
                foreach (var n in ns.EnumerateArray())
                {
                    if (!n.TryGetProperty("nutrientId", out var idEl) || !n.TryGetProperty("value", out var valEl)) continue;
                    var unit = n.TryGetProperty("unitName", out var u) ? u.GetString() ?? "" : "";
                    var id = idEl.GetInt32();
                    if (id is 1008 or 2047 or 2048 && !unit.Equals("KCAL", StringComparison.OrdinalIgnoreCase)) continue;
                    if (valEl.ValueKind == JsonValueKind.Number) nutrients.TryAdd(id, valEl.GetDouble());
                }

            double? Get(params int[] ids) => ids.Select(i => nutrients.TryGetValue(i, out var v) ? v : (double?)null).FirstOrDefault(v => v is not null);
            if (Get(1008, 2048, 2047) is not { } kcal) continue;

            var servingUnit = Str(f, "servingSizeUnit").ToLowerInvariant();
            var food = new Food
            {
                Name = Clean(Str(f, "description")),
                Brand = Clean(Str(f, "brandName") is { Length: > 0 } b ? b : Str(f, "brandOwner")),
                Barcode = Str(f, "gtinUpc"),
                Source = FoodSource.Usda,
                SourceId = f.TryGetProperty("fdcId", out var fdc) ? fdc.GetRawText() : "",
                IsLiquid = servingUnit is "ml" or "mlt",
                Kcal100 = kcal,
                Protein100 = Get(1003) ?? 0,
                Carbs100 = Get(1005) ?? 0,
                Fat100 = Get(1004) ?? 0,
                Fiber100 = Get(1079),
                Sugar100 = Get(2000, 1063),
                SodiumMg100 = Get(1093),
            };
            var servings = new List<FoodServing>();
            if (f.TryGetProperty("servingSize", out var size) && size.ValueKind == JsonValueKind.Number
                && size.GetDouble() > 0 && servingUnit is "g" or "grm" or "ml" or "mlt")
            {
                var label = Str(f, "householdServingFullText");
                servings.Add(new FoodServing { Label = string.IsNullOrWhiteSpace(label) ? "porción" : $"porción: {label.ToLowerInvariant()}", Grams = size.GetDouble() });
            }
            list.Add(new RemoteFood(food, servings));
        }
        return list;
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    /// <summary>USDA escribe muchas marcas EN MAYÚSCULAS: se pasan a tipo título.</summary>
    internal static string Clean(string s)
    {
        s = s.Trim();
        return s.Length > 3 && s == s.ToUpperInvariant()
            ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant())
            : s;
    }
}

/// <summary>
/// Open Food Facts (licencia ODbL, hay que citarlo). Productos envasados de muchos países.
/// Límite de 10 búsquedas/min: solo se consulta al pulsar "Buscar en internet".
/// </summary>
public sealed class OpenFoodFactsSource(HttpClient http) : IRemoteFoodSource
{
    public string Name => "Open Food Facts";

    public async Task<Result<IReadOnlyList<RemoteFood>>> SearchAsync(string query, CancellationToken ct = default)
    {
        try
        {
            var url = "https://search.openfoodfacts.org/search?page_size=25&langs=es,en"
                + "&fields=code,product_name,brands,nutriments,serving_quantity,serving_quantity_unit"
                + "&q=" + Uri.EscapeDataString(query);
            using var response = await http.GetAsync(url, ct);
            if ((int)response.StatusCode == 429) return Result<IReadOnlyList<RemoteFood>>.Fail("Open Food Facts: demasiadas búsquedas seguidas; espera un minuto.");
            if (!response.IsSuccessStatusCode) return Result<IReadOnlyList<RemoteFood>>.Fail($"Open Food Facts respondió {(int)response.StatusCode}.");
            return Result<IReadOnlyList<RemoteFood>>.Ok(Parse(await response.Content.ReadAsStringAsync(ct)));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result<IReadOnlyList<RemoteFood>>.Fail("Sin conexión con Open Food Facts.");
        }
    }

    public static IReadOnlyList<RemoteFood> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<RemoteFood>();
        if (!doc.RootElement.TryGetProperty("hits", out var hits)) return list;
        foreach (var p in hits.EnumerateArray())
        {
            var name = Text(p, "product_name");
            if (string.IsNullOrWhiteSpace(name) || !p.TryGetProperty("nutriments", out var n)) continue;
            if (Num(n, "energy-kcal_100g") is not { } kcal) continue;

            var brand = p.TryGetProperty("brands", out var b)
                ? b.ValueKind == JsonValueKind.Array
                    ? string.Join(", ", b.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0 && !x.Contains(':')))
                    : b.GetString() ?? ""
                : "";
            var servingUnit = Text(p, "serving_quantity_unit").ToLowerInvariant();
            var food = new Food
            {
                Name = name.Trim(),
                Brand = brand.Split(',')[0].Trim(),
                Barcode = Text(p, "code"),
                Source = FoodSource.OpenFoodFacts,
                SourceId = Text(p, "code"),
                IsLiquid = servingUnit == "ml",
                Kcal100 = kcal,
                Protein100 = Num(n, "proteins_100g") ?? 0,
                Carbs100 = Num(n, "carbohydrates_100g") ?? 0,
                Fat100 = Num(n, "fat_100g") ?? 0,
                Fiber100 = Num(n, "fiber_100g"),
                Sugar100 = Num(n, "sugars_100g"),
                // OFF da el sodio en gramos.
                SodiumMg100 = Num(n, "sodium_100g") is { } na ? na * 1000 : null,
            };
            var servings = new List<FoodServing>();
            if (Num(p, "serving_quantity") is { } q and > 0)
                servings.Add(new FoodServing { Label = "porción", Grams = q });
            list.Add(new RemoteFood(food, servings));
        }
        return list;
    }

    private static string Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString() ?? "",
            JsonValueKind.Number => v.GetRawText(),
            _ => "",
        } : "";

    private static double? Num(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number) return v.GetDouble();
        if (v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
        return null;
    }
}
