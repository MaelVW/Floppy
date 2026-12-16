using Floppy.Core.Updates;

namespace Floppy.Core.Mods;

/// <summary>Eine geladene, gueltige <c>tab</c>-Erweiterung: ihr Manifest, ihr Ordner und ihr geparster Reiterinhalt.</summary>
public sealed record LoadedMod(ModManifest Manifest, string FolderPath, TabEntry Tab);

/// <summary>Warum eine Erweiterung uebersprungen wurde - fuer das Log, nie fuer einen Absturz.</summary>
public sealed record ModProblemReport(string FolderName, ModProblem Problem, string? Detail);

public sealed record ModScanResult(IReadOnlyList<LoadedMod> Tabs, IReadOnlyList<ModProblemReport> Problems);

/// <summary>
/// Geht durch <c>&lt;Ordner&gt;/mods/*</c> (niemals <c>mods.aus/</c> - das liest laut Elios-Vorgabe kein Spiel) und laedt
/// jede gueltige <c>tab</c>-Erweiterung. Wie beim Steam-Scan: nur lesen, jede kaputte oder boesartige Erweiterung wird
/// uebersprungen und gemeldet, die App stuerzt nie ab.
/// </summary>
public static class ModLoader
{
    public const string ManifestFileName = "mod.json";
    private const int MaxMods = 200;

    public static ModScanResult Scan(string modsRoot, string currentAppVersion)
    {
        var tabs = new List<LoadedMod>();
        var problems = new List<ModProblemReport>();
        if (!AppVersion.TryParse(currentAppVersion, out var current)) return new ModScanResult(tabs, problems);

        List<string> folders;
        try
        {
            folders = Directory.Exists(modsRoot)
                ? Directory.EnumerateDirectories(modsRoot).Order(StringComparer.OrdinalIgnoreCase).Take(MaxMods).ToList()
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ModScanResult(tabs, problems);   // Ordner gerade nicht lesbar: einfach keine Erweiterungen diesmal
        }

        foreach (var folder in folders)
        {
            var name = Path.GetFileName(folder);
            var report = LoadOne(folder, name, current);
            if (report.Mod is not null) tabs.Add(report.Mod);
            else problems.Add(new ModProblemReport(name, report.Problem, report.Detail));
        }
        return new ModScanResult(tabs, problems);
    }

    private readonly record struct LoadOneResult(LoadedMod? Mod, ModProblem Problem, string? Detail);

    private static LoadOneResult LoadOne(string folder, string folderName, AppVersion currentAppVersion)
    {
        string json;
        try
        {
            var manifestPath = Path.Combine(folder, ManifestFileName);
            if (!File.Exists(manifestPath)) return new LoadOneResult(null, ModProblem.MissingField, "keine mod.json");
            var info = new FileInfo(manifestPath);
            if (info.Length > ModManifestFile.MaxBytes) return new LoadOneResult(null, ModProblem.BadJson, "mod.json zu gross");
            json = File.ReadAllText(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new LoadOneResult(null, ModProblem.BadJson, ex.Message);
        }

        if (!ModManifestFile.TryParse(json, out var manifest, out var problem) || manifest is null)
            return new LoadOneResult(null, problem, null);

        if (!manifest.Id.Equals(folderName, StringComparison.Ordinal))
            return new LoadOneResult(null, ModProblem.IdMismatch, $"id \"{manifest.Id}\" != Ordner \"{folderName}\"");

        if (manifest.Kind != ModManifest.TabKind)
            return new LoadOneResult(null, ModProblem.UnknownKind, $"Art \"{manifest.Kind}\" wird (noch) nicht unterstuetzt");

        if (!AppVersion.TryParse(manifest.GameVersion, out var required) || required.IsNewerThan(currentAppVersion))
            return new LoadOneResult(null, ModProblem.RequiresNewerApp, $"braucht Floppy Hub {manifest.GameVersion} oder neuer");

        var entryPath = Path.Combine(folder, manifest.Entry);
        if (!PathRules.IsUnder(entryPath, folder) || !File.Exists(entryPath))
            return new LoadOneResult(null, ModProblem.UnsafePath, $"Einstiegsdatei fehlt: {manifest.Entry}");

        string entryJson;
        try { entryJson = File.ReadAllText(entryPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new LoadOneResult(null, ModProblem.UnsafePath, ex.Message);
        }

        if (!TabEntryFile.TryParse(entryJson, out var tab) || tab is null)
            return new LoadOneResult(null, ModProblem.BadJson, $"Einstiegsdatei nicht lesbar: {manifest.Entry}");

        return new LoadOneResult(new LoadedMod(manifest, folder, tab), ModProblem.None, null);
    }
}
