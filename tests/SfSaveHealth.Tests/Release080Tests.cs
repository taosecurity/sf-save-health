using System.IO.Compression;
using System.Text;
using SaveHealth;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.0: the parser (sf-save-reader 0.4.0) refuses a save whose header claims far more data than the file
/// could hold, and check and solo report that as a damaged save with a fix line. Made-up files only.</summary>
public class Release080Tests : IDisposable
{
    public Release080Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    /// <summary>A 100-byte made-up container whose header claims 2 GB of save data in one chunk. <paramref name="fill"/>
    /// sets the padding, so two copies can differ in their bytes.</summary>
    internal static byte[] Claims2GB(byte fill = 0)
    {
        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true))
        {
            w.Write(Encoding.ASCII.GetBytes("BCPS"));
            w.Write(1u);                 // container version
            w.Write(0x48ul);             // chunk table offset
            w.Write(0ul);
            w.Write(0x50ul);             // data offset
            w.Write(2_000_000_000ul);    // claimed save data size
            w.Write(0ul);
            w.Write(0xFFFFFFFFu);        // chunk size
            w.Write(0u);
            w.Write(16u);                // alignment
            w.Write(0u);
            w.Write(0u);
            w.Write(Encoding.ASCII.GetBytes("ZIP "));
            w.Write(20u);                // the one chunk's size
        }
        var bytes = new byte[100];
        Array.Fill(bytes, fill);
        ms.ToArray().CopyTo(bytes, 0);
        return bytes;
    }

    static void AssertDamagedSaveRefusal(int code, string err)
    {
        Assert.Equal(3, code);
        Assert.StartsWith("error: ", err);
        Assert.Contains("2,000,000,000 bytes", err);
        Assert.Contains("fix: this file is not a Starfield save, or a damaged one", err);
        Assert.DoesNotContain("in use", err);   // nothing holds the file: the "close it" advice would mislead
    }

    [Fact]
    public void Check_refuses_a_100_byte_save_that_claims_2_GB()
    {
        using var d = new TempDir();
        string save = d.File("Save1_MadeUp.sfs", Claims2GB());
        var (code, err) = CommandLineTests.RunMain(["check", save, "--data", d.Path]);
        AssertDamagedSaveRefusal(code, err);
        Assert.Contains("Save1_MadeUp.sfs", err);
    }

    [Fact]
    public void A_save_from_a_newer_game_keeps_the_game_updated_fix_not_the_damaged_one()
    {
        string fix = SaveContext.DamagedFix("save version 154 is newer than this reader knows (save version 153, Starfield 1.16.244); a newer sf-save-reader is needed");
        Assert.Contains("probably been updated", fix);
        Assert.DoesNotContain("damaged", fix);
        Assert.Contains("damaged one", SaveContext.DamagedFix("the container claims 2,000,000,000 bytes of save data from a 100-byte file"));
    }

    [Fact]
    public void Solo_refuses_a_zip_whose_save_claims_2_GB()
    {
        using var d = new TempDir();
        string zipPath = Path.Combine(d.Path, "StarfieldLogs-test.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            foreach (var (name, fill) in new[] { ("saves/before-Save1_MadeUp.sfs", (byte)0), ("saves/after-Save2_MadeUp.sfs", (byte)1) })
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(Claims2GB(fill));
            }
        }
        var (code, err) = CommandLineTests.RunMain(["solo", zipPath, "--data", d.Path]);
        AssertDamagedSaveRefusal(code, err);
    }

    [Fact]
    public void Solo_refuses_a_before_and_after_pair_whose_save_claims_2_GB()
    {
        using var d = new TempDir();
        string before = d.File("Save1_MadeUp.sfs", Claims2GB(0));
        string after = d.File("Save2_MadeUp.sfs", Claims2GB(1));
        var (code, err) = CommandLineTests.RunMain(["solo", "--before", before, "--after", after, "--data", d.Path]);
        AssertDamagedSaveRefusal(code, err);
    }
}
