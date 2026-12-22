using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SaveHealth.Rules;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.1: a good plugin whose header holds a list over 65,535 bytes (its real size is in an XXXX field) is
/// read like any other, not called damaged. Made-up plugin and save only.</summary>
public class Release081Tests : IDisposable
{
    public Release081Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    /// <summary>Adds an ONAM list of <paramref name="count"/> FormIDs to the end of the plugin's TES4 header, stored as
    /// the Creation Kit stores a field over 65,535 bytes: XXXX holds the real size and ONAM's own size says 0.</summary>
    static void AddBigHeaderList(string plugin, int count)
    {
        const int HeaderStart = 24;   // the record header: type, size, flags, form ID, version control, form version
        byte[] bytes = File.ReadAllBytes(plugin);
        int size = BitConverter.ToInt32(bytes, 4);
        // The low bytes take every value, as in a real list, so read as text they are not valid characters.
        byte[] list = Enumerable.Range(0, count).SelectMany(i => BitConverter.GetBytes(0x800u + (uint)i * 7)).ToArray();
        Assert.True(list.Length > ushort.MaxValue);
        byte[] field = [.. "XXXX"u8, 4, 0, .. BitConverter.GetBytes(list.Length), .. "ONAM"u8, 0, 0, .. list];
        BitConverter.GetBytes(size + field.Length).CopyTo(bytes, 4);
        int end = HeaderStart + size;
        File.WriteAllBytes(plugin, [.. bytes[..end], .. field, .. bytes[end..]]);
    }

    [Fact]
    public void A_plugin_with_a_very_large_header_list_is_read_not_called_damaged()
    {
        using var d = new TempDir();
        string path = Path.Combine(d.Path, "MadeUpCity.esm");
        var mod = new StarfieldMod(ModKey.FromFileName("MadeUpCity.esm"), StarfieldRelease.Starfield);
        mod.Quests.Add(new Quest(new FormKey(mod.ModKey, 0x800), StarfieldRelease.Starfield) { EditorID = "MadeUpQuest" });
        mod.WriteToBinary(path);
        AddBigHeaderList(path, 20_000);

        var ctx = DocumentsDataTests.Context(d.Path, Path.Combine(d.Path, "no-such-folder"), ["MadeUpCity.esm"],
            [DocumentsDataTests.RunningQuest(0, "MadeUpCity.esm")], [1, 0, 0, 0]);
        var q1 = QuestRules.Run(ctx, 10).Single(r => r.Rule == "Q1");

        Assert.Empty(q1.Findings);
        Assert.Contains(q1.Summary, l => l.Contains("1 compared with their plugin versions"));   // read, not skipped
    }
}
