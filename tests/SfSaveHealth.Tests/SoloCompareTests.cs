using SaveHealth;
using SaveHealth.Rules;
using SfsReader;
using Xunit;

namespace SfSaveHealth.Tests;

/// <summary>solo's before/after comparison: quests and findings are matched across the two saves. Made-up quests and
/// findings only; the form IDs are those a save would give when its plugin list changes.</summary>
public class SoloCompareTests
{
    // A save numbers each form by its own plugin list: Mod.esm is plugin 01 in the before save (form ID 01000801), and 02
    // in the after save (02000801) once NewMod.esm is added in front of it. The plugin name and the number inside it
    // (801) stay the same, and those are what a quest is matched by.
    static QuestRules.Snapshot Quest(string plugin, uint localId, string status = "running", ushort? stage = 10) =>
        new(plugin, localId, $"MyQuest ({plugin}:{localId:X})", status, stage, false);

    [Fact]
    public void A_plugin_added_before_a_quest_plugin_changes_no_quest()
    {
        var before = new[] { Quest("Starfield.esm", 0x1E0D3), Quest("Mod.esm", 0x801) };
        var after = new[] { Quest("Starfield.esm", 0x1E0D3), Quest("Mod.esm", 0x801) };
        Assert.Empty(Solo.QuestChanges(before, after));
    }

    [Fact]
    public void A_moved_quest_that_changed_shows_once_as_changed()
    {
        var before = new[] { Quest("Mod.esm", 0x801, stage: 10) };
        var after = new[] { Quest("MOD.ESM", 0x801, stage: 20) };
        var changes = Solo.QuestChanges(before, after);
        Assert.Single(changes);
        Assert.StartsWith("  changed  ", changes[0]);
        Assert.Contains("stage 10 -> running, stage 20", changes[0]);
    }

    [Fact]
    public void New_and_gone_quests_are_still_listed()
    {
        var before = new[] { Quest("Mod.esm", 0x801) };
        var after = new[] { Quest("Mod.esm", 0x802) };
        var changes = Solo.QuestChanges(before, after);
        Assert.Equal(2, changes.Count);
        Assert.Contains(changes, c => c.StartsWith("  new      ") && c.Contains("Mod.esm:802"));
        Assert.Contains(changes, c => c.StartsWith("  gone     ") && c.Contains("Mod.esm:801"));
    }

    [Fact]
    public void Q2_and_Q3_keys_ignore_the_saves_plugin_numbering()
    {
        var a = new FormRef { FormId = 0x01000801, Plugin = "Mod.esm", LocalId = 0x801 };
        var b = new FormRef { FormId = 0x02000801, Plugin = "mod.ESM", LocalId = 0x801 };
        Assert.Equal(QuestRules.QuestKey(a), QuestRules.QuestKey(b));
        Assert.NotEqual(QuestRules.QuestKey(a), QuestRules.QuestKey(a with { LocalId = 0x802, FormId = 0x01000802 }));
        Assert.NotEqual(QuestRules.QuestKey(a), QuestRules.QuestKey(a with { Plugin = "Other.esm" }));

        Finding Q2(FormRef f) => new("Q2", Level.Warning, Reliability.Exact, QuestRules.QuestKey(f), "t", "m", []);
        Assert.Empty(Solo.NewFindings([Q2(a)], [Q2(b)]));
    }

    static Finding B1(Level level, int created) => new("B1", level, Reliability.Heuristic, "b1", $"{created} created", "m", []) { Count = created };

    [Fact]
    public void B1_is_not_new_when_only_its_count_grows()
    {
        Assert.Empty(Solo.NewFindings([B1(Level.Note, 70_000)], [B1(Level.Note, 75_000)]));
        Assert.Empty(Solo.NewFindings([B1(Level.Warning, 160_000)], [B1(Level.Warning, 170_000)]));
    }

    [Fact]
    public void B1_is_new_when_its_level_rises_or_it_first_appears()
    {
        var rose = Solo.NewFindings([B1(Level.Note, 140_000)], [B1(Level.Warning, 155_000)]);
        Assert.Single(rose);
        Assert.Equal(Level.Warning, rose[0].F.Level);
        Assert.Equal(140_000, rose[0].Was);

        var first = Solo.NewFindings([], [B1(Level.Note, 61_000)]);
        Assert.Single(first);
        Assert.Null(first[0].Was);
    }

    [Fact]
    public void Other_findings_still_count_as_new_when_they_grow()
    {
        Finding S1(int n) => new("S1", Level.Problem, Reliability.Exact, "gone.esm", "t", "m", []) { Count = n };
        var grew = Solo.NewFindings([S1(3)], [S1(5)]);
        Assert.Single(grew);
        Assert.Equal(3, grew[0].Was);
        Assert.Empty(Solo.NewFindings([S1(5)], [S1(5)]));
    }
}
