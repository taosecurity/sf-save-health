using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using SaveHealth;
using SaveHealth.Rules;
using SfsReader.Tests;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>0.8.5: a report never says "Healthy" when a rule left something out, and says what was left out. S3 checks a
/// plugin that only the Documents Data folder holds, and still knows why it can't check a plugin when the plugin reader's
/// list of 50 warnings is full. Made-up plugins and saves only.</summary>
public class Release085Tests : IDisposable
{
    public Release085Tests()
    {
        Redact.Reset();
        data = Folder("Kestrel_game", "Data");
        docs = Folder("Kestrel_docs", "Data");
        Release084Tests.Plugin(data, "Starfield.esm");
    }

    public void Dispose() { Log.Close(); Redact.Reset(); temp.Dispose(); }

    readonly TempDir temp = new();
    readonly string data, docs;

    string Folder(params string[] parts) => Directory.CreateDirectory(Path.Combine([temp.Path, .. parts])).FullName;

    /// <summary>A plugin in the Data folder that needs a master nobody has: S3 can't tell whether its forms are gone, and
    /// the quest checks can't open it.</summary>
    void NoMaster(string name) => Release084Tests.Plugin(data, name, master: "MadeUpGone.esm");

    /// <summary>A made-up save file with these plugins after Starfield.esm (01, 02, ...) and a running quest of each of these
    /// form IDs. <paramref name="damaged"/>: the last quest's record can't be decoded. <paramref name="light"/> and
    /// <paramref name="medium"/>: the save's light and medium plugins. <paramref name="refersTo"/>: the form that the
    /// quests' records refer to, instead of each to its own quest. <paramref name="flags"/>: each quest's flags (1 running,
    /// 0x80 starting or stopping).</summary>
    string Save(string file, string[] plugins, uint[] quests, bool damaged = false, string[]? light = null, string[]? medium = null, uint? refersTo = null, byte flags = 1)
    {
        var save = new FakeSave
        {
            Player = "Kestrel", Full = ["Starfield.esm", .. plugins], Light = [.. light ?? []], Medium = [.. medium ?? []], Experience = file.Length,
            FormIds = [.. quests, refersTo ?? 0], Groups = [(8, (uint)quests.Length)],
        };
        for (uint i = 1; i <= quests.Length; i++)
        {
            byte[] state = damaged && i == quests.Length ? [.. Enumerable.Repeat((byte)0xFF, 9)] : [flags, 0, 0, 0];
            save.Records.Add(new Writer().U8(0x02 | 0x08 | 0x20).Ref(0, i).U32(0x2).Vsval(1).Vsval((uint)state.Length).Ref(0, refersTo is null ? i : (uint)quests.Length + 1).Bytes(state).ToArray());
        }
        return temp.File(file, Release083Tests.SaveFile(save));
    }

    /// <summary>check's report on a save, with every rule that runs without --plugins.</summary>
    (string Verdict, string[] Text, JsonElement Json, int Code) Check(string save, int limit = 10)
    {
        var ctx = SaveContext.Open(save, data, "en", docs);
        List<RuleResult> results = [.. Structure.Run(ctx, limit), .. QuestRules.Run(ctx, limit), .. Bloat.Run(ctx, limit)];
        using var json = JsonDocument.Parse(Report.Json(ctx, results));
        return (Report.Verdict(results), Redact.Apply(Report.Text(ctx, results)).Split(Environment.NewLine), json.RootElement.Clone(), Report.ExitCode(results));
    }

    /// <summary>The verdict and exit code are the same in the text, the JSON and the code, and the JSON lists what was left out.</summary>
    static void Same(string verdict, int code, string[] notChecked, (string Verdict, string[] Text, JsonElement Json, int Code) report)
    {
        Assert.Equal((verdict, code), (report.Verdict, report.Code));
        Assert.Contains(verdict, report.Text);
        Assert.Equal((verdict, code), (report.Json.GetProperty("verdict").GetString(), report.Json.GetProperty("exitCode").GetInt32()));
        Assert.Equal(notChecked, NotChecked(report.Json));
    }

    static string[] NotChecked(JsonElement json) => [.. json.GetProperty("notChecked").EnumerateArray()
        .Select(e => $"{e.GetProperty("rule").GetString()} | {e.GetProperty("what").GetString()} | {e.GetProperty("why").GetString()}")];

    const string NoPlugin = "a needed master isn't installed";
    string NoKind => $"master MadeUpGone.esm isn't in {data} or {docs}";

    [Fact]
    public void A_save_that_was_checked_in_full_is_still_healthy()
    {
        Release084Tests.Plugin(data, "MadeUpPatch.esm");
        Same("Healthy: no problems found.", 0, [], Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800])));
    }

    [Fact]
    public void A_plugin_that_S3_and_the_quest_rules_left_out_is_named_in_the_verdict()
    {
        NoMaster("MadeUpPatch.esm");
        var report = Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800]));

        Same("No problems were found, but not everything was checked. S3 couldn't fully check MadeUpPatch.esm. Q2 to Q4 couldn't fully check MadeUpPatch.esm.",
            0, [$"S3 | MadeUpPatch.esm | {NoKind}", $"Q2 to Q4 | MadeUpPatch.esm | {NoPlugin}"], report);
        Assert.Contains($"    not checked: MadeUpPatch.esm, 1 form(s) not found ({NoKind})", report.Text);
        Assert.Contains($"    not checked by Q2 to Q4: MadeUpPatch.esm ({NoPlugin})", report.Text);
    }

    [Fact]
    public void A_plugin_that_only_the_quest_rules_left_out_is_named_too()
    {
        NoMaster("MadeUpPatch.esm");
        Same("No problems were found, but not everything was checked. Q2 to Q4 couldn't fully check MadeUpPatch.esm.",
            0, [$"Q2 to Q4 | MadeUpPatch.esm | {NoPlugin}"], Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x800])));
    }

    [Fact]
    public void Q5_checks_the_quests_of_a_plugin_that_cannot_be_opened_and_is_not_named_as_left_out()
    {
        // Q5 needs only the save, so a master that isn't installed leaves out Q2 to Q4.
        NoMaster("MadeUpPatch.esm");
        var report = Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800], refersTo: 0x800, flags: 0x81));

        Assert.Contains(report.Text, l => l.StartsWith("  NOTE    1 quest(s) were starting or stopping when the game saved"));
        Assert.Equal(["Q2 to Q4"], NotChecked(report.Json).Select(l => l[..l.IndexOf(" | ")]).Where(r => r != "S3"));
    }

    [Fact]
    public void A_Data_copy_that_cannot_be_read_is_named_when_the_quest_rules_read_the_good_copy()
    {
        Release084Tests.Plugin(docs, "MadeUpPatch.esm");
        File.WriteAllBytes(Path.Combine(data, "MadeUpPatch.esm"), new byte[64]);

        var report = Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800]));

        Assert.StartsWith("S3 | MadeUpPatch.esm | can't read its header (", Assert.Single(NotChecked(report.Json)));
        Same("No problems were found, but not everything was checked. S3 couldn't fully check MadeUpPatch.esm.", 0, NotChecked(report.Json), report);
    }

    [Fact]
    public void Quest_records_that_cannot_be_decoded_are_named()
    {
        Release084Tests.Plugin(data, "MadeUpPatch.esm");
        var report = Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x800, 0x01000800], damaged: true));

        Same("No problems were found, but not everything was checked. Q1 to Q5 couldn't fully check 1 quest record(s).",
            0, ["Q1 to Q5 | 1 quest record(s) | could not be decoded; details in the log"], report);
        Assert.Contains("    not checked by Q1 to Q5: 1 quest record(s) (could not be decoded; details in the log)", report.Text);
    }

    [Fact]
    public void A_verdict_with_findings_says_what_was_left_out_and_keeps_its_exit_code()
    {
        NoMaster("MadeUpPatch.esm");
        Release084Tests.Plugin(data, "MadeUpOther.esm");
        string[] left = [$"S3 | MadeUpPatch.esm | {NoKind}", $"Q2 to Q4 | MadeUpPatch.esm | {NoPlugin}"];
        const string Rest = " Not everything was checked. S3 couldn't fully check MadeUpPatch.esm. Q2 to Q4 couldn't fully check MadeUpPatch.esm.";

        // MadeUpOther.esm has no form 900; MadeUpRemoved.esm isn't installed and left nothing behind.
        Same("1 problem(s), 0 warning(s), 0 note(s)." + Rest, 2, left, Check(Save("x.sfs", ["MadeUpPatch.esm", "MadeUpOther.esm"], [0x01000800, 0x02000900])));
        Same("0 problem(s), 0 warning(s), 1 note(s)." + Rest, 1, left, Check(Save("x.sfs", ["MadeUpPatch.esm", "MadeUpRemoved.esm"], [0x01000800])));
    }

    [Fact]
    public void Four_plugins_give_three_names_in_the_verdict_and_limit_names_in_the_report()
    {
        string[] four = ["MadeUpA.esm", "MadeUpB.esm", "MadeUpC.esm", "MadeUpD.esm"];
        foreach (string p in four) NoMaster(p);
        string save = Save("x.sfs", four, []);

        var report = Check(save, limit: 2);
        Same("No problems were found, but not everything was checked. Q2 to Q4 couldn't fully check MadeUpA.esm, MadeUpB.esm, MadeUpC.esm and 1 more.",
            0, [.. four.Select(p => $"Q2 to Q4 | {p} | {NoPlugin}")], report);
        Assert.Contains($"    not checked by Q2 to Q4: MadeUpA.esm, MadeUpB.esm and 2 more ({NoPlugin})", report.Text);
        Assert.Contains($"    not checked by Q2 to Q4: 4 more ({NoPlugin})", Check(save, limit: 0).Text);
    }

    [Fact]
    public void Solo_never_says_healthy_when_the_after_save_was_not_checked_in_full()
    {
        NoMaster("MadeUpPatch.esm");
        Release084Tests.Plugin(data, "MadeUpOther.esm");
        string[] plugins = ["MadeUpPatch.esm", "MadeUpOther.esm"];
        const string Left = "S3 couldn't fully check MadeUpPatch.esm. Q2 to Q4 couldn't fully check MadeUpPatch.esm.";
        string before = Save("a.sfs", plugins, [0x01000800]);
        void Is(int code, string verdict, string after)
        {
            var o = Solo.RunPair(before, after, data, "en", 10, docs);
            Assert.Equal((code, verdict), (o.ExitCode, o.Verdict));
            foreach (string text in new[] { o.Text, o.FullText })
            {
                string[] lines = text.Split(Environment.NewLine);
                Assert.Contains("Verdict: " + verdict, lines);
                Assert.Contains($"  not checked by S3: MadeUpPatch.esm ({NoKind})", lines);
                Assert.Contains($"  not checked by Q2 to Q4: MadeUpPatch.esm ({NoPlugin})", lines);
            }
        }

        Is(0, $"Nothing new to worry about was found in the after save, but not everything was checked. {Left}", Save("bb.sfs", plugins, [0x01000800]));
        Is(1, $"1 new note(s). Not everything was checked. {Left}", Save("ccc.sfs", [.. plugins, "MadeUpRemoved.esm"], [0x01000800]));
        Is(2, $"1 new problem(s): read them before playing on. Not everything was checked. {Left}", Save("dddd.sfs", plugins, [0x01000800, 0x02000900]));
    }

    [Fact]
    public void Redact_hides_the_names_in_the_verdict_and_in_what_was_left_out()
    {
        NoMaster("Kestrel Armor.esm");
        string save = Save("x.sfs", ["Kestrel Armor.esm"], [0x01000800]), after = Save("yy.sfs", ["Kestrel Armor.esm"], [0x01000800]);
        Redact.Enable();

        var report = Check(save);
        Assert.Contains("No problems were found, but not everything was checked. S3 couldn't fully check <player> Armor.esm. Q2 to Q4 couldn't fully check <player> Armor.esm.", report.Text);
        Assert.Equal(["S3 | <player> Armor.esm", "Q2 to Q4 | <player> Armor.esm"], NotChecked(report.Json).Select(l => l[..l.LastIndexOf(" | ")]));
        string solo = Redact.Apply(Solo.RunPair(save, after, data, "en", 10, docs).FullText);
        Assert.Contains("not checked by S3: <player> Armor.esm", solo);
        foreach (string text in new[] { string.Join("\n", report.Text), report.Json.GetRawText(), solo }) Assert.DoesNotContain("Kestrel", text);
    }

    [Fact]
    public void The_program_prints_the_new_verdict_and_ends_with_exit_code_0()
    {
        NoMaster("MadeUpPatch.esm");
        string save = Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800]);

        var (code, text, _) = Release084Tests.Run("check", save, "--data", data);
        Assert.Equal(0, code);
        Assert.Contains("No problems were found, but not everything was checked. S3 couldn't fully check MadeUpPatch.esm.", text);
        Assert.DoesNotContain("Healthy", text);
    }

    const int Light = 0x100, Medium = 0x400;   // the plugin header's flags

    /// <summary>A finding that this many forms of MadeUpPatch.esm are gone, and nothing left out.</summary>
    static void Gone(int forms, (string Verdict, string[] Text, JsonElement Json, int Code) report)
    {
        Same("1 problem(s), 0 warning(s), 0 note(s).", 2, [], report);
        Assert.Contains($"  PROBLEM MadeUpPatch.esm: {forms} forms no longer exist in the plugin", report.Text);
    }

    [Fact]
    public void S3_checks_a_plugin_that_only_the_Documents_folder_holds()
    {
        Release084Tests.Plugin(docs, "MadeUpPatch.esm");

        Same("Healthy: no problems found.", 0, [], Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800])));
        Gone(1, Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800, 0x01000900])));
    }

    [Theory]
    [InlineData(Light, false)]
    [InlineData(Light, true)]
    [InlineData(Medium, false)]
    [InlineData(Medium, true)]
    public void S3_checks_a_plugin_only_in_Documents_whose_light_or_medium_master_is_in_either_folder(int kind, bool masterInData)
    {
        Release084Tests.Plugin(masterInData ? data : docs, "MadeUpCreation.esm", kind);
        Release084Tests.Plugin(docs, "MadeUpPatch.esm", master: "MadeUpCreation.esm");
        string[] creation = ["MadeUpCreation.esm"];
        string Made(params uint[] quests) => Save("x.sfs", ["MadeUpPatch.esm"], quests,
            light: kind == Light ? creation : null, medium: kind == Medium ? creation : null);

        Same("Healthy: no problems found.", 0, [], Check(Made(0x01000800)));
        Gone(1, Check(Made(0x01000800, 0x01000900)));
    }

    [Fact]
    public void S3_checks_a_light_plugin_that_only_the_Documents_folder_holds()
    {
        Release084Tests.Plugin(docs, "MadeUpCreation.esm", Light);   // it has no forms at all

        var report = Check(Save("x.sfs", [], [0xFE000900], light: ["MadeUpCreation.esm"]));

        Same("1 problem(s), 0 warning(s), 0 note(s).", 2, [], report);
        Assert.Contains("  PROBLEM MadeUpCreation.esm: 1 forms no longer exist in the plugin", report.Text);
    }

    [Fact]
    public void S3_does_not_check_a_plugin_only_in_Documents_whose_master_is_in_neither_folder_and_the_report_has_the_warning()
    {
        Release084Tests.Plugin(docs, "MadeUpPatch.esm", master: "MadeUpGone.esm");
        string why = $"master MadeUpGone.esm isn't in {docs} or {data}";

        var report = Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800, 0x01000900]));

        Same("No problems were found, but not everything was checked. S3 couldn't fully check MadeUpPatch.esm. Q2 to Q4 couldn't fully check MadeUpPatch.esm.",
            0, [$"S3 | MadeUpPatch.esm | {why}", $"Q2 to Q4 | MadeUpPatch.esm | {NoPlugin}"], report);
        Assert.Contains($"    not checked: MadeUpPatch.esm, 2 form(s) not found ({why})", report.Text);
        string warning = $"MadeUpPatch.esm: {why}; counted as a full plugin";
        Assert.Contains($"WARNING reading plugins: {warning}", report.Text);
        Assert.Equal([warning], report.Json.GetProperty("pluginWarnings").EnumerateArray().Select(w => w.GetString()));
    }

    [Fact]
    public void S3_reads_the_Data_copy_of_a_plugin_that_both_folders_hold()
    {
        Release084Tests.Plugin(data, "MadeUpPatch.esm", Light);   // no forms
        Release084Tests.Plugin(docs, "MadeUpPatch.esm");

        Gone(1, Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800])));
    }

    [Fact]
    public void An_example_names_the_record_of_a_plugin_that_only_the_Documents_folder_holds()
    {
        Release084Tests.Plugin(docs, "MadeUpPatch.esm");

        var report = Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800], refersTo: 0x01000900));

        Gone(1, report);
        Assert.Contains(report.Text, l => l.EndsWith("referenced by 01000800 MadeUpPatch.esm:800 ((no name)  [MadeUpQuest])"));
    }

    [Fact]
    public void Solo_reports_a_form_that_is_newly_gone_from_a_plugin_only_in_Documents()
    {
        Release084Tests.Plugin(docs, "MadeUpPatch.esm");
        string before = Save("a.sfs", ["MadeUpPatch.esm"], [0x01000800]), after = Save("bb.sfs", ["MadeUpPatch.esm"], [0x01000800, 0x01000900]);

        var o = Solo.RunPair(before, after, data, "en", 10, docs);

        Assert.Equal((2, "1 new problem(s): read them before playing on."), (o.ExitCode, o.Verdict));
        Assert.Equal(0, Solo.RunPair(after, Save("ccc.sfs", ["MadeUpPatch.esm"], [0x01000800, 0x01000900]), data, "en", 10, docs).ExitCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void S3_checks_none_of_51_plugins_whose_master_is_in_neither_folder(bool inDocuments)
    {
        string[] names = [.. Enumerable.Range(1, 51).Select(i => $"MadeUpPatch{i:00}.esm")];
        foreach (string n in names) Release084Tests.Plugin(inDocuments ? docs : data, n, master: "MadeUpGone.esm");

        var report = Check(Save("x.sfs", names, [.. names.Select((_, i) => (uint)(i + 1) << 24 | 0x800)]));

        Assert.Equal(0, report.Code);
        Assert.DoesNotContain(report.Text, l => l.Contains("PROBLEM"));
        string why = inDocuments ? $"master MadeUpGone.esm isn't in {docs} or {data}" : NoKind;
        Assert.Equal(names.Select(n => $"    not checked: {n}, 1 form(s) not found ({why})"), report.Text.Where(l => l.StartsWith("    not checked: ")).Order());
        Assert.Equal(names.Select(n => $"S3 | {n} | {why}"), NotChecked(report.Json).Where(l => l.StartsWith("S3")).Order());
    }

    [Fact]
    public void S3_still_finds_out_why_and_what_is_gone_when_missing_string_files_filled_the_warnings()
    {
        // 50 plugins with a quest whose name is in a string file that isn't there: a warning for each.
        string[] names = [.. Enumerable.Range(1, 50).Select(i => $"MadeUpNamed{i:00}.esm")];
        foreach (string n in names)
        {
            var mod = new StarfieldMod(ModKey.FromFileName(n), StarfieldRelease.Starfield);
            mod.Quests.Add(new Quest(new FormKey(mod.ModKey, 0x800), StarfieldRelease.Starfield) { EditorID = "MadeUpQuest", Name = "abc" });
            string path = Path.Combine(data, n);
            mod.WriteToBinary(path);
            byte[] bytes = File.ReadAllBytes(path);
            bytes[8] |= 0x80;   // localized: the name's four bytes are now a number in the string file
            File.WriteAllBytes(path, bytes);
        }
        NoMaster("MadeUpPatch.esm");
        Release084Tests.Plugin(data, "MadeUpOther.esm");
        uint[] quests = [.. names.Select((_, i) => (uint)(i + 1) << 24 | 0x800), 51u << 24 | 0x800, 52u << 24 | 0x900];

        var ctx = SaveContext.Open(Save("x.sfs", [.. names, "MadeUpPatch.esm", "MadeUpOther.esm"], quests), data, "en", docs);
        var s3 = Structure.Run(ctx, 10).Single(r => r.Rule == "S3");

        Assert.Equal(50, ctx.Game.Warnings.Count(w => w.EndsWith("; names are left out")));
        Assert.Equal(["madeupother.esm"], s3.Findings.Select(f => f.Key));   // really gone
        Assert.Equal([new Skipped("S3", "MadeUpPatch.esm", NoKind)], s3.NotChecked);
    }

    /// <summary>A made-up zip as the log collector's p option makes it: a before and an after save.</summary>
    string Zip(string before = @"saves\before-a.sfs", string after = @"saves\after-b.sfs")
    {
        string path = Path.Combine(temp.Path, "StarfieldLogs-made-up.zip");
        using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
        foreach (var (name, bytes) in new[] { (before, new byte[] { 1 }), (after, new byte[] { 2, 3 }) })
        {
            using var s = zip.CreateEntry(name).Open();
            s.Write(bytes);
        }
        return path;
    }

    [Release084Tests.UnreadableFact]
    public void Solo_names_the_zip_that_this_account_may_not_read()
    {
        string zip = Zip();
        using var locked = new Release084Tests.Unreadable(zip);

        var (code, _, error) = Release084Tests.Run("solo", zip, "--data", data);

        Assert.Equal(3, code);
        Assert.StartsWith($"error: couldn't read the zip {zip}: ", error);
        Assert.Contains("fix: check that you may read the zip (its access rights)", error);
    }

    [Fact]
    public void Solo_names_the_temporary_folder_that_cannot_be_written()
    {
        string zip = Zip(), notAFolder = temp.File("not-a-folder", [1]);
        string[] variables = ["TMP", "TMPDIR"];   // Windows reads TMP first, Linux reads TMPDIR
        string?[] old = [.. variables.Select(Environment.GetEnvironmentVariable)];
        (int Code, string Out, string Error) run;
        try
        {
            foreach (string v in variables) Environment.SetEnvironmentVariable(v, notAFolder);
            run = Release084Tests.Run("solo", zip, "--data", data);
        }
        finally
        {
            for (int i = 0; i < variables.Length; i++) Environment.SetEnvironmentVariable(variables[i], old[i]);
        }

        Assert.Equal(3, run.Code);
        Assert.StartsWith($"error: couldn't write the temporary folder {Path.Combine(notAFolder, "sf-save-health-solo-")}", run.Error);
        Assert.Contains($"fix: check that you may write in {notAFolder} and that its drive has room", run.Error);
    }

    [Fact]
    public void A_save_that_cannot_be_copied_out_of_the_zip_names_the_temporary_folder()
    {
        string gone = Path.Combine(temp.Path, "gone");

        var error = Assert.Throws<UserError>(() => Solo.Extract(Zip(), gone));

        Assert.StartsWith($"couldn't write the temporary folder {gone}: ", error.Message);
    }

    [Theory]
    [InlineData("saves/before-/Q:made-up.sfs", "saves/after-b.sfs")]
    [InlineData("saves/before-a.sfs", "saves/after-/Q:made-up.sfs")]
    public void A_save_name_with_a_drive_in_the_zip_is_refused(string before, string after)
    {
        // Windows would write such a save to that drive's current folder instead of the temporary folder.
        string zip = Zip(before, after), outDir = Directory.CreateDirectory(Path.Combine(temp.Path, "out")).FullName;

        var error = Assert.Throws<UserError>(() => Solo.Extract(zip, outDir));

        Assert.Equal("StarfieldLogs-made-up.zip holds a save with a colon in its name (Q:made-up.sfs), which can point outside the temporary folder", error.Message);
        Assert.Empty(Directory.GetFileSystemEntries(outDir));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_log_says_when_a_masters_kind_came_from_the_Documents_folder(bool patchInDocuments)
    {
        // The master is only in the folder that the patch isn't in.
        Release084Tests.Plugin(patchInDocuments ? data : docs, "MadeUpCreation.esm", Light);
        Release084Tests.Plugin(patchInDocuments ? docs : data, "MadeUpPatch.esm", master: "MadeUpCreation.esm");
        string log = Path.Combine(temp.Path, "log.txt");
        Log.Open(log, false);

        Check(Save("x.sfs", ["MadeUpPatch.esm"], [0x01000800], light: ["MadeUpCreation.esm"]));
        Log.Close();

        string[] lines = [.. File.ReadAllLines(log).Where(l => l.Contains("plugin data:"))];
        // For the Documents reader the parser's "second folder" is Data, so nothing is passed on from it.
        if (patchInDocuments) Assert.Empty(lines);
        else Assert.EndsWith("plugin data: MadeUpPatch.esm: master MadeUpCreation.esm is only in the Documents folder: light plugin", Assert.Single(lines));
    }
}
