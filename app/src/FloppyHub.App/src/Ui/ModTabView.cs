using Floppy.Core;
using Floppy.Core.Mods;
using FloppyHub.App.Core;
using Godot;

namespace FloppyHub.App.Ui;

/// <summary>
/// Reiter einer Erweiterung vom Typ <c>tab</c> (Elios-Modding): baut die Oberflaeche rein aus der deklarativen
/// <c>tab.json</c> auf (siehe <see cref="TabEntryFile"/>) - eine Erweiterung liefert nie Code, nur diese paar
/// Bausteine. Persistente Felder (Notizfeld, Haken) laden ihren Stand einmal beim Aufbau; gespeichert wird nur auf
/// ausdruecklichen Knopfdruck (<c>action: "save"</c>), damit ein Tabwechsel nie unbemerkt etwas verwirft oder ueberschreibt.
/// </summary>
public partial class ModTabView : ViewBase
{
    // Kein eigener Konstruktor mit Parametern: Godot braucht fuer jeden Knoten einen parameterlosen (wie bei
    // RetroDialog/CrtOverlay/LcdCounter). Die Erweiterung wird daher wie Host bei ViewBase erst mit SetMod()
    // nachgereicht, vor Init()/Build().
    private LoadedMod _mod = null!;
    private readonly Dictionary<string, TextEdit> _textAreas = new();
    private readonly Dictionary<string, CheckBox> _checkBoxes = new();

    public void SetMod(LoadedMod mod) => _mod = mod;

    public override string Key => "mod-" + _mod.Manifest.Id;

    protected override void Build()
    {
        var state = ModState.Load(_mod.FolderPath);
        var body = Ui.VBox(8);

        body.AddChild(Ui.Label(_mod.Manifest.Name, "TitleLabel", wrap: true));
        if (_mod.Manifest.Description.Length > 0) body.AddChild(Ui.Dim(_mod.Manifest.Description, wrap: true));

        if (_mod.Tab.Elements.Count == 0)
            body.AddChild(Ui.Dim(Loc.T("MOD_EMPTY"), wrap: true));

        foreach (var element in _mod.Tab.Elements)
            body.AddChild(BuildElement(element, state));

        AddChild(body);
    }

    private Control BuildElement(TabElement element, IReadOnlyDictionary<string, System.Text.Json.JsonElement> state) => element.Type switch
    {
        "text" => Ui.Label(element.Value ?? "", wrap: true),
        "textarea" => BuildTextArea(element, state),
        "checkbox" => BuildCheckBox(element, state),
        "button" => Ui.Button(element.Label ?? "", null, () => RunAction(element.Action!)),
        _ => new Control(),   // kommt nicht vor (TabEntryFile liess unbekannte Bausteine schon aussen vor) - nur zur Sicherheit
    };

    private Control BuildTextArea(TabElement element, IReadOnlyDictionary<string, System.Text.Json.JsonElement> state)
    {
        var text = new TextEdit
        {
            PlaceholderText = element.Placeholder ?? "",
            CustomMinimumSize = new Vector2(0, Math.Clamp(element.Rows ?? 6, 2, 40) * 22),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
        }.Expand(vertical: true);
        if (state.TryGetValue(element.Id!, out var saved) && saved.ValueKind == System.Text.Json.JsonValueKind.String)
            text.Text = saved.GetString() ?? "";
        _textAreas[element.Id!] = text;
        return text;
    }

    private Control BuildCheckBox(TabElement element, IReadOnlyDictionary<string, System.Text.Json.JsonElement> state)
    {
        var box = new CheckBox { Text = element.Label };
        if (state.TryGetValue(element.Id!, out var saved) && saved.ValueKind == System.Text.Json.JsonValueKind.True) box.ButtonPressed = true;
        _checkBoxes[element.Id!] = box;
        return box;
    }

    private void RunAction(string action)
    {
        if (action != "save") return;   // TabEntryFile liess schon beim Laden nur bekannte Aktionen durch

        var values = new Dictionary<string, object>();
        foreach (var (id, box) in _textAreas) values[id] = box.Text;
        foreach (var (id, box) in _checkBoxes) values[id] = box.ButtonPressed;

        if (Host.Services.ReadOnlyMode) return;   // Vorschau (Bildschirmfoto): nichts dauerhaft veraendern
        if (ModState.TrySave(_mod.FolderPath, values))
        {
            Host.Services.Log.Write(LogLevel.Ok, $"Erweiterung \"{_mod.Manifest.Id}\": gespeichert.");
            Host.SetStatusMessage(Loc.T("MOD_SAVED", _mod.Manifest.Name), "ok");
        }
        else
        {
            Host.Services.Log.Write(LogLevel.Error, $"Erweiterung \"{_mod.Manifest.Id}\": Speichern fehlgeschlagen.");
            Host.SetStatusMessage(Loc.T("MOD_SAVE_FAILED", _mod.Manifest.Name), "error");
        }
    }
}
