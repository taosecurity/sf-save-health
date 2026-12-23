using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SaveHealth.Rules;
using SfsReader.Tests;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.4: S3 finds out what kind a master is that only the Documents Data folder holds, and says "not checked"
/// for a plugin whose Data copy can't be read. The saves are opened as the program opens them. Made-up plugins and saves only.</summary>
public class Release084Tests : IDisposable
{
    public Release084Tests() => Redact.Reset();
    public void Dispose() { Log.Close(); Redact.Reset(); }

    const int Light = 0x100, Medium = 0x400;   // the plugin header's flags

    readonly TempDir temp = new();

    string Folder(params string[] parts) => Directory.CreateDirectory(Path.Combine([temp.Path, .. parts])).FullName;

    /// <summary>A made-up plugin with one quest (800), these header flags and, by name only, this master.</summary>
    internal static void Plugin(string folder, string name, int flags = 0, string? master = null)
    {
        var mod = new StarfieldMod(ModKey.FromFileName(name), StarfieldRelease.Starfield);
        if (flags == 0) mod.Quests.Add(new Quest(new FormKey(mod.ModKey, 0x800), StarfieldRelease.Starfield) { EditorID = "MadeUpQuest" });
        string path = Path.Combine(folder, name);
        mod.WriteToBinary(path);
        if (master is not null)
            Release081Tests.AddHeaderField(path, [.. "MAST"u8, .. BitConverter.GetBytes((ushort)(master.Length + 1)),
                .. System.Text.Encoding.ASCII.GetBytes(master + "\0"), .. "DATA"u8, 8, 0, .. new byte[8]]);
        byte[] bytes = File.ReadAllBytes(path);
        BitConverter.GetBytes(BitConverter.ToInt32(bytes, 8) | flags).CopyTo(bytes, 8);
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>A made-up save made with MadeUpPatch.esm (plugin 01), MadeUpOther.esm (02) and MadeUpCreation.esm (light or
    /// medium), with a running quest of each of these form IDs, checked against the two folders.</summary>
    SaveContext Open(string data, string docs, int kind, params uint[] quests)
    {
        var save = new FakeSave
        {
            Player = "Kestrel", Full = ["Starfield.esm", "MadeUpPatch.esm", "MadeUpOther.esm"],
            Light = kind == Light ? ["MadeUpCreation.esm"] : [], Medium = kind == Medium ? ["MadeUpCreation.esm"] : [],
            FormIds = [.. quests], Groups = [(8, (uint)quests.Length)],
        };
        byte[] running = [1, 0, 0, 0];
        for (uint i = 1; i <= quests.Length; i++)
            save.Records.Add(new Writer().U8(0x02 | 0x08 | 0x20).Ref(0, i).U32(0x2).Vsval(1).Vsval((uint)running.Length).Ref(0, i).Bytes(running).ToArray());
        return SaveContext.Open(temp.File("x.sfs", Release083Tests.SaveFile(save)), data, "en", docs);
    }

    static RuleResult S3(SaveContext ctx) => Structure.Run(ctx, 10).Single(r => r.Rule == "S3");

    [Theory]
    [InlineData(Light)]
    [InlineData(Medium)]
    public void S3_checks_a_plugin_whose_light_or_medium_master_is_only_in_the_Documents_folder(int kind)
    {
        using var _ = temp;
        string data = Folder("Data"), docs = Folder("Documents");
        Plugin(docs, "MadeUpCreation.esm", kind);
        Plugin(data, "MadeUpPatch.esm", master: "MadeUpCreation.esm");

        var fine = Open(data, docs, kind, 0x01000800);
        var good = S3(fine);
        Assert.Empty(good.Findings);
        Assert.DoesNotContain(good.Summary, l => l.StartsWith("not checked"));
        Assert.Empty(fine.Game.Warnings);

        // The save also uses a form the patch doesn't have: 0.8.3 left it unchecked and called such a save healthy.
        var gone = S3(Open(data, docs, kind, 0x01000800, 0x01000900));
        var finding = Assert.Single(gone.Findings);
        Assert.Equal(("madeuppatch.esm", SaveHealth.Level.Problem, 1), (finding.Key, finding.Level, finding.Count));
        Assert.DoesNotContain(gone.Summary, l => l.StartsWith("not checked"));
        Assert.Equal(2, Report.ExitCode([gone]));
    }

    [Fact]
    public void S3_does_not_check_a_plugin_whose_light_master_is_in_neither_folder_and_redact_covers_both_folder_names()
    {
        using var _ = temp;
        string data = Folder("Kestrel_game", "Data"), docs = Folder("Kestrel_docs", "Data");
        Plugin(data, "MadeUpPatch.esm", master: "MadeUpCreation.esm");
        Redact.Enable();

        var ctx = Open(data, docs, Light, 0x01000800, 0x01000900);
        var s3 = S3(ctx);

        Assert.Empty(s3.Findings);
        string why = $"master MadeUpCreation.esm isn't in {data} or {docs}";
        Assert.Contains($"not checked: MadeUpPatch.esm, 2 form(s) not found ({why})", s3.Summary);
        Assert.Equal([$"MadeUpPatch.esm: {why}; counted as a full plugin"], ctx.Game.Warnings);
        foreach (string report in new[] { Redact.Apply(Report.Text(ctx, [s3])), Redact.Apply(Report.Json(ctx, [s3])) })
        {
            Assert.Contains("<player>_game", report);
            Assert.Contains("<player>_docs", report);
            Assert.DoesNotContain("Kestrel", report);
        }
    }

    [Theory]
    [InlineData(true, "can't read its header (")]
    [InlineData(false, "can't read its records (")]
    public void S3_does_not_call_forms_gone_when_the_Data_copy_of_their_plugin_cannot_be_read(bool header, string reason)
    {
        using var _ = temp;
        string data = Folder("Data"), docs = Folder("Documents"), copy = Path.Combine(data, "MadeUpPatch.esm");
        Plugin(docs, "MadeUpPatch.esm");
        Plugin(data, "MadeUpOther.esm");
        byte[] good = File.ReadAllBytes(Path.Combine(docs, "MadeUpPatch.esm"));
        File.WriteAllBytes(copy, header ? new byte[64] : good[..^4]);   // cut off inside the quest record

        var s3 = S3(Open(data, docs, Light, 0x01000800, 0x02000900));

        Assert.Equal(["madeupother.esm"], s3.Findings.Select(f => f.Key));   // a form that is really gone is still reported
        Assert.StartsWith("1 distinct", s3.Summary[0]);
        Assert.StartsWith($"not checked: MadeUpPatch.esm, 1 form(s) not found ({reason}", Assert.Single(s3.Summary, l => l.StartsWith("not checked")));

        // With a Data copy that can be read, the form is found.
        File.WriteAllBytes(copy, good);
        var read = S3(Open(data, docs, Light, 0x01000800, 0x02000900));
        Assert.Equal(["madeupother.esm"], read.Findings.Select(f => f.Key));
        Assert.DoesNotContain(read.Summary, l => l.StartsWith("not checked"));
    }

    /// <summary>A test that needs a file this account may not read. Skipped only on Windows, and only for an account the
    /// access rule has no effect on.</summary>
    internal sealed class UnreadableFactAttribute : FactAttribute
    {
        static readonly bool CannotRun = OperatingSystem.IsWindows() && ReadableWhenDenied();

        public UnreadableFactAttribute()
        {
            if (CannotRun) Skip = "this Windows account can read a file even when an access rule denies it, so the test can't make a save that can't be read";
        }

        static bool ReadableWhenDenied()
        {
            using var d = new TempDir();
            string file = d.File("x", [1]);
            using var _ = new Unreadable(file);
            try { File.ReadAllBytes(file); return true; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    /// <summary>Takes away the right to read a file until disposed.</summary>
    internal sealed class Unreadable : IDisposable
    {
        readonly string file;

        public Unreadable(string file)
        {
            this.file = file;
            if (OperatingSystem.IsWindows()) Deny(AccessControlModification.Add);
            else File.SetUnixFileMode(file, UnixFileMode.None);
        }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows()) Deny(AccessControlModification.Remove);
            else File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        [SupportedOSPlatform("windows")]
        void Deny(AccessControlModification change)
        {
            var info = new FileInfo(file);
            var acl = info.GetAccessControl();
            acl.ModifyAccessRule(change, new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny), out _);
            info.SetAccessControl(acl);
        }
    }

    /// <summary>Runs the whole program as the command line does: its exit code, stdout and stderr.</summary>
    internal static (int Code, string Out, string Error) Run(params string[] args)
    {
        Redact.Reset();
        var (oldOut, oldErr) = (Console.Out, Console.Error);
        StringWriter output = new(), error = new();
        Console.SetOut(output);
        Console.SetError(error);
        try { return ((int)typeof(Redact).Assembly.EntryPoint!.Invoke(null, [args])!, output.ToString(), error.ToString()); }
        finally { Console.SetOut(oldOut); Console.SetError(oldErr); }
    }

    [UnreadableFact]
    public void A_save_this_account_may_not_read_gets_a_fix_line_that_starts_with_the_access_rights()
    {
        using var _ = temp;
        string data = Folder("Data"), save = temp.File("locked.sfs", [1, 2, 3]);
        using var locked = new Unreadable(save);

        var (code, _, error) = Run("check", save, "--data", data);

        Assert.Equal(3, code);
        Assert.StartsWith($"error reading {save}: ", error);
        Assert.Contains("fix: check that you may read the save (its access rights)", error);
    }

    [Fact]
    public void Redacted_json_stays_valid_for_a_plugin_list_line_that_holds_the_text_of_a_placeholder_code()
    {
        using var _ = temp;
        const string Odd = @"Odd\u003Cplayer>.esm";   // typed like that: a backslash, u003C, not a < sign
        string data = Folder("Kestrel_game", "Data"), list = temp.File("Plugins.txt", System.Text.Encoding.UTF8.GetBytes($"*{Odd}\r\n"));
        string save = temp.File("x.sfs", Release083Tests.SaveFile(new FakeSave { Player = "Kestrel", Full = ["Starfield.esm"], Light = [], Medium = [] }));
        Plugin(data, "Starfield.esm");

        var (_, json, _) = Run("check", save, "--data", data, "--plugins", list, "--json", "--redact");

        using var read = System.Text.Json.JsonDocument.Parse(json);
        Assert.Contains(Strings(read.RootElement), s => s.Contains(Odd));
        // The placeholders still keep their < and > as written, also after a path's own backslash.
        Assert.Contains("<player>_game", json);

        static IEnumerable<string> Strings(System.Text.Json.JsonElement e) => e.ValueKind switch
        {
            System.Text.Json.JsonValueKind.String => [e.GetString()!],
            System.Text.Json.JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Strings(p.Value)),
            System.Text.Json.JsonValueKind.Array => e.EnumerateArray().SelectMany(Strings),
            _ => [],
        };
    }
}
