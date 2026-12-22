using System.Text.Json;
using SaveHealth;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.3: two faults of --redact. Made-up plugins and saves only. The Windows user name is this PC's own,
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
}
