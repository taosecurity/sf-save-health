using System.Text;
using SaveHealth;
using SaveHealth.Rules;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.7.5 fixes: a solo input that isn't a zip, the wording for a save from an older game, a refused command
/// line that writes no log, and the file named when a plugins file can't be read. Made-up files only.</summary>
public class Release075Tests : IDisposable
{
    public Release075Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    [Fact]
    public void Solo_input_that_is_not_a_zip_names_the_file_and_the_fix()
    {
        using var d = new TempDir();
        string notZip = d.File("StarfieldLogs-test.zip", Encoding.ASCII.GetBytes("this is plain text, not a zip"));
        var (code, err) = CommandLineTests.RunMain(["solo", notZip, "--data", d.Path]);
        Assert.Equal(3, code);
        Assert.Contains("error: StarfieldLogs-test.zip is not a zip file", err);
        Assert.Contains("fix: pass the zip that sf-log-collector made", err);
        Assert.DoesNotContain("End of Central Directory", err);
    }

    [Theory]
    [InlineData(152)]
    [InlineData(100)]
    public void A_save_older_than_the_supported_version_says_to_load_and_save_it_again(byte version)
    {
        string fix = SaveContext.VersionFix(27, version);
        Assert.Contains("load it in the current game and save it again", fix);
        Assert.DoesNotContain("probably been updated", fix);
    }

    [Theory]
    [InlineData(153)]
    [InlineData(154)]
    public void A_newer_save_keeps_the_game_updated_wording(byte version)
    {
        Assert.Contains("the game has probably been updated", SaveContext.VersionFix(27, version));
    }

    [Theory]
    [InlineData("check", "x.sfs", "--limit", "ten")]
    [InlineData("solo", "x.zip", "--limit", "-1")]
    [InlineData("solo", "--before", "a.sfs")]
    [InlineData("solo", "--after", "b.sfs")]
    public void A_refused_command_line_writes_no_log(params string[] args)
    {
        using var d = new TempDir();
        string log = Path.Combine(d.Path, "run.log");
        var (code, err) = CommandLineTests.RunMain([.. args, "--log", log]);
        Assert.Equal(3, code);
        Assert.StartsWith("error", err);
        Assert.False(File.Exists(log), "a refused run writes no log");
    }

    [Fact]
    public void A_plugins_file_that_cant_be_read_is_named_with_its_own_fix()
    {
        if (!OperatingSystem.IsWindows()) return;   // an exclusive lock refuses other readers on Windows only
        using var d = new TempDir();
        string plugins = d.File("Plugins.txt", Encoding.ASCII.GetBytes("*Starfield.esm\n"));
        using var hold = new FileStream(plugins, FileMode.Open, FileAccess.Read, FileShare.None);
        var e = Assert.Throws<UserError>(() => PluginList.Read(plugins));
        Assert.StartsWith("couldn't read the plugins file " + plugins, e.Message);
        Assert.Contains("in use by another program", e.Fix);
    }

    [Fact]
    public void A_Data_folder_read_error_names_the_data_folder_not_the_save()
    {
        var e = IoErrors.Unreadable("a plugin in the Data folder", @"C:\Games\Data", new IOException("in use"));
        Assert.Equal(@"couldn't read a plugin in the Data folder C:\Games\Data: in use", e.Message);
        Assert.DoesNotContain("save", e.Message);
    }
}
