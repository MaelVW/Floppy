using System.Text.Json;
using Floppy.Core.Updates;

namespace Floppy.Core.Mods;

/// <summary>Eine Einstellung, die ein Spieler fuer eine Erweiterung waehlen kann (Elios-Format 1, Feld <c>options</c>).</summary>
public sealed record ModOption(string Id, string Label, string Type, IReadOnlyList<string> Choices, double? Min, double? Max, JsonElement Default);

/// <summary>
/// Eine <c>mod.json</c> nach der gemeinsamen Elios-Vorgabe ("Elios-Erweiterungen Format 1"): Name, Art, Einstiegsdatei,
/// Einstellungen, Rechte. Nur das Feld <c>format: 1</c> wird unterstuetzt.
/// </summary>
public sealed record ModManifest(
    string Id,
    string Name,
    string Version,
    string Author,
    string Description,
    string Game,
    string GameVersion,
    string Kind,
    string Entry,
    string? Icon,
    IReadOnlyList<ModOption> Options,
    IReadOnlyList<string> Permissions)
{
    public const string TabKind = "tab";
    public const string ModKind = "mod";
}

/// <summary>Warum eine <c>mod.json</c> nicht geladen wurde.</summary>
public enum ModProblem
{
    None,
    BadJson,
    WrongFormat,
    MissingField,
    BadId,
    IdMismatch,
    WrongGame,
    UnsafePath,
    UnknownKind,
    RequiresNewerApp,
}

/// <summary>
/// Liest und prueft eine <c>mod.json</c>. Wie <see cref="Vdf"/>: Fremde Dateien koennen alles enthalten - jeder Fehler
/// ergibt <c>false</c> statt einer Ausnahme, nie einen Absturz der App.
/// </summary>
public static class ModManifestFile
{
    /// <summary>Groesser ist keine mod.json (Schutz vor einer riesigen Datei).</summary>
    public const int MaxBytes = 256 * 1024;

    /// <summary><c>game</c>-Kennung, die Floppy Hub in seiner mod.json erwartet (Elios-Katalog).</summary>
    public const string GameId = "floppy-hub";

    public static bool TryParse(string? json, out ModManifest? manifest, out ModProblem problem)
    {
        manifest = null;
        problem = ModProblem.BadJson;
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxBytes) return false;

        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { return false; }
        using var disposeDoc = doc;

        if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
        var root = doc.RootElement;

        if (!root.TryGetProperty("format", out var formatEl) || formatEl.ValueKind != JsonValueKind.Number ||
            !formatEl.TryGetInt32(out var format) || format != 1)
        {
            problem = ModProblem.WrongFormat;
            return false;
        }

        var id = Str(root, "id");
        var name = Str(root, "name");
        var game = Str(root, "game");
        var gameVersion = Str(root, "gameVersion");
        var kind = Str(root, "kind");
        var entry = Str(root, "entry");
        if (id is null || name is null || game is null || gameVersion is null || kind is null || entry is null)
        {
            problem = ModProblem.MissingField;
            return false;
        }

        if (!IsValidId(id)) { problem = ModProblem.BadId; return false; }
        if (!game.Equals(GameId, StringComparison.Ordinal)) { problem = ModProblem.WrongGame; return false; }
        if (!AppVersion.TryParse(gameVersion, out _)) { problem = ModProblem.MissingField; return false; }
        if (!IsSafeRelativePath(entry)) { problem = ModProblem.UnsafePath; return false; }

        var icon = Str(root, "icon");
        if (icon is not null && !IsSafeRelativePath(icon)) { problem = ModProblem.UnsafePath; return false; }

        var options = new List<ModOption>();
        if (root.TryGetProperty("options", out var optionsEl) && optionsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var o in optionsEl.EnumerateArray())
            {
                if (o.ValueKind != JsonValueKind.Object) continue;
                var oid = Str(o, "id");
                var label = Str(o, "label");
                var type = Str(o, "type");
                if (oid is null || label is null || type is null) continue;   // einzelne kaputte Option: ueberspringen, nicht die ganze Datei verwerfen
                var choices = o.TryGetProperty("choices", out var ch) && ch.ValueKind == JsonValueKind.Array
                    ? ch.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList()
                    : [];
                var min = o.TryGetProperty("min", out var mn) && mn.ValueKind == JsonValueKind.Number ? mn.GetDouble() : (double?)null;
                var max = o.TryGetProperty("max", out var mx) && mx.ValueKind == JsonValueKind.Number ? mx.GetDouble() : (double?)null;
                var def = o.TryGetProperty("default", out var d) ? d.Clone() : default;
                options.Add(new ModOption(oid, label, type, choices, min, max, def));
            }
        }

        var permissions = root.TryGetProperty("permissions", out var permEl) && permEl.ValueKind == JsonValueKind.Array
            ? permEl.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.String).Select(p => p.GetString()!).ToList()
            : [];

        manifest = new ModManifest(id, name, Str(root, "version") ?? "", Str(root, "author") ?? "", Str(root, "description") ?? "",
            game, gameVersion, kind, entry, icon, options, permissions);
        problem = ModProblem.None;
        return true;
    }

    /// <summary><c>a</c>-<c>z</c>, <c>0</c>-<c>9</c>, Bindestrich - wie in der Elios-Vorgabe ("gleich dem Ordnernamen").</summary>
    public static bool IsValidId(string id) =>
        id.Length is > 0 and <= 64 && id.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    /// <summary>Kein Steuerzeichen, kein absoluter Pfad, kein "..": die echte Ordner-Eingrenzung prueft <see cref="PathRules.IsUnder"/> zusaetzlich beim Aufloesen.</summary>
    internal static bool IsSafeRelativePath(string path) =>
        path.Length is > 0 and < 260 &&
        !path.Contains("..", StringComparison.Ordinal) &&
        !PathRules.IsRooted(path) &&
        path.All(c => c >= ' ');

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
