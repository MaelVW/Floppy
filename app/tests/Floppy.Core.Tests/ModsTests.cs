using Floppy.Core.Mods;

namespace Floppy.Core.Tests;

public class ModManifestTests
{
    private const string Valid = """
        {
          "format": 1,
          "id": "notizen",
          "name": "Notizen",
          "version": "1.0.0",
          "author": "Tom",
          "description": "Ein Reiter fuer schnelle Notizen.",
          "game": "floppy-hub",
          "gameVersion": "3.2.0",
          "kind": "tab",
          "entry": "tab.json",
          "icon": "icon.png",
          "options": [
            { "id": "farbe", "label": "Farbe", "type": "choice", "choices": ["hell", "dunkel"], "default": "dunkel" }
          ],
          "permissions": []
        }
        """;

    [Fact]
    public void Parses_a_well_formed_manifest()
    {
        Assert.True(ModManifestFile.TryParse(Valid, out var m, out var problem));
        Assert.Equal(ModProblem.None, problem);
        Assert.Equal("notizen", m!.Id);
        Assert.Equal("Notizen", m.Name);
        Assert.Equal("floppy-hub", m.Game);
        Assert.Equal("tab", m.Kind);
        Assert.Equal("tab.json", m.Entry);
        Assert.Equal("icon.png", m.Icon);
        var option = Assert.Single(m.Options);
        Assert.Equal("farbe", option.Id);
        Assert.Equal(["hell", "dunkel"], option.Choices);
        Assert.Empty(m.Permissions);
    }

    [Fact]
    public void Icon_is_optional()
    {
        var json = Valid.Replace("\"icon\": \"icon.png\",", "");
        Assert.True(ModManifestFile.TryParse(json, out var m, out _));
        Assert.Null(m!.Icon);
    }

    [Fact]
    public void A_single_bad_option_is_skipped_not_the_whole_file()
    {
        var json = Valid.Replace(
            "\"options\": [\n            { \"id\": \"farbe\", \"label\": \"Farbe\", \"type\": \"choice\", \"choices\": [\"hell\", \"dunkel\"], \"default\": \"dunkel\" }\n          ],",
            "\"options\": [ { \"id\": \"ohne-label\" }, { \"id\": \"farbe\", \"label\": \"Farbe\", \"type\": \"choice\" } ],");
        Assert.True(ModManifestFile.TryParse(json, out var m, out _));
        Assert.Equal(["farbe"], m!.Options.Select(o => o.Id));
    }

    [Theory]
    [InlineData("\"format\": 1,", "\"format\": 2,", ModProblem.WrongFormat)]
    [InlineData("\"format\": 1,", "", ModProblem.WrongFormat)]
    [InlineData("\"game\": \"floppy-hub\",", "\"game\": \"ki-nexus\",", ModProblem.WrongGame)]
    [InlineData("\"id\": \"notizen\",", "\"id\": \"Notizen!\",", ModProblem.BadId)]
    [InlineData("\"gameVersion\": \"3.2.0\",", "\"gameVersion\": \"komplett-falsch\",", ModProblem.MissingField)]
    [InlineData("\"entry\": \"tab.json\",", "\"entry\": \"../../geheim.txt\",", ModProblem.UnsafePath)]
    [InlineData("\"entry\": \"tab.json\",", "\"entry\": \"C:\\\\Windows\\\\win.ini\",", ModProblem.UnsafePath)]
    [InlineData("\"icon\": \"icon.png\",", "\"icon\": \"../icon.png\",", ModProblem.UnsafePath)]
    [InlineData("\"name\": \"Notizen\",", "", ModProblem.MissingField)]
    public void Rejects_bad_manifests_with_the_right_reason(string find, string replace, ModProblem expected)
    {
        var json = Valid.Replace(find, replace);
        Assert.False(ModManifestFile.TryParse(json, out var m, out var problem));
        Assert.Null(m);
        Assert.Equal(expected, problem);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("[1,2,3]")]
    [InlineData("\"nur ein Text\"")]
    [InlineData("kein json")]
    public void Garbage_never_throws_and_returns_false(string? json)
    {
        Assert.False(ModManifestFile.TryParse(json, out var m, out _));
        Assert.Null(m);
    }

    [Fact]
    public void An_oversized_manifest_is_rejected()
    {
        Assert.False(ModManifestFile.TryParse(new string(' ', ModManifestFile.MaxBytes + 1), out _, out _));
    }

    [Theory]
    [InlineData("notizen", true)]
    [InlineData("wetter-2", true)]
    [InlineData("a", true)]
    [InlineData("", false)]
    [InlineData("Notizen", false)]      // Grossbuchstabe
    [InlineData("notizen_1", false)]    // Unterstrich nicht erlaubt
    [InlineData("../boese", false)]
    [InlineData("notizen ", false)]
    public void IsValidId_matches_the_spec_pattern(string id, bool valid) =>
        Assert.Equal(valid, ModManifestFile.IsValidId(id));
}

public class TabEntryTests
{
    [Fact]
    public void Parses_the_notes_example_from_the_spec()
    {
        const string json = """
            {
              "title": "Notizen",
              "elements": [
                { "type": "text", "value": "Kurzer Hinweistext." },
                { "type": "textarea", "id": "notiz", "placeholder": "Schreib was...", "rows": 8 },
                { "type": "button", "id": "speichern", "label": "Speichern", "action": "save" }
              ]
            }
            """;
        Assert.True(TabEntryFile.TryParse(json, out var entry));
        Assert.Equal("Notizen", entry!.Title);
        Assert.Equal(3, entry.Elements.Count);
        Assert.Equal("text", entry.Elements[0].Type);
        Assert.Equal("textarea", entry.Elements[1].Type);
        Assert.Equal("notiz", entry.Elements[1].Id);
        Assert.Equal(8, entry.Elements[1].Rows);
        Assert.Equal("button", entry.Elements[2].Type);
        Assert.Equal("save", entry.Elements[2].Action);
    }

    [Fact]
    public void Checkbox_needs_id_and_label()
    {
        Assert.True(TabEntryFile.TryParse("""{"elements":[{"type":"checkbox","id":"an","label":"Beim Start oeffnen"}]}""", out var ok));
        Assert.Single(ok!.Elements);

        Assert.True(TabEntryFile.TryParse("""{"elements":[{"type":"checkbox","label":"Ohne Id"}]}""", out var noId));
        Assert.Empty(noId!.Elements);
    }

    [Fact]
    public void Unknown_element_type_is_skipped_not_fatal()
    {
        const string json = """
            {"elements":[
              {"type":"text","value":"gut"},
              {"type":"script","value":"evil()"},
              {"type":"text","value":"auch gut"}
            ]}
            """;
        Assert.True(TabEntryFile.TryParse(json, out var entry));
        Assert.Equal(2, entry!.Elements.Count);
        Assert.All(entry.Elements, e => Assert.Equal("text", e.Type));
    }

    [Fact]
    public void Button_with_an_unknown_action_is_skipped()
    {
        const string json = """{"elements":[{"type":"button","label":"Loeschen","action":"delete_everything"}]}""";
        Assert.True(TabEntryFile.TryParse(json, out var entry));
        Assert.Empty(entry!.Elements);
    }

    [Fact]
    public void Element_count_is_capped()
    {
        var elements = string.Join(",", Enumerable.Repeat("""{"type":"text","value":"x"}""", TabEntryFile.MaxElements + 20));
        Assert.True(TabEntryFile.TryParse($$"""{"elements":[{{elements}}]}""", out var entry));
        Assert.Equal(TabEntryFile.MaxElements, entry!.Elements.Count);
    }

    [Fact]
    public void Missing_elements_array_is_an_empty_tab_not_a_failure()
    {
        Assert.True(TabEntryFile.TryParse("""{"title":"Leer"}""", out var entry));
        Assert.Empty(entry!.Elements);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[1,2]")]
    public void Garbage_never_throws(string? json) => Assert.False(TabEntryFile.TryParse(json, out _));

    [Fact]
    public void An_oversized_entry_file_is_rejected() =>
        Assert.False(TabEntryFile.TryParse(new string(' ', TabEntryFile.MaxBytes + 1), out _));
}

public class ModStateTests
{
    [Fact]
    public void Round_trips_strings_and_bools()
    {
        using var dir = new TempDisk();
        Assert.True(ModState.TrySave(dir.Root, new Dictionary<string, object> { ["notiz"] = "Hallo \"Welt\"\nzweite Zeile", ["aktiv"] = true }));

        var loaded = ModState.Load(dir.Root);
        Assert.Equal("Hallo \"Welt\"\nzweite Zeile", loaded["notiz"].GetString());
        Assert.True(loaded["aktiv"].GetBoolean());
    }

    [Fact]
    public void Missing_file_is_an_empty_state()
    {
        using var dir = new TempDisk();
        Assert.Empty(ModState.Load(dir.Root));
    }

    [Fact]
    public void Corrupt_or_oversized_file_is_an_empty_state_not_a_crash()
    {
        using var dir = new TempDisk();
        dir.Write(ModState.FileName, "{ kaputt");
        Assert.Empty(ModState.Load(dir.Root));

        dir.Write(ModState.FileName, new string(' ', ModState.MaxBytes + 1));
        Assert.Empty(ModState.Load(dir.Root));
    }

    [Fact]
    public void A_later_save_fully_replaces_the_earlier_one()
    {
        using var dir = new TempDisk();
        ModState.TrySave(dir.Root, new Dictionary<string, object> { ["a"] = "eins", ["b"] = "zwei" });
        ModState.TrySave(dir.Root, new Dictionary<string, object> { ["a"] = "neu" });

        var loaded = ModState.Load(dir.Root);
        Assert.Equal("neu", loaded["a"].GetString());
        Assert.False(loaded.ContainsKey("b"));
    }
}

public class ModLoaderTests
{
    private const string CurrentVersion = "3.2.0";

    private static void WriteMod(TempDisk mods, string id, string manifestExtra = "", string? tabJson = "{}", bool withManifest = true)
    {
        if (withManifest)
            mods.Write($"{id}/mod.json", $$"""
                {
                  "format": 1,
                  "id": "{{id}}",
                  "name": "{{id}}",
                  "game": "floppy-hub",
                  "gameVersion": "1.0.0",
                  "kind": "tab",
                  "entry": "tab.json"
                  {{manifestExtra}}
                }
                """);
        if (tabJson is not null) mods.Write($"{id}/tab.json", tabJson);
    }

    [Fact]
    public void Loads_a_valid_tab_mod_end_to_end()
    {
        using var mods = new TempDisk();
        WriteMod(mods, "notizen", tabJson: """{"title":"Notizen","elements":[{"type":"text","value":"hi"}]}""");

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        var mod = Assert.Single(result.Tabs);
        Assert.Empty(result.Problems);
        Assert.Equal("notizen", mod.Manifest.Id);
        Assert.Equal("Notizen", mod.Tab.Title);
        Assert.Equal(Path.Combine(mods.Root, "notizen").TrimEnd('\\'), mod.FolderPath.TrimEnd('\\'));
    }

    [Fact]
    public void Folder_name_must_match_the_manifest_id()
    {
        using var mods = new TempDisk();
        mods.Write("anders-benannt/mod.json", """
            {"format":1,"id":"notizen","name":"x","game":"floppy-hub","gameVersion":"1.0.0","kind":"tab","entry":"tab.json"}
            """);
        mods.Write("anders-benannt/tab.json", "{}");

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        Assert.Empty(result.Tabs);
        var problem = Assert.Single(result.Problems);
        Assert.Equal(ModProblem.IdMismatch, problem.Problem);
        Assert.Equal("anders-benannt", problem.FolderName);
    }

    [Fact]
    public void A_mod_kind_extension_is_skipped_and_reported_not_crashed_on()
    {
        using var mods = new TempDisk();
        mods.Write("regeln/mod.json", """
            {"format":1,"id":"regeln","name":"x","game":"floppy-hub","gameVersion":"1.0.0","kind":"mod","entry":"werte.json"}
            """);
        mods.Write("regeln/werte.json", "{}");

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        Assert.Empty(result.Tabs);
        Assert.Equal(ModProblem.UnknownKind, Assert.Single(result.Problems).Problem);
    }

    [Fact]
    public void A_mod_that_needs_a_newer_app_is_skipped()
    {
        using var mods = new TempDisk();
        mods.Write("zukunft/mod.json", """
            {"format":1,"id":"zukunft","name":"x","game":"floppy-hub","gameVersion":"99.0.0","kind":"tab","entry":"tab.json"}
            """);
        mods.Write("zukunft/tab.json", "{}");

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        Assert.Empty(result.Tabs);
        Assert.Equal(ModProblem.RequiresNewerApp, Assert.Single(result.Problems).Problem);
    }

    [Fact]
    public void A_missing_entry_file_is_reported_not_crashed_on()
    {
        using var mods = new TempDisk();
        WriteMod(mods, "kaputt", tabJson: null);   // mod.json verweist auf tab.json, die es nicht gibt

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        Assert.Empty(result.Tabs);
        Assert.Equal(ModProblem.UnsafePath, Assert.Single(result.Problems).Problem);
    }

    [Fact]
    public void A_folder_without_mod_json_is_reported_not_crashed_on()
    {
        using var mods = new TempDisk();
        mods.Write("nur-eine-datei.txt", "x");   // keine Erweiterung, nur eine Streudatei im mods-Ordner... als "Ordner" zaehlt das nicht
        WriteMod(mods, "ohne-manifest", withManifest: false);

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        Assert.Empty(result.Tabs);
        Assert.Contains(result.Problems, p => p.FolderName == "ohne-manifest" && p.Problem == ModProblem.MissingField);
    }

    [Fact]
    public void Several_mods_load_independently_one_bad_one_does_not_block_the_good_ones()
    {
        using var mods = new TempDisk();
        WriteMod(mods, "gut-1", tabJson: """{"title":"Eins"}""");
        WriteMod(mods, "boese", withManifest: false);
        WriteMod(mods, "gut-2", tabJson: """{"title":"Zwei"}""");

        var result = ModLoader.Scan(mods.Root, CurrentVersion);

        Assert.Equal(["gut-1", "gut-2"], result.Tabs.Select(t => t.Manifest.Id).Order(StringComparer.Ordinal));
        Assert.Equal(["boese"], result.Problems.Select(p => p.FolderName));
    }

    [Fact]
    public void A_missing_mods_folder_returns_empty_without_throwing()
    {
        var result = ModLoader.Scan(Path.Combine(Path.GetTempPath(), "floppy-mods-weg-" + Guid.NewGuid().ToString("N")), CurrentVersion);
        Assert.Empty(result.Tabs);
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void Mods_aus_folder_next_to_mods_is_never_read()
    {
        // "mods.aus" liegt NEBEN "mods" (Elios verschiebt dorthin) - ein Scan von "mods" darf es nie sehen.
        using var root = new TempDisk();
        var modsAus = Path.Combine(root.Root, "mods.aus", "ausgeschaltet");
        Directory.CreateDirectory(modsAus);
        File.WriteAllText(Path.Combine(modsAus, "mod.json"),
            """{"format":1,"id":"ausgeschaltet","name":"x","game":"floppy-hub","gameVersion":"1.0.0","kind":"tab","entry":"tab.json"}""");
        File.WriteAllText(Path.Combine(modsAus, "tab.json"), "{}");

        var result = ModLoader.Scan(Path.Combine(root.Root, "mods"), CurrentVersion);   // "mods" selbst existiert gar nicht

        Assert.Empty(result.Tabs);
        Assert.Empty(result.Problems);
    }
}
