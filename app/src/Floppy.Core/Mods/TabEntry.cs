using System.Text.Json;

namespace Floppy.Core.Mods;

/// <summary>
/// Ein Baustein in einer Floppy-Hub-<c>tab.json</c> (Floppy Hubs eigenes, bewusst winziges Format fuer die
/// Einstiegsdatei einer Erweiterung vom Typ <c>tab</c> - siehe <see cref="TabEntryFile"/>).
/// </summary>
/// <param name="Type"><c>text</c>, <c>textarea</c>, <c>checkbox</c> oder <c>button</c>.</param>
/// <param name="Id">Schluessel in der Zustandsdatei (bei <c>textarea</c>/<c>checkbox</c>) bzw. Knopfkennung (bei <c>button</c>).</param>
public sealed record TabElement(string Type, string? Id, string? Label, string? Value, string? Placeholder, string? Action, int? Rows);

/// <summary>Die geparste <c>tab.json</c>: ein Titel und eine Liste senkrecht angeordneter Bausteine.</summary>
public sealed record TabEntry(string Title, IReadOnlyList<TabElement> Elements);

/// <summary>
/// Floppy Hubs eigenes Format fuer die <c>entry</c>-Datei einer <c>tab</c>-Erweiterung (die Elios-Vorgabe ueberlaesst das
/// bewusst jedem Spiel: "Was darin steht, legt das Spiel fest"). Reine Daten, kein Code: ein Reiter ist eine kurze Liste
/// aus Text, einem Notizfeld, einer Checkbox und Knoepfen mit einer festen, kleinen Auswahl eingebauter Aktionen - passend
/// zur bisherigen Linie des Projekts ("nichts Ausfuehrbares von aussen", siehe game.txt/library.csv/Levelpakete).
/// </summary>
public static class TabEntryFile
{
    public const int MaxBytes = 64 * 1024;
    public const int MaxElements = 40;

    /// <summary>Knopf-Aktionen, die Floppy Hub kennt. Alles andere wird als unbekannt uebersprungen (siehe <see cref="TryParse"/>).</summary>
    public static readonly IReadOnlyCollection<string> KnownActions = new HashSet<string>(StringComparer.Ordinal) { "save" };

    private static readonly HashSet<string> KnownTypes = new(StringComparer.Ordinal) { "text", "textarea", "checkbox", "button" };

    /// <summary>
    /// Liest die <c>tab.json</c>. Wie bei <see cref="ModManifestFile"/>: alles Fremde kann kaputt oder boesartig sein -
    /// ein einzelner missratener Baustein wird uebersprungen, nur eine unlesbare Datei ergibt insgesamt <c>false</c>.
    /// </summary>
    public static bool TryParse(string? json, out TabEntry? entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxBytes) return false;

        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { return false; }
        using var _ = doc;

        if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
        var root = doc.RootElement;

        var title = root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "";
        var elements = new List<TabElement>();
        if (root.TryGetProperty("elements", out var elementsEl) && elementsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in elementsEl.EnumerateArray().Take(MaxElements))
            {
                if (ParseElement(el) is { } parsed) elements.Add(parsed);
            }
        }

        entry = new TabEntry(title, elements);
        return true;
    }

    private static TabElement? ParseElement(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        var type = Str(el, "type");
        if (type is null || !KnownTypes.Contains(type)) return null;   // unbekannter Baustein: diesen auslassen, der Rest bleibt

        var id = Str(el, "id");
        var label = Str(el, "label");
        var value = Str(el, "value");
        var placeholder = Str(el, "placeholder");
        var action = Str(el, "action");
        var rows = el.TryGetProperty("rows", out var r) && r.ValueKind == JsonValueKind.Number && r.TryGetInt32(out var ri) ? ri : (int?)null;

        switch (type)
        {
            case "text" when value is null: return null;
            case "textarea" when id is null || !ModManifestFile.IsValidId(id): return null;
            case "checkbox" when id is null || !ModManifestFile.IsValidId(id) || label is null: return null;
            case "button" when label is null || action is null || !KnownActions.Contains(action): return null;
        }

        return new TabElement(type, id, label, value, placeholder, action, rows is > 0 and <= 40 ? rows : null);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
