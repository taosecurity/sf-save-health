using SaveHealth;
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
}
