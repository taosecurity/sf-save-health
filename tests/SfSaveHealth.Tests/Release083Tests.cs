using System.IO.Compression;
using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SfsReader.Tests;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.3: the faults of --redact that it fixes. Made-up plugins and saves only. The Windows user name is this PC's own,
/// because that is the one the tool hides.</summary>
public class Release083Tests : IDisposable
{
    public Release083Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    static readonly string User = Environment.UserName;
    static readonly string Root = OperatingSystem.IsWindows() ? @"D:\Archive" : "/archive";
    static readonly string Home = OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~";

    static string At(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>Character names that hold the Windows user name as a separate word ({0}).</summary>
    public static TheoryData<string> Names => ["{0}_Quinn", "Quinn_{0}", "{0} Quinn", "Quinn {0}", "{0}-Quinn", "Quinn-{0}", "Zo\u00eb {0}"];

    [Theory]
    [MemberData(nameof(Names))]
    public void Redact_hides_the_whole_character_name_when_the_user_name_is_a_word_of_it(string form)
    {
        using var d = new TempDir();
        string player = string.Format(form, User), log = Path.Combine(d.Path, "x.log");
        string save = At($"{player}_saves", player, $"{player}_old.sfs"), hidden = At("<player>_saves", "<player>", "<player>_old.sfs");
        Redact.Enable("check", save);
        Log.Open(log, toConsole: false);
        Log.Write($"reading {save}");
        Redact.AddPlayer(player);
        Log.Write($"parsed: {player}, level 1");
        Log.Close();

        string text = $"{save}: {player}, level 1, user {User}";
        Assert.Equal($"{hidden}: <player>, level 1, user <user>", Redact.Apply(text));
        string json = Redact.Apply(JsonSerializer.Serialize(new { save, player, user = User }));
        Assert.Equal((hidden, "<player>", "<user>"), (Value(json, "save"), Value(json, "player"), Value(json, "user")));
        string logged = File.ReadAllText(log);
        Assert.Contains($"reading {hidden}", logged);
        Assert.Contains("parsed: <player>, level 1", logged);
        Assert.Equal("_player__old-solo", Redact.FileName($"{player}_old-solo"));

        static string? Value(string json, string key) => JsonDocument.Parse(json).RootElement.GetProperty(key).GetString();
    }

    [Fact]
    public void Redact_leaves_plugin_names_form_ids_and_drive_letters_when_the_user_name_is_a_word_of_the_character_name()
    {
        string player = $"{User}_Quinn", save = At(player, "x.sfs");
        Redact.Enable("check", save);
        Redact.AddPlayer(player);
        string other = $@"C: and D:\Data\{player}_Armor.esm: Quinn_Quest ({User}_Armor.esm:801), form 0000000C";
        Assert.Equal(other, Redact.Apply(other));
        Assert.Equal($"{At("<player>", "x.sfs")}: {other}", Redact.Apply($"{save}: {other}"));
    }

    /// <summary>A folder beside the profile folder, with a name that starts with the profile folder's name.</summary>
    [Theory]
    [InlineData("{0}_Quinn", "{0}_Quinn", "<player>")]
    [InlineData("{0} Quinn", "{0} Quinn", "<player>")]
    [InlineData("{0}-Quinn", "{0}-Quinn", "<player>")]
    [InlineData("Kestrel", "{0}_Kestrel", "<user>_<player>")]
    public void Redact_hides_a_name_in_a_folder_that_starts_with_the_profile_folders_name(string playerForm, string folderForm, string hidden)
    {
        string? old = Environment.GetEnvironmentVariable("HOME");
        string profile = At("home", User), save = At("home", string.Format(folderForm, User), "x.sfs");
        try
        {
            Environment.SetEnvironmentVariable("HOME", profile);
            Redact.Enable("check", save);
            Redact.AddPlayer(string.Format(playerForm, User));
            Assert.Equal(At("home", hidden, "x.sfs"), Redact.Apply(save));
            Assert.Equal(At("home", hidden, "x.sfs"), JsonSerializer.Deserialize<string>(Redact.Apply(JsonSerializer.Serialize(save))));
            Assert.Equal(Path.Combine(Home, "Saves", "x.sfs"), Redact.Apply(Path.Combine(profile, "Saves", "x.sfs")));
            Assert.Equal($"{Home}_other and {Home}2", Redact.Apply($"{profile}_other and {profile}2"));   // not a folder of this run
        }
        finally { Environment.SetEnvironmentVariable("HOME", old); }
    }

    /// <summary>Only a folder right beside the profile folder is hidden before it. Anywhere else the longest part comes first,
    /// and a folder above the profile folder doesn't stop it from being hidden.</summary>
    [Fact]
    public void Redact_hides_a_folder_that_starts_with_the_profile_folders_name_early_only_beside_the_profile_folder()
    {
        string? old = Environment.GetEnvironmentVariable("HOME");
        string above = $"{User}_home", profile = At(above, User), ends = At($"Kestrel_2 {User}_Kestrel", $"{User}_Kestrel", "x.sfs");
        string save = Path.Combine(profile, "Saves", "x.sfs"), beside = At(above, $"{User}_Kestrel", "x.sfs");
        try
        {
            Environment.SetEnvironmentVariable("HOME", profile);
            Redact.Enable("solo", ends, save, beside);
            Redact.AddPlayer("Kestrel");
            foreach (var (path, hidden) in new[] { (ends, At("<player>_2 <user>_<player>", "<user>_<player>", "x.sfs")), (save, Path.Combine(Home, "Saves", "x.sfs")),
                (beside, At("<user>_home", "<user>_<player>", "x.sfs")) })
            {
                Assert.Equal(hidden, Redact.Apply(path));
                Assert.Equal(hidden, JsonSerializer.Deserialize<string>(Redact.Apply(JsonSerializer.Serialize(path))));
            }
        }
        finally { Environment.SetEnvironmentVariable("HOME", old); }
    }

    /// <summary>The profile folder isn't always named like the Windows user (sam.CONTOSO for sam in a domain, or a renamed
    /// account). No part of its name shows in the paths of the run.</summary>
    [Theory]
    [InlineData("{0}.CONTOSO")]
    [InlineData("Samke")]
    public void Redact_hides_the_profile_folders_name_when_it_is_not_the_user_name(string form)
    {
        string? old = Environment.GetEnvironmentVariable("HOME");
        string name = string.Format(form, User), profile = At("home", name);
        (string Path, string Hidden)[] paths = [.. new[] { "_", " ", "-" }.Select(s => (At("home", $"{name}{s}Kestrel", "x.sfs"), At("home", $"<user>{s}<player>", "x.sfs"))),
            (At("other", name, "x.sfs"), At("other", "<user>", "x.sfs")), (Path.Combine(profile, "x.sfs"), Path.Combine(Home, "x.sfs"))];
        try
        {
            Environment.SetEnvironmentVariable("HOME", profile);
            Redact.Enable(["check", .. paths.Select(p => p.Path)]);
            Redact.AddPlayer("Kestrel");
            foreach (var (path, hidden) in paths)
            {
                Assert.Equal(hidden, Redact.Apply(path));
                Assert.Equal(hidden, JsonSerializer.Deserialize<string>(Redact.Apply(JsonSerializer.Serialize(path))));
            }
        }
        finally { Environment.SetEnvironmentVariable("HOME", old); }
    }

    /// <summary>check --json --redact hides the same as the text report. JSON writes + ' line breaks and letters such as \u00e9 as codes,
    /// which must neither keep a name from being seen nor make a part of a word look like a name; a character called like a
    /// field (Title) must not rename it. Runs the whole program on a made-up save that lists a missing plugin.</summary>
    [Theory]
    [InlineData("Kestrel", "Rick+Kestrel.esm", "Rick+<player>.esm")]
    [InlineData("Kestrel", "the 'Kestrel' \u201CKestrel\u201D.esm", "the '<player>' \u201C<player>\u201D.esm")]
    [InlineData("Kestrel", "Ship pack\nKestrel", "Ship pack\n<player>")]
    [InlineData("Kestrel", "Ship pack\tKestrel", "Ship pack\t<player>")]
    [InlineData("Kestrel", "Caf\u00e9Kestrel.esm", "Caf\u00e9Kestrel.esm")]
    [InlineData("\u0432\u0430\u043d", "\u0414\u0438\u0432\u0430\u043d.esm", "\u0414\u0438\u0432\u0430\u043d.esm")]
    [InlineData("Caf", "Caf\u00e9.esm", "Caf\u00e9.esm")]
    [InlineData("Title", "MadeUpGone.esm", "MadeUpGone.esm")]
    public void Json_redact_hides_the_same_names_as_the_text_report(string player, string plugin, string shown)
    {
        using var d = new TempDir();
        string data = Directory.CreateDirectory(Path.Combine(d.Path, "Data")).FullName, save = d.File("x.sfs", Save(player, 1, plugin));
        new StarfieldMod(ModKey.FromFileName("Starfield.esm"), StarfieldRelease.Starfield).WriteToBinary(Path.Combine(data, "Starfield.esm"));
        Assert.Contains($"full plugin missing: {shown}", Run("check", save, "--data", data, "--redact"));
        string json = Run("check", save, "--data", data, "--redact", "--json");
        var titles = JsonDocument.Parse(json).RootElement.GetProperty("rules").EnumerateArray()
            .SelectMany(r => r.GetProperty("Findings").EnumerateArray()).Select(f => f.GetProperty("Title").GetString());
        Assert.Contains($"full plugin missing: {shown}", titles);
        Assert.Equal(shown.Contains("<player>"), json.Contains("<player>"));   // the placeholder is not written as a code
        // --redact keeps the layout: the same number of lines as without it.
        Assert.Equal(Run("check", save, "--data", data, "--json").Split('\n').Length, json.Split('\n').Length);
    }

    /// <summary>The log names a plugin that isn't installed as the list writes it. In lower case, a character's name in it stayed
    /// readable.</summary>
    [Fact]
    public void Redact_hides_the_character_name_in_the_logs_line_for_a_plugin_that_is_not_installed()
    {
        using var d = new TempDir();
        string data = Directory.CreateDirectory(Path.Combine(d.Path, "Data")).FullName, log = Path.Combine(d.Path, "x.log");
        new StarfieldMod(ModKey.FromFileName("Starfield.esm"), StarfieldRelease.Starfield).WriteToBinary(Path.Combine(data, "Starfield.esm"));
        string save = d.File("x.sfs", Save("Kestrel", 1)), list = d.File("Plugins.txt", "*Kestrel Armor.esm\r\n"u8.ToArray());
        Run("check", save, "--data", data, "--plugins", list, "--redact", "--log", log);
        string logged = File.ReadAllText(log);
        Assert.Contains("M2 <player> Armor.esm: active in the list, not in Data", logged);
        Assert.DoesNotContain("kestrel", logged, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Only a character's name of one or two letters stays next to an underscore in a save name the game wrote. The
    /// profile folder's name stands in for a user name of two letters, because a test can't choose the user name.</summary>
    [Fact]
    public void Redact_hides_a_user_name_of_two_letters_next_to_a_save_name()
    {
        string? old = Environment.GetEnvironmentVariable("HOME");
        const string Game = "Save3_143C1F9EM4B657374726563_000038_1", Shown = "Save3_143C1F9EM<name>_000038_1";
        string[] saves = [At("saves", $"Jo_{Game}.sfs"), At("saves", $"{Game}_Jo.sfs"), At($"Jo_{Game}", "x.sfs")];
        try
        {
            Environment.SetEnvironmentVariable("HOME", At("home", "Jo"));
            Redact.Enable(["check", .. saves]);
            Redact.AddPlayer("Al");
            Assert.Equal([At("saves", $"<user>_{Shown}.sfs"), At("saves", $"{Shown}_<user>.sfs"), At($"<user>_{Shown}", "x.sfs")], saves.Select(Redact.Apply));
        }
        finally { Environment.SetEnvironmentVariable("HOME", old); }
    }

    /// <summary>A made-up save that the whole program can read. <paramref name="step"/> makes two saves differ.</summary>
    static byte[] Save(string player, int step, params string[] more) =>
        SaveFile(new FakeSave { Player = player, Full = ["Starfield.esm", .. more], Light = [], Medium = [], Experience = step });

    /// <summary>The bytes of a save file that holds this made-up save in one stored chunk.</summary>
    internal static byte[] SaveFile(FakeSave save)
    {
        byte[] inner = save.Build();
        byte[] outer = [.. "BCPS"u8, .. BitConverter.GetBytes(1u), .. BitConverter.GetBytes(0x48L), .. new byte[8], .. BitConverter.GetBytes(0x100L),
            .. BitConverter.GetBytes((long)inner.Length), .. new byte[8], .. BitConverter.GetBytes(0x40000u), .. new byte[4], .. BitConverter.GetBytes(16u),
            .. new byte[8], .. "ZIP "u8, .. BitConverter.GetBytes(inner.Length)];
        return [.. outer, .. new byte[0x100 - outer.Length], .. inner, .. new byte[15 - (inner.Length + 15) % 16]];
    }

    /// <summary>Runs the whole program as the command line does, and gives what it printed.</summary>
    static string Run(params string[] args)
    {
        Redact.Reset();
        var (output, error) = (Console.Out, Console.Error);
        var text = new StringWriter();
        Console.SetOut(text);
        Console.SetError(text);
        try
        {
            object? code = typeof(Redact).Assembly.EntryPoint!.Invoke(null, [args]);
            Assert.True(code is 0 or 1 or 2, $"exit {code}: {text}");
        }
        finally { Console.SetOut(output); Console.SetError(error); }
        return text.ToString();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Solo_redact_never_replaces_another_characters_report(bool asZip)
    {
        using var d = new TempDir();
        string data = Directory.CreateDirectory(Path.Combine(d.Path, "Data")).FullName, reports = Path.Combine(d.Path, "reports"), log = Path.Combine(d.Path, "x.log");
        new StarfieldMod(ModKey.FromFileName("Starfield.esm"), StarfieldRelease.Starfield).WriteToBinary(Path.Combine(data, "Starfield.esm"));
        string Solo(string player, params string[] more)
        {
            string before = d.File($"{player}_old.sfs", Save(player, 1)), after = d.File($"{player}_new.sfs", Save(player, 2)), zip = Path.Combine(d.Path, $"{player}.zip");
            if (asZip && !File.Exists(zip))
                using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                {
                    z.CreateEntryFromFile(before, "saves/before-1.sfs");
                    z.CreateEntryFromFile(after, "saves/after-2.sfs");
                }
            string[] saves = asZip ? [zip] : ["--before", before, "--after", after];
            return Run(["solo", .. saves, "--data", data, "--reports", reports, .. more]);
        }
        string stem = asZip ? "_player_" : "_player__new-solo";
        string Report(string name) => Path.Combine(reports, name + ".txt");

        string first = Solo("Kestrel", "--redact");
        string kept = File.ReadAllText(Report(stem));
        File.WriteAllText(Report(stem), kept + "Kestrel's");
        string second = Solo("Raven", "--redact", "--log", log);
        string third = Solo("Raven", "--redact");

        Assert.Equal(kept + "Kestrel's", File.ReadAllText(Report(stem)));
        Assert.EndsWith($"{stem}.txt", first.TrimEnd());
        Assert.EndsWith($"{stem}-2.txt", second.TrimEnd());
        Assert.EndsWith($"{stem}-3.txt", third.TrimEnd());
        Assert.StartsWith("sf-save-health ", File.ReadAllText(Report(stem + "-2")));
        string logged = File.ReadAllText(log);
        Assert.Equal(2, logged.Split(Environment.NewLine).Count(l => l.EndsWith($"{stem}-2.txt")));   // the saved line and the done line
        Assert.DoesNotContain("Raven", logged);

        // Without --redact the names differ, and a second run replaces its own report as before.
        Solo("Raven");
        Solo("Raven");
        string plain = asZip ? "Raven" : "Raven_new-solo";
        Assert.Equal(new[] { Report(plain), Report(stem), Report(stem + "-2"), Report(stem + "-3") }.Order(), Directory.GetFiles(reports).Order());
    }

    [Fact]
    public void Solo_redact_replaces_its_own_report_when_the_file_name_holds_no_name_but_the_hex_code()
    {
        using var d = new TempDir();
        string data = Directory.CreateDirectory(Path.Combine(d.Path, "Data")).FullName, reports = Path.Combine(d.Path, "reports");
        new StarfieldMod(ModKey.FromFileName("Starfield.esm"), StarfieldRelease.Starfield).WriteToBinary(Path.Combine(data, "Starfield.esm"));
        string before = d.File("Save1_0000000AM4B657374726563_000001_1.sfs", Save("Kestrel", 1)), after = d.File("Save2_0000000AM4B657374726563_000002_1.sfs", Save("Kestrel", 2));
        for (int i = 0; i < 2; i++) Run("solo", "--before", before, "--after", after, "--data", data, "--reports", reports, "--redact");
        Assert.Equal([Path.Combine(reports, "Save2_0000000AM_name__000002_1-solo.txt")], Directory.GetFiles(reports));
    }
}
