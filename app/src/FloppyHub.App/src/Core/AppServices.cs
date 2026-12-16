using Floppy.Core;
using Godot;

namespace FloppyHub.App.Core;

/// <summary>Alles, was die Oberflaeche an Daten und Regeln braucht - einmal erzeugt beim Start.</summary>
public sealed class AppServices
{
    private AppServices(AppArgs args, FloppyPaths paths)
    {
        Args = args;
        Paths = paths;
        Options = paths.LoadOptions(out var problem);
        OptionsProblem = problem;
        Settings = AppSettings.Load(paths.AppSettingsFile);
        Trust = new TrustStore(paths.TrustFile);
        Log = new LogFile(paths.ResolveLogFile(Options), Options.LogMaxKb);
        DriveRoot = args.Drive ?? Options.DriveRoot;
        WatchedRoots = args.Drive is not null
            ? [DriveRoot]
            : new[] { DriveRoot }.Concat(Options.ExtraDriveRoots).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public AppArgs Args { get; }
    public FloppyPaths Paths { get; }
    public FloppyOptions Options { get; private set; }
    public string? OptionsProblem { get; }
    public AppSettings Settings { get; }
    public TrustStore Trust { get; }
    public LogFile Log { get; }

    /// <summary>Das Hauptlaufwerk, das die meisten Ansichten (Diskette, Bespielen, Chat, ...) zeigen (Standard A:\).</summary>
    public string DriveRoot { get; }

    /// <summary>
    /// Alle Laufwerke, die der Motor fuer diese App ueberwacht: <see cref="DriveRoot"/> plus die
    /// gewaehlten Extras (siehe <see cref="FloppyOptions.ExtraDriveLetters"/>). Nur fuer die
    /// Rueckfrage bei einer neuen Diskette gebraucht - die restlichen Ansichten bleiben bei DriveRoot.
    /// </summary>
    public IReadOnlyList<string> WatchedRoots { get; }

    /// <summary>Testbetrieb (Bildschirmfoto): nichts dauerhaft veraendern.</summary>
    public bool ReadOnlyMode => Args.Screenshot is not null;

    public static AppServices Create(AppArgs args)
    {
        var home = args.Home ?? DefaultHome();
        return new AppServices(args, new FloppyPaths(home, args.UserData));
    }

    public void SaveSettings()
    {
        if (ReadOnlyMode) return;
        try { Settings.Save(Paths.AppSettingsFile); }
        catch (Exception ex) { GD.PushWarning($"Einstellungen nicht gespeichert: {ex.Message}"); }
    }

    public LaunchPlanner Planner => new(Options);

    private Services.ChatService? _chat;

    /// <summary>Chat (lebt so lange wie die App, auch wenn die Oberflaeche neu gebaut wird).</summary>
    public Services.ChatService Chat => _chat ??= new Services.ChatService(this);

    private Services.UpdateService? _updates;

    /// <summary>Prueft einmal pro Start im Hintergrund auf ein neueres Release.</summary>
    public Services.UpdateService Updates => _updates ??= new Services.UpdateService(this);

    private IReadOnlyList<Floppy.Core.Mods.LoadedMod>? _mods;

    /// <summary>
    /// Geladene <c>tab</c>-Erweiterungen (Elios-Format). Wird einmal beim ersten Zugriff eingelesen; uebersprungene
    /// Erweiterungen landen als Warnung im Log, nie als Absturz - siehe <see cref="Floppy.Core.Mods.ModLoader"/>.
    /// </summary>
    public IReadOnlyList<Floppy.Core.Mods.LoadedMod> Mods => _mods ??= LoadMods();

    private IReadOnlyList<Floppy.Core.Mods.LoadedMod> LoadMods()
    {
        var version = (string)Godot.ProjectSettings.GetSetting("application/config/version");
        var result = Floppy.Core.Mods.ModLoader.Scan(Paths.ModsDir, version);
        foreach (var problem in result.Problems)
            Log.Write(LogLevel.Warn, $"Erweiterung \"{problem.FolderName}\" uebersprungen ({problem.Problem}){(problem.Detail is null ? "" : ": " + problem.Detail)}.");
        return result.Tabs;
    }

    private static string DefaultHome()
    {
        // Exportierte App: Ordner der FloppyHub.exe. Im Editor: Projektordner (zum Testen).
        if (OS.HasFeature("editor")) return ProjectSettings.GlobalizePath("res://");
        return System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";
    }
}
