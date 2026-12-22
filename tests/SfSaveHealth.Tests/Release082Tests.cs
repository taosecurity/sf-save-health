using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SaveHealth.Rules;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.2: the leftovers of the 0.8.1 reviews. Made-up plugins and saves only.</summary>
public class Release082Tests : IDisposable
{
    public Release082Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    static readonly string Root = OperatingSystem.IsWindows() ? @"D:\Archive" : "/archive";

    /// <summary>A made-up path under <see cref="Root"/>, with this system's separators.</summary>
    static string At(params string[] parts) => Path.Combine([Root, .. parts]);

    [Fact]
    public void Redact_hides_a_name_that_touches_an_underscore_in_a_path_but_not_in_other_text()
    {
        using var d = new TempDir();
        string save = At("Kestrel_saves", "Kestrel_old.sfs"), reports = At("my_Kestrel_reports", "Kestrel_Armor");
        Redact.Enable("check", save, d.File("Kestrel_old.sfs"), "--reports", reports);
        Redact.AddPlayer("Kestrel");

        Assert.Equal($"reading {At("<player>_saves", "<player>_old.sfs")} (816 bytes)", Redact.Apply($"reading {save} (816 bytes)"));
        Assert.Equal("sf-save-health: <player>_old.sfs", Redact.Apply("sf-save-health: Kestrel_old.sfs"));   // the file name alone
        Assert.Equal(At("<player>_saves", "other.sfs"), Redact.Apply(At("Kestrel_saves", "other.sfs")));      // the folder with another file
        Assert.Equal(At("my_<player>_reports", "<player>_Armor", "x.txt"), Redact.Apply(At("my_Kestrel_reports", "Kestrel_Armor", "x.txt")));
        string dollars = At("$$Kestrel_$&", "x.sfs");
        Redact.AddPath(dollars);
        Assert.Equal(At("$$<player>_$&", "x.sfs"), Redact.Apply(dollars));
        // A plugin or an editor ID with the word stays, even when a folder has the same name.
        const string other = "PROBLEM Kestrel_Armor.esm: Kestrel_Quest (Kestrel_Armor.esm:801), Kestrel_Armor";
        Assert.Equal(other, Redact.Apply(other));
        Assert.Equal(At("Data", "Kestrel_Armor.esm"), Redact.Apply(At("Data", "Kestrel_Armor.esm")));
    }

    [Fact]
    public void Redact_hides_such_a_name_in_the_json_report_and_in_the_solo_reports_file_name()
    {
        using var d = new TempDir();
        string folder = Directory.CreateDirectory(Path.Combine(d.Path, "Zo\u00eb_saves")).FullName, save = Path.Combine(folder, "Zo\u00eb_old.sfs");
        File.WriteAllBytes(save, []);
        Redact.Enable("check", save);
        Redact.AddPlayer("Zo\u00eb");
        string json = System.Text.Json.JsonSerializer.Serialize(new { file = "Zo\u00eb_old.sfs", data = Path.Combine(folder, "Data") });
        string sep = OperatingSystem.IsWindows() ? @"\\" : "/";
        Assert.Contains("\"file\":\"<player>_old.sfs\"", Redact.Apply(json));
        Assert.Contains($"{sep}<player>_saves{sep}Data\"", Redact.Apply(json));
        Assert.Equal("_player__old-solo", Redact.FileName("Zo\u00eb_old-solo"));
    }

    [Fact]
    public void Redact_hides_the_user_and_computer_names_that_touch_an_underscore_in_a_path()
    {
        string user = Environment.UserName, computer = Environment.MachineName;
        Assert.True(user.Length >= 2 && computer.Length >= 2 && user != computer, $"the test needs two names, got {user} and {computer}");
        string save = At($"{computer}_saves", $"{user}_old.sfs");
        Redact.Enable("check", save);
        Assert.Equal(At("<computer>_saves", "<user>_old.sfs"), Redact.Apply(save));
        Assert.Equal($"{user}_Quest", Redact.Apply($"{user}_Quest"));
    }

    [Fact]
    public void Redact_still_writes_the_profile_folder_as_a_whole()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.True(profile.Length > 3, "the test needs a profile folder");
        string save = Path.Combine(profile, "Kestrel_saves", "x.sfs");
        Redact.Enable("check", save);
        Redact.AddPlayer("Kestrel");
        Assert.Equal(Path.Combine(OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~", "<player>_saves", "x.sfs"), Redact.Apply(save));
    }

    [Fact]
    public void Redact_hides_a_name_of_one_or_two_letters_in_a_path_only()
    {
        string save = At("Jo", "Save 3 of Jo.sfs");
        Redact.Enable("check", save);
        Redact.AddPlayer("Jo");
        Assert.Equal($"reading {At("<player>", "Save 3 of <player>.sfs")}: Jo and jo stay", Redact.Apply($"reading {save}: Jo and jo stay"));
        Assert.Equal("Jo_Armor.esm: Jo_Quest", Redact.Apply("Jo_Armor.esm: Jo_Quest"));
        Assert.Equal(At("Joan", "x.sfs"), Redact.Apply(At("Joan", "x.sfs")));
    }

    [Fact]
    public void Redact_of_a_one_letter_name_leaves_drive_letters_and_the_games_save_names_alone()
    {
        Redact.Enable("check", @"C:\C\C_1.sfs");
        Redact.AddPlayer("C");
        Assert.Equal(@"reading C:\<player>\<player>_1.sfs, C: and form 0000000C, Plan C", Redact.Apply(@"reading C:\C\C_1.sfs, C: and form 0000000C, Plan C"));

        Redact.Reset();
        // The sex letter, and a number the game puts between underscores.
        string male = At("M", "Save3_0000000AM4D_000024_1_0_4.sfs");
        Redact.Enable("check", male);
        Redact.AddPlayer("M");
        Assert.Equal(At("<player>", "Save3_0000000AM<name>_000024_1_0_4.sfs"), Redact.Apply(male));

        Redact.Reset();
        string one = At("1", "Save3_0000000A_31_000024_1_0_4.sfs");
        Redact.Enable("check", one);
        Redact.AddPlayer("1");
        Assert.Equal(At("<player>", "Save3_0000000A_<name>_000024_1_0_4.sfs"), Redact.Apply(one));
    }

    [Fact]
    public void Redact_covers_the_save_and_the_Data_folder_that_are_not_on_the_command_line()
    {
        using var d = new TempDir();
        string data = Path.Combine(d.Path, "Kestrel_game"), saves = Path.Combine(d.Path, "Kestrel_temp");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(saves);
        string save = Path.Combine(saves, "Kestrel_old.sfs"), log = Path.Combine(d.Path, "x.log");
        File.WriteAllBytes(save, Release081Tests.HeaderOnlySave(152, "Kestrel"));
        Redact.Enable();
        Log.Open(log, toConsole: false);

        var e = Assert.Throws<UserError>(() => SaveContext.Open(save, data, "en"));
        Log.Write($"checked against {data}");
        Log.Close();

        Assert.StartsWith("<player>_old.sfs has header version", Redact.Apply(e.Message));
        string text = File.ReadAllText(log);
        Assert.Contains("<player>_temp", text);
        Assert.Contains("<player>_game", text);
        Assert.DoesNotContain("Kestrel", text);
    }

    /// <summary>A made-up plugin with one quest (800). <paramref name="localized"/>: its names are numbers in a string file.
    /// <paramref name="master"/>: a master added to its header by name only.</summary>
    static void QuestPlugin(string folder, string name, bool localized = false, string? master = null)
    {
        var mod = new StarfieldMod(ModKey.FromFileName(name), StarfieldRelease.Starfield);
        mod.Quests.Add(new Quest(new FormKey(mod.ModKey, 0x800), StarfieldRelease.Starfield) { EditorID = "MadeUpQuest", Name = "Abc" });
        string path = Path.Combine(folder, name);
        mod.WriteToBinary(path);
        if (master is not null)
            Release081Tests.AddHeaderField(path, [.. "MAST"u8, .. BitConverter.GetBytes((ushort)(master.Length + 1)),
                .. System.Text.Encoding.ASCII.GetBytes(master + "\0"), .. "DATA"u8, 8, 0, .. new byte[8]]);
        if (!localized) return;
        byte[] bytes = File.ReadAllBytes(path);
        bytes[8] |= 0x80;   // the header's Localized flag; the name's four bytes now read as a string number
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>A made-up save with a running quest of each of these plugins, after S1 to S3 read the plugins.</summary>
    static SaveContext Checked(string data, params string[] plugins)
    {
        var ctx = DocumentsDataTests.Context(data, Path.Combine(data, "no-such-folder"), plugins, plugins.Select((p, i) => DocumentsDataTests.RunningQuest(0, p)));
        Structure.Run(ctx, 10);
        return ctx;
    }

    [Fact]
    public void The_text_report_leaves_warnings_about_string_files_to_the_log()
    {
        using var d = new TempDir();
        string log = Path.Combine(d.Path, "x.log");
        QuestPlugin(d.Path, "MadeUpTown.esm", localized: true);                        // no string file
        QuestPlugin(d.Path, "MadeUpCity.esm", localized: true);                        // a damaged one
        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(d.Path, "Strings")).FullName, "MadeUpCity_en.strings"), [255, 255, 255, 0, 0, 0, 0, 0]);
        QuestPlugin(d.Path, "MadeUpPatch.esm", master: "GoneMaster.esm");
        var ctx = Checked(d.Path, "MadeUpTown.esm", "MadeUpCity.esm", "MadeUpPatch.esm");
        Assert.Equal(3, ctx.Game.Warnings.Count);

        Log.Open(log, toConsole: false);
        string text = Report.Text(ctx, []);
        Log.Close();

        // Fails too when the plugin reader words these warnings in another way.
        Assert.Equal(["WARNING reading plugins: MadeUpPatch.esm: master GoneMaster.esm isn't in the Data folder; counted as a full plugin"],
            text.Split(Environment.NewLine).Where(l => l.Contains("WARNING")));
        string logged = File.ReadAllText(log);
        Assert.Contains("plugin data: MadeUpTown.esm: no MadeUpTown_en.strings", logged);
        Assert.Contains("plugin data: MadeUpCity.esm: can't read MadeUpCity_en.strings", logged);
    }

    [Fact]
    public void Check_json_lists_the_plugin_warnings_without_those_about_string_files()
    {
        using var d = new TempDir();
        QuestPlugin(d.Path, "MadeUpTown.esm", localized: true);
        QuestPlugin(d.Path, "MadeUpPatch.esm", master: "Kestrel.esm");
        var ctx = Checked(d.Path, "MadeUpTown.esm", "MadeUpPatch.esm");

        static string?[] Warnings(string json) =>
            [.. System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("pluginWarnings").EnumerateArray().Select(w => w.GetString())];
        string json = Report.Json(ctx, []);
        Assert.Equal(["MadeUpPatch.esm: master Kestrel.esm isn't in the Data folder; counted as a full plugin"], Warnings(json));
        Assert.Equal(0, System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("exitCode").GetInt32());
        Assert.Empty(Warnings(Report.Json(Checked(d.Path, "MadeUpTown.esm"), [])));

        Redact.Enable();
        Redact.AddPlayer("Kestrel");
        Assert.Equal(["MadeUpPatch.esm: master <player>.esm isn't in the Data folder; counted as a full plugin"], Warnings(Redact.Apply(json)));
    }

    [Fact]
    public void Solo_lists_the_plugin_warnings_of_both_saves_once()
    {
        using var d = new TempDir();
        QuestPlugin(d.Path, "MadeUpTown.esm", localized: true);
        QuestPlugin(d.Path, "MadeUpPatch.esm", master: "GoneMaster.esm");
        QuestPlugin(d.Path, "MadeUpBefore.esm", master: "GoneMaster.esm");
        QuestPlugin(d.Path, "MadeUpAfter.esm", master: "GoneMaster.esm");
        Solo.Side Side(params string[] plugins)
        {
            var ctx = Checked(d.Path, plugins);
            return new Solo.Side(ctx, [], [], Bloat.Measure(ctx));
        }

        var o = Solo.Compare("made up", Side("MadeUpTown.esm", "MadeUpPatch.esm", "MadeUpBefore.esm"), Side("MadeUpTown.esm", "MadeUpPatch.esm", "MadeUpAfter.esm"), 10);

        string[] expected = [.. new[] { "MadeUpPatch.esm", "MadeUpBefore.esm", "MadeUpAfter.esm" }
            .Select(p => $"WARNING reading plugins: {p}: master GoneMaster.esm isn't in the Data folder; counted as a full plugin")];
        Assert.Equal(expected, o.Text.Split(Environment.NewLine).Where(l => l.Contains("WARNING")));
        Assert.Equal(expected, o.FullText.Split(Environment.NewLine).Where(l => l.Contains("WARNING")));
        Assert.Equal((0, "Healthy: nothing new to worry about in the after save."), (o.ExitCode, o.Verdict));
    }

    [Fact]
    public void The_fix_for_a_refused_read_starts_with_the_access_rights_and_for_a_file_in_use_with_the_program()
    {
        string refused = IoErrors.Unreadable("the plugin folder", At("Data"), new UnauthorizedAccessException("denied")).Fix;
        Assert.StartsWith("check that you may read the plugin folder (its access rights)", refused);
        Assert.Contains("close any program that uses it", refused);
        string inUse = IoErrors.Unreadable("the plugins file", At("Plugins.txt"), new IOException("in use")).Fix;
        Assert.StartsWith("if the plugins file is in use by another program", inUse);
        Assert.Contains("check that you may read it", inUse);
    }

    [Theory]
    [InlineData(26, 153, "load it in the current game")]
    [InlineData(27, 152, "load it in the current game")]
    [InlineData(28, 152, "load it in the current game")]
    [InlineData(28, 153, "the game has probably been updated")]
    public void The_version_error_looks_at_the_header_version_too(uint header, byte version, string fix)
    {
        using var d = new TempDir();
        string save = d.File("made up.sfs", Release081Tests.HeaderOnlySave(version, "Kestrel", header));
        var e = Assert.Throws<UserError>(() => SaveContext.Open(save, d.Path, "en"));
        Assert.StartsWith($"made up.sfs has header version {header}, save version {version}", e.Message);
        Assert.Contains(fix, e.Fix);
    }
}
