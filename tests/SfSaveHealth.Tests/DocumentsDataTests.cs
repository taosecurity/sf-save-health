using System.Reflection;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SaveHealth.Rules;
using SfsReader;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.0: S1, M1, M2, Q1 and the report also look in the Documents Data folder (where Steam installs Creations
/// bought in the game) after the game's Data folder. Made-up folders, plugins and saves only.</summary>
public class DocumentsDataTests : IDisposable
{
    public DocumentsDataTests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    /// <summary>A made-up parsed save listing <paramref name="plugins"/>, checked against <paramref name="data"/> and,
    /// when it exists, <paramref name="docs"/>.</summary>
    internal static SaveContext Context(string data, string docs, IEnumerable<string> plugins, IEnumerable<ChangeRecord>? records = null, byte[]? inner = null)
    {
        var g = new SaveGame();
        foreach (var p in plugins) g.Plugins.Add(new Plugin(p, "full", false, null, null, null, null));
        var body = new SaveBody();
        body.Records.AddRange(records ?? []);
        var c = new SfsContainer();
        typeof(SfsContainer).GetProperty(nameof(SfsContainer.Inner))!.SetValue(c, inner ?? []);
        return new SaveContext
        {
            Path = "Save1_MadeUp.sfs", Container = c, Save = g, Body = body, Game = new SfsReader.GameData(data),
            Documents = SaveContext.DocumentsData(data, docs, "en"),
        };
    }

    static (TempDir D, string Data, string Docs) Folders()
    {
        var d = new TempDir();
        string data = Path.Combine(d.Path, "Data"), docs = Path.Combine(d.Path, "Documents", "My Games", "Starfield", "Data");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(docs);
        return (d, data, docs);
    }

    static string NoFolder(TempDir d) => Path.Combine(d.Path, "no-such-folder");

    [Fact]
    public void S1_counts_a_plugin_in_the_Documents_folder_as_installed_and_one_in_neither_as_missing()
    {
        var (d, data, docs) = Folders();
        using var _ = d;
        File.WriteAllBytes(Path.Combine(docs, "MadeUpCreation.esm"), [0]);
        string[] plugins = ["MadeUpCreation.esm", "GoneMod.esm"];

        var s1 = Structure.Run(Context(data, docs, plugins), 10).Single(r => r.Rule == "S1");
        Assert.Equal(["gonemod.esm"], s1.Findings.Select(f => f.Key));

        // Without the Documents folder the Creation is missing too: the test fails if the second folder isn't read.
        var without = Structure.Run(Context(data, NoFolder(d), plugins), 10).Single(r => r.Rule == "S1");
        Assert.Equal(["gonemod.esm", "madeupcreation.esm"], without.Findings.Select(f => f.Key).Order());
    }

    [Fact]
    public void M1_and_M2_count_a_plugin_in_the_Documents_folder_as_installed()
    {
        var (d, data, docs) = Folders();
        using var _ = d;
        // An official Creation (loaded without plugins.txt) and a mod plugin, both only in the Documents folder.
        File.WriteAllBytes(Path.Combine(docs, "SFBGS0A1.esm"), [0]);
        File.WriteAllBytes(Path.Combine(docs, "MadeUpCreation.esm"), [0]);
        string list = d.File("plugins.txt", System.Text.Encoding.ASCII.GetBytes("*MadeUpCreation.esm\r\n*GoneMod.esm\r\n"));
        string[] plugins = ["SFBGS0A1.esm", "MadeUpCreation.esm"];

        var results = ModList.Run(Context(data, docs, plugins), PluginList.Read(list));
        Assert.Empty(results.Single(r => r.Rule == "M1").Findings);
        Assert.Equal(["gonemod.esm"], results.Single(r => r.Rule == "M2").Findings.Select(f => f.Key));

        var without = ModList.Run(Context(data, NoFolder(d), plugins), PluginList.Read(list));
        Assert.Equal(["sfbgs0a1.esm"], without.Single(r => r.Rule == "M1").Findings.Select(f => f.Key));
        Assert.Equal(["gonemod.esm", "madeupcreation.esm"], without.Single(r => r.Rule == "M2").Findings.Select(f => f.Key).Order());
    }

    /// <summary>A running quest's change record: quest flags block only (change flag bit 1), flag 0x1 = running.</summary>
    internal static ChangeRecord RunningQuest(int index, string plugin) => new()
    {
        Index = index, FormType = 8, ChangeFlags = 0x2, HasChangeFlags = true, DataOffset = 4L * index, DataSize = 4,
        Form = new FormRef { FormId = 0x01000800u + (uint)index, Plugin = plugin, LocalId = 0x800u + (uint)index },
        References = [new FormRef { FormId = 0x01000800u + (uint)index, Plugin = plugin, LocalId = 0x800u + (uint)index }],
    };

    [Fact]
    public void Q1_counts_a_quest_plugin_in_the_Documents_folder_as_installed()
    {
        var (d, data, docs) = Folders();
        using var _ = d;
        // A real (empty) plugin, so the quest checks' Mutagen reader opens it from the Documents folder.
        new StarfieldMod(ModKey.FromFileName("MadeUpQuests.esm"), StarfieldRelease.Starfield).WriteToBinary(Path.Combine(docs, "MadeUpQuests.esm"));
        string[] plugins = ["MadeUpQuests.esm", "GoneQuests.esm"];
        ChangeRecord[] records = [RunningQuest(0, "MadeUpQuests.esm"), RunningQuest(1, "GoneQuests.esm")];
        byte[] inner = [1, 0, 0, 0, 1, 0, 0, 0];

        var q1 = QuestRules.Run(Context(data, docs, plugins, records, inner), 10).Single(r => r.Rule == "Q1");
        Assert.Equal(["gonequests.esm"], q1.Findings.Select(f => f.Key));

        var without = QuestRules.Run(Context(data, NoFolder(d), plugins, records, inner), 10).Single(r => r.Rule == "Q1");
        Assert.Equal(["gonequests.esm", "madeupquests.esm"], without.Findings.Select(f => f.Key).Order());
    }

    [Fact]
    public void The_report_names_both_folders_only_when_the_Documents_folder_exists()
    {
        var (d, data, docs) = Folders();
        using var _ = d;
        var both = Context(data, docs, []);
        Assert.Contains($"checked against {data} and {docs}", Report.Text(both, []));
        Assert.Contains("\"documentsData\"", Report.Json(both, []));

        var one = Context(data, NoFolder(d), []);
        Assert.Null(one.Documents);
        string text = Report.Text(one, []);
        Assert.Contains($"checked against {data}{Environment.NewLine}", text);
        Assert.DoesNotContain(" and ", text.Split(Environment.NewLine).Single(l => l.Contains("checked against")));
    }

    [Fact]
    public void The_Documents_folder_is_skipped_when_it_is_the_data_folder_itself()
    {
        var (d, data, _) = Folders();
        using var __ = d;
        Assert.Null(SaveContext.DocumentsData(data, data + Path.DirectorySeparatorChar, "en"));
    }

    [Fact]
    public void The_real_Documents_folder_is_the_one_sf_mod_check_uses()
    {
        string? docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(docs)) Assert.Null(SaveContext.MyGamesData());
        else Assert.Equal(Path.Combine(docs, "My Games", "Starfield", "Data"), SaveContext.MyGamesData());
    }
}
