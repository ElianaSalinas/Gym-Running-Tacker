using System.Globalization;
using System.Text;

namespace GymTracker.Core.Training;

/// <summary>
/// Búsqueda de ejercicios en español: los nombres del catálogo están en inglés, así que cada palabra
/// en español se amplía con sus equivalentes en inglés (sentadilla → squat). También quita acentos
/// y plurales, y tolera escribir con o sin tilde los nombres de músculos.
/// </summary>
public static class ExerciseSearch
{
    /// <summary>Expresiones de varias palabras que se traducen juntas (antes de separar palabras).</summary>
    private static readonly (string Phrase, string Token)[] Phrases =
    [
        ("peso muerto", "deadlift"), ("pesa rusa", "kettlebell"), ("buenos dias", "good morning"),
        ("de pie", "standing"), ("remo al menton", "upright"), ("jalon al pecho", "pulldown"),
        ("press militar", "military"), ("hip thrust", "hip thrust"), ("face pull", "face pull"),
        ("una mano", "one arm"), ("un brazo", "one arm"), ("una pierna", "single leg"),
        ("pajaro", "rear delt"), ("cuerda para saltar", "jump rope"), ("boca abajo", "prone"),
    ];

    private static readonly Dictionary<string, string[]> Words = new()
    {
        ["sentadilla"] = ["squat"], ["muerto"] = ["deadlift"], ["press"] = ["press"],
        ["banca"] = ["bench"], ["banco"] = ["bench"], ["inclinado"] = ["incline"], ["inclinada"] = ["incline"],
        ["declinado"] = ["decline"], ["declinada"] = ["decline"],
        ["mancuerna"] = ["dumbbell", "mancuerna"], ["barra"] = ["barbell", "bar", "barra"], ["polea"] = ["cable", "polea"],
        ["cable"] = ["cable"], ["maquina"] = ["machine", "lever", "máquina"], ["smith"] = ["smith"],
        ["curl"] = ["curl"], ["remo"] = ["row"], ["jalon"] = ["pulldown", "pull-down"],
        ["dominada"] = ["pull-up", "chin-up", "pull up"], ["fondo"] = ["dip"], ["flexion"] = ["push-up", "push up"],
        ["lagartija"] = ["push-up"], ["zancada"] = ["lunge"], ["estocada"] = ["lunge"], ["desplante"] = ["lunge"],
        ["elevacion"] = ["raise"], ["lateral"] = ["lateral", "side"], ["frontal"] = ["front"],
        ["hombro"] = ["shoulder", "delt", "hombro"], ["militar"] = ["military", "overhead"],
        ["apertura"] = ["fly", "flye"], ["cruce"] = ["crossover", "cross-over", "fly"], ["extension"] = ["extension"],
        ["biceps"] = ["bicep", "bíceps"], ["triceps"] = ["tricep", "tríceps"],
        ["pantorrilla"] = ["calf", "calve", "pantorrilla"], ["gemelo"] = ["calf"], ["talon"] = ["heel"],
        ["abdominal"] = ["crunch", "sit-up", "ab", "abdominal"], ["crunch"] = ["crunch"], ["plancha"] = ["plank"],
        ["puente"] = ["bridge"], ["cadera"] = ["hip", "cadera"], ["gluteo"] = ["glute", "glúteo"], ["empuje"] = ["thrust", "push"],
        ["patada"] = ["kick", "kickback"], ["martillo"] = ["hammer"], ["concentrado"] = ["concentration"],
        ["predicador"] = ["preacher"], ["scott"] = ["preacher"], ["pecho"] = ["chest", "pecho"], ["pectoral"] = ["chest", "pec"],
        ["espalda"] = ["back", "espalda"], ["dorsal"] = ["lat", "dorsal"], ["pierna"] = ["leg", "pierna"],
        ["prensa"] = ["leg press", "sled", "prensa"], ["femoral"] = ["hamstring", "leg curl"], ["isquio"] = ["hamstring"],
        ["isquiotibial"] = ["hamstring", "isquiotibiales"], ["cuadriceps"] = ["quad", "cuádriceps"],
        ["aductor"] = ["adduct", "aductor"], ["abductor"] = ["abduct", "abductor"],
        ["encogimiento"] = ["shrug"], ["trapecio"] = ["trap", "shrug", "trapecio"], ["antebrazo"] = ["forearm", "wrist", "antebrazo"],
        ["muneca"] = ["wrist"], ["agarre"] = ["grip"], ["cerrado"] = ["close", "narrow"], ["estrecho"] = ["close", "narrow"],
        ["abierto"] = ["wide"], ["ancho"] = ["wide"], ["inverso"] = ["reverse", "inverse"], ["invertido"] = ["reverse", "inverted"],
        ["reverso"] = ["reverse"], ["sentado"] = ["seated", "sitting"], ["parado"] = ["standing"], ["acostado"] = ["lying"],
        ["tumbado"] = ["lying"], ["arrodillado"] = ["kneeling"], ["colgado"] = ["hanging"],
        ["alterno"] = ["alternate", "alternating"], ["alternado"] = ["alternate", "alternating"], ["rusa"] = ["kettlebell", "russian"],
        ["kettlebell"] = ["kettlebell"], ["balanceo"] = ["swing"], ["salto"] = ["jump"], ["saltar"] = ["jump"],
        ["comba"] = ["jump rope", "rope"], ["cuerda"] = ["rope", "cuerda"], ["correr"] = ["run"], ["carrera"] = ["run"],
        ["bicicleta"] = ["bike", "bicycle", "cycle"], ["eliptica"] = ["elliptical"], ["caminar"] = ["walk"], ["caminata"] = ["walk"],
        ["escalador"] = ["climber"], ["burpee"] = ["burpee"], ["estiramiento"] = ["stretch"], ["rueda"] = ["wheel", "roller"],
        ["giro"] = ["twist", "rotation"], ["rotacion"] = ["rotation", "twist"], ["oblicuo"] = ["oblique", "side", "oblicuo"],
        ["bulgara"] = ["bulgarian", "split squat"], ["copa"] = ["goblet"], ["hack"] = ["hack"], ["sumo"] = ["sumo"],
        ["rumano"] = ["romanian", "stiff"], ["pullover"] = ["pullover"], ["menton"] = ["upright", "chin"], ["arnold"] = ["arnold"],
        ["banda"] = ["band", "banda"], ["elastica"] = ["band", "elástica"], ["goma"] = ["band"], ["balon"] = ["ball"],
        ["pelota"] = ["ball"], ["fitball"] = ["stability ball", "fitball"], ["suspension"] = ["suspension", "suspended"],
        ["cajon"] = ["box", "step"], ["escalon"] = ["step"], ["subida"] = ["step-up", "up"], ["peso"] = ["weight", "weighted"],
        ["corporal"] = ["body", "bodyweight"], ["lastre"] = ["weighted"], ["recto"] = ["straight"], ["rodilla"] = ["knee"],
        ["brazo"] = ["arm", "brazo"], ["cuello"] = ["neck", "cuello"], ["lumbar"] = ["lower back", "hyperextension", "lumbar"],
        ["hiperextension"] = ["hyperextension"], ["tijera"] = ["scissor", "split"], ["arrastre"] = ["sled", "drag"],
        ["trineo"] = ["sled"], ["toalla"] = ["towel"], ["pared"] = ["wall"], ["suelo"] = ["floor"], ["piso"] = ["floor"],
        ["cardio"] = ["cardio"], ["alto"] = ["high"], ["bajo"] = ["low"], ["delantero"] = ["front"], ["trasero"] = ["rear"],
        ["posterior"] = ["rear"], ["anterior"] = ["front"], ["vertical"] = ["vertical"], ["horizontal"] = ["horizontal"],
    };

    /// <summary>
    /// Divide el texto en grupos: dentro de un grupo vale cualquier alternativa (OR);
    /// todos los grupos deben coincidir (AND).
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<string>> Terms(string? text)
    {
        var normalized = Normalize(text ?? "");
        foreach (var (phrase, token) in Phrases)
            normalized = normalized.Replace(Normalize(phrase), " \u0001" + token.Replace(' ', '\u0002') + " ");

        var groups = new List<IReadOnlyList<string>>();
        foreach (var raw in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw[0] == '\u0001') { groups.Add([raw[1..].Replace('\u0002', ' ')]); continue; }
            if (raw is "de" or "del" or "la" or "el" or "con" or "en" or "a" or "al" or "y" or "las" or "los" or "para") continue;
            var alternatives = new List<string> { raw };
            if (Lookup(raw) is { } english) alternatives.AddRange(english);
            groups.Add(alternatives.Distinct().ToList());
        }
        return groups;
    }

    /// <summary>Busca la palabra tal cual, y si no, sin plural (-es, -s).</summary>
    private static string[]? Lookup(string word)
    {
        if (Words.TryGetValue(word, out var found)) return found;
        if (word.Length > 4 && word.EndsWith("es") && Words.TryGetValue(word[..^2], out found)) return found;
        if (word.Length > 3 && word.EndsWith('s') && Words.TryGetValue(word[..^1], out found)) return found;
        return null;
    }

    /// <summary>Minúsculas y sin acentos ("Jalón" → "jalon"); la ñ pasa a n.</summary>
    public static string Normalize(string text)
    {
        var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
