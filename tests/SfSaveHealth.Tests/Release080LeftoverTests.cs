using System.IO.Compression;
using SaveHealth;
using SaveHealth.Rules;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.7.5 leftovers fixed in 0.8.0: solo's damaged zip and the plugin-read error. Made-up files only.</summary>
public class Release080LeftoverTests
{
    [Fact]
    public void A_zip_with_a_damaged_central_directory_gets_a_user_error_with_a_fix_line()
    {
        using var d = new TempDir();
        string zip = Path.Combine(d.Path, "Made-Up.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            var e = z.CreateEntry("saves/before-1.sfs");
            using var w = e.Open();
            w.Write(new byte[100]);
        }
        byte[] bytes = File.ReadAllBytes(zip);
        // Damage the central directory entry (signature PK 01 02): the zip still opens by its end record.
        int at = bytes.AsSpan().IndexOf(new byte[] { 0x50, 0x4B, 0x01, 0x02 });
        Assert.True(at > 0);
        for (int i = 4; i < 46; i++) bytes[at + i] = 0xFF;
        File.WriteAllBytes(zip, bytes);

        string tmp = Path.Combine(d.Path, "tmp");
        Directory.CreateDirectory(tmp);
        var err = Assert.Throws<UserError>(() => Solo.Extract(zip, tmp));
        Assert.Contains("Made-Up.zip", err.Message);
        Assert.Contains("make it again", err.Fix);
    }

    [Fact]
    public void A_cut_short_plugin_is_named_with_the_reinstall_fix()
    {
        var e = Assert.Throws<UserError>(() =>
            QuestRules.OpenPlugin<string>(_ => throw new InvalidDataException("unexpected end of data"), "MadeUp.esm"));
        Assert.Contains("MadeUp.esm", e.Message);
        Assert.Contains("reinstall that mod", e.Fix);
        Assert.DoesNotContain("in use", e.Fix);
    }

    [Fact]
    public void A_plugin_that_opens_or_is_in_use_is_left_alone()
    {
        Assert.Equal("ok", QuestRules.OpenPlugin(_ => "ok", "A.esm"));
        Assert.Throws<IOException>(() => QuestRules.OpenPlugin<string>(_ => throw new IOException("in use"), "A.esm"));
    }
}
