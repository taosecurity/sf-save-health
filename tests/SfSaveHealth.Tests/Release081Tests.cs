using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SaveHealth.Rules;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.1: a good plugin whose header holds a list over 65,535 bytes (its real size is in an XXXX field) is
/// read like any other, not called damaged; and the leftovers of the 0.8.0 reviews. Made-up plugins and saves only.</summary>
public class Release081Tests : IDisposable
{
    public Release081Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    /// <summary>Adds <paramref name="field"/> to the end of the plugin's TES4 header.</summary>
    static void AddHeaderField(string plugin, byte[] field)
    {
        const int HeaderStart = 24;   // the record header: type, size, flags, form ID, version control, form version
        byte[] bytes = File.ReadAllBytes(plugin);
        int size = BitConverter.ToInt32(bytes, 4);
        BitConverter.GetBytes(size + field.Length).CopyTo(bytes, 4);
        int end = HeaderStart + size;
        File.WriteAllBytes(plugin, [.. bytes[..end], .. field, .. bytes[end..]]);
    }

    /// <summary>Adds an ONAM list of <paramref name="count"/> FormIDs to the end of the plugin's TES4 header, stored as
    /// the Creation Kit stores a field over 65,535 bytes: XXXX holds the real size and ONAM's own size says 0.</summary>
    static void AddBigHeaderList(string plugin, int count)
    {
        // The low bytes take every value, as in a real list, so read as text they are not valid characters.
        byte[] list = Enumerable.Range(0, count).SelectMany(i => BitConverter.GetBytes(0x800u + (uint)i * 7)).ToArray();
        Assert.True(list.Length > ushort.MaxValue);
        AddHeaderField(plugin, [.. "XXXX"u8, 4, 0, .. BitConverter.GetBytes(list.Length), .. "ONAM"u8, 0, 0, .. list]);
    }

    /// <summary>A made-up plugin in <paramref name="folder"/> with one quest per form ID, each with this EditorID and its number.</summary>
    static void QuestPlugin(string folder, string name, string editorId, params uint[] ids)
    {
        var mod = new StarfieldMod(ModKey.FromFileName(name), StarfieldRelease.Starfield);
        foreach (uint id in ids) mod.Quests.Add(new Quest(new FormKey(mod.ModKey, id), StarfieldRelease.Starfield) { EditorID = $"{editorId}{id:X}" });
        mod.WriteToBinary(Path.Combine(folder, name));
    }

    /// <summary>Takes away the right to list a folder until disposed; opening a file in it by name still works.</summary>
    sealed class Unlistable : IDisposable
    {
        readonly string folder;

        public Unlistable(string folder)
        {
            this.folder = folder;
            if (OperatingSystem.IsWindows()) Deny(AccessControlModification.Add);
            else File.SetUnixFileMode(folder, UnixFileMode.UserExecute);
        }

        /// <summary>Whether this account can list a folder all the same, as the Windows account on GitHub's runner can.</summary>
        public static bool HasNoEffect()
        {
            using var d = new TempDir();
            using var _ = new Unlistable(d.Path);
            try { Directory.GetFiles(d.Path); return true; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows()) Deny(AccessControlModification.Remove);
            else File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        [SupportedOSPlatform("windows")]
        void Deny(AccessControlModification change)
        {
            var dir = new DirectoryInfo(folder);
            var acl = dir.GetAccessControl();
            acl.ModifyAccessRule(change, new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny), out _);
            dir.SetAccessControl(acl);
        }
    }

    /// <summary>A test that needs <see cref="Unlistable"/>. Skipped only on Windows, and only for an account it has no effect on.</summary>
    sealed class UnlistableFactAttribute : FactAttribute
    {
        static readonly bool CannotRun = OperatingSystem.IsWindows() && Unlistable.HasNoEffect();

        public UnlistableFactAttribute()
        {
            if (CannotRun) Skip = "this Windows account can list a folder even when an access rule denies it, so the test can't make a folder that can't be listed";
        }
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

    [UnlistableFact]
    public void Redact_hides_names_in_the_plugin_readers_own_warning_too()
    {
        using var d = new TempDir();
        string data = Path.Combine(d.Path, "Data"), docs = Path.Combine(d.Path, "Kestrel", "Data");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(docs);
        // A master that is in neither folder makes the plugin reader list both, and it can't list the second.
        QuestPlugin(data, "MadeUpQuests.esm", "MadeUpQuest", 0x800);
        AddHeaderField(Path.Combine(data, "MadeUpQuests.esm"), [.. "MAST"u8, 15, 0, .. "GoneMaster.esm\0"u8, .. "DATA"u8, 8, 0, .. new byte[8]]);
        Redact.Enable();
        Redact.AddPlayer("Kestrel");

        var real = Console.Error;
        var err = new StringWriter();
        Console.SetError(err);
        try
        {
            using var _ = new Unlistable(docs);
            QuestRules.Run(DocumentsDataTests.Context(data, docs, ["MadeUpQuests.esm"]), 10);
            Console.Error.WriteLine("stderr is put back");
        }
        finally { Console.SetError(real); }

        Assert.Contains("BuildKit: ", err.ToString());
        Assert.Contains("stderr is put back", err.ToString());
        Assert.Contains(Redact.Player, err.ToString());
        Assert.DoesNotContain("Kestrel", err.ToString());
    }

    [Fact]
    public void A_plugin_in_both_folders_is_read_from_Documents_by_the_quest_rules_and_from_Data_by_S3()
    {
        using var d = new TempDir();
        string data = Path.Combine(d.Path, "Data"), docs = Path.Combine(d.Path, "Documents");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(docs);
        QuestPlugin(data, "MadeUpBoth.esm", "DataCopy", 0x800);
        QuestPlugin(docs, "MadeUpBoth.esm", "DocumentsCopy", 0x800, 0x801);
        var ctx = DocumentsDataTests.Context(data, docs, ["MadeUpBoth.esm"],
            [DocumentsDataTests.RunningQuest(0, "MadeUpBoth.esm"), DocumentsDataTests.RunningQuest(1, "MadeUpBoth.esm")], [1, 0, 0, 0, 1, 0, 0, 0]);

        var quests = new List<QuestRules.Snapshot>();
        QuestRules.Run(ctx, 10, quests);
        Assert.Equal(["DocumentsCopy800 (MadeUpBoth.esm:800)", "DocumentsCopy801 (MadeUpBoth.esm:801)"], quests.Select(q => q.Label));

        // 801 is only in the Documents copy, so S3, which reads the Data copy, reports that one form.
        var s3 = Structure.Run(ctx, 10).Single(r => r.Rule == "S3");
        Assert.Equal(1, Assert.Single(s3.Findings).Count);
    }

    [UnlistableFact]
    public void Solo_names_a_plugin_folder_it_cannot_list()
    {
        using var d = new TempDir();
        string docs = Path.Combine(d.Path, "Documents");
        Directory.CreateDirectory(docs);
        using var _ = new Unlistable(docs);
        var e = Assert.Throws<UserError>(() => Solo.DataMasters(docs));
        Assert.Contains($"couldn't read the plugin folder {docs}", e.Message);
        Assert.Contains("check that you may read it", e.Fix);
    }

    [Fact]
    public void The_version_error_says_which_numbers_are_supported()
    {
        Assert.Equal("header version 27, save version 153", SaveContext.Supported);
    }
}
