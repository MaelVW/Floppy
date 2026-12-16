using System.Text;
using System.Text.Json;

namespace Floppy.Core.Mods;

/// <summary>
/// Der Zustand, den eine <c>tab</c>-Erweiterung in ihrem eigenen Ordner ablegt (Notizfeld-Text, Haken-Stellung, ...) -
/// bewusst eine einzige flache JSON-Datei, kein Programmcode. Fehlt die Datei oder ist sie kaputt, gilt einfach "leer":
/// die Zustandsdatei ist eine Bequemlichkeit, kein Grund, eine Erweiterung abzulehnen.
/// </summary>
public static class ModState
{
    public const string FileName = "zustand.json";
    public const int MaxBytes = 256 * 1024;

    public static IReadOnlyDictionary<string, JsonElement> Load(string modFolder)
    {
        try
        {
            var path = Path.Combine(modFolder, FileName);
            if (!File.Exists(path)) return new Dictionary<string, JsonElement>();
            var info = new FileInfo(path);
            if (info.Length > MaxBytes) return new Dictionary<string, JsonElement>();

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return new Dictionary<string, JsonElement>();

            var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var prop in doc.RootElement.EnumerateObject()) map[prop.Name] = prop.Value.Clone();
            return map;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Dictionary<string, JsonElement>();
        }
    }

    /// <summary>
    /// Schreibt die Zustandsdatei neu (ersetzt den alten Inhalt vollstaendig). <paramref name="values"/>: nur <see cref="string"/>
    /// und <see cref="bool"/>. Von Hand zusammengesetzt statt ueber <c>JsonSerializer.Serialize</c> - der braucht fuer einen
    /// <c>object</c>-Wertetyp Reflektion, und Floppy.Core muss AOT-tauglich bleiben (<c>IsAotCompatible</c> im csproj).
    /// </summary>
    public static bool TrySave(string modFolder, IReadOnlyDictionary<string, object> values)
    {
        try
        {
            FloppyPaths.EnsureDirectory(modFolder);
            var path = Path.Combine(modFolder, FileName);
            var sb = new StringBuilder("{");
            var first = true;
            foreach (var (key, value) in values)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(Escape(key)).Append("\":");
                sb.Append(value switch
                {
                    bool b => b ? "true" : "false",
                    string s => "\"" + Escape(s) + "\"",
                    _ => "null",
                });
            }
            sb.Append('}');
            File.WriteAllText(path, sb.ToString());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Escape(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }
}
