using Floppy.Core;
using Floppy.Core.Mods;
using FloppyHub.App.Skin;
using Godot;

namespace FloppyHub.App.Art;

/// <summary>
/// Icon einer <c>tab</c>-Erweiterung (Elios-Modding): die eigene <c>icon.png</c> aus ihrem Ordner, wenn vorhanden und
/// echt - sonst der Platzhalter <c>"mod"</c> aus <see cref="IconForge"/>. Wie bei den Steam-Covern (<see
/// cref="FloppyHub.App.Services.CoverCache"/>): fremde Bilddatei, also erst die Signatur pruefen und eine Groesse
/// deckeln, bevor sie geladen wird.
/// </summary>
public static class ModIcon
{
    private const int MaxBytes = 512 * 1024;

    /// <param name="logical">Logische Zielgroesse in Pixeln (32 fuer die Werkzeugleiste, wie die IconForge-Icons dort).</param>
    public static Texture2D Load(LoadedMod mod, int logical = 32)
    {
        var image = TryLoadCustom(mod);
        if (image is null) return Icons.Get("mod", logical / 32f);

        var physical = Mathf.Max(1, Mathf.CeilToInt(logical * UiScale.Factor));
        if (image.GetWidth() != physical || image.GetHeight() != physical)
            image.Resize(physical, physical, Image.Interpolation.Lanczos);

        var texture = ImageTexture.CreateFromImage(image);
        texture.SetSizeOverride(new Vector2I(logical, logical));
        return texture;
    }

    private static Image? TryLoadCustom(LoadedMod mod)
    {
        if (mod.Manifest.Icon is not { Length: > 0 } icon) return null;
        try
        {
            var path = Path.Combine(mod.FolderPath, icon);
            if (!PathRules.IsUnder(path, mod.FolderPath) || !File.Exists(path)) return null;

            var info = new FileInfo(path);
            if (info.Length is 0 or > MaxBytes) return null;

            var bytes = File.ReadAllBytes(path);
            if (bytes is not [0x89, 0x50, 0x4E, 0x47, ..]) return null;   // nur echte PNGs (Signatur)

            var image = new Image();
            return image.LoadPngFromBuffer(bytes) == Error.Ok ? image : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
