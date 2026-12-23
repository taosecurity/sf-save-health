using SfsReader;

namespace SaveHealth.Rules;

/// <summary>S1-S3: leftovers of removed mods and forms that no longer exist (moved from sfs-reader's check command,
/// 2026-11-10; same counts). Looks at every change record's own form and every plugin form it references.</summary>
public static class Structure
{
    sealed record Use(FormRef Form, ChangeRecord Record, bool IsReference);

    public static List<RuleResult> Run(SaveContext ctx, int limit)
    {
        var (g, body) = (ctx.Save, ctx.Body);
        var uses = body.Records.Select(r => new Use(r.Form, r, false))
            .Concat(body.Records.SelectMany(r => r.References.Select(x => new Use(x, r, true))))
            .Where(u => !u.Form.IsNull && !u.Form.IsCreated).ToList();
        Log.Write($"structure: {body.Records.Count} change records, {uses.Count(u => u.IsReference)} references to plugin forms, {g.Plugins.Count} plugins");
        return [S1(ctx, uses), S2(ctx, uses, limit), S3(ctx, uses, limit)];
    }

    static RuleResult S1(SaveContext ctx, List<Use> uses)
    {
        var g = ctx.Save;
        var missing = g.Plugins.Where(p => !ctx.HasPlugin(p.Name)).ToList();
        var findings = new List<Finding>();
        int leftovers = 0;
        foreach (var p in missing)
        {
            var mine = uses.Where(u => u.Form.Plugin.Equals(p.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            int records = mine.Count(u => !u.IsReference), refs = mine.Count(u => u.IsReference);
            string label = p.CreationName is { Length: > 0 } c ? $"{p.Name} [{c}]" : p.Name;
            Log.Write($"S1 {p.Name}: not in Data; {records} change records, {refs} references");
            if (records + refs > 0) leftovers++;
            findings.Add(new Finding("S1", records + refs > 0 ? Level.Problem : Level.Note, Reliability.Exact, p.Name.ToLowerInvariant(),
                $"{p.Kind} plugin missing: {label}",
                records + refs > 0
                    ? "The save was made with this plugin and still holds data for it, but it isn't installed now. If you removed the mod on purpose, that data stays behind; if not, reinstall it before playing."
                    : "The save was made with this plugin, which isn't installed now. It left nothing behind in the change forms (its scripts are not checked yet).",
                [$"{records:N0} change records, {refs:N0} references inside records"]));
        }
        var summary = new List<string> { $"{missing.Count} of {g.Plugins.Count} plugins in the save are missing from the Data folder ({leftovers} with data left behind)" };
        if (missing.Count >= 5 && missing.Count * 4 >= g.Plugins.Count)
            summary.Add("That's a lot: the installed mods probably belong to a different load order (another Vortex profile?) than the one this save was made with. Switch to that profile, or point --data at its Data folder, before trusting S1.");
        return new RuleResult("S1", "Plugins in the save that are missing from the Data folder", findings, summary);
    }

    static RuleResult S2(SaveContext ctx, List<Use> uses, int limit)
    {
        var unresolved = uses.Where(u => u.Form.Plugin.StartsWith('?')).ToList();
        Log.Write($"S2: {unresolved.Count} form IDs past the plugin list");
        var findings = new List<Finding>();
        if (unresolved.Count > 0)
            findings.Add(new Finding("S2", Level.Problem, Reliability.Exact, "s2", $"{unresolved.Count:N0} form IDs point past the save's plugin list",
                "These form IDs name a plugin slot the save's own plugin list doesn't have. The save may be damaged.",
                Examples(unresolved, ctx, limit)) { Count = unresolved.Count });
        return new RuleResult("S2", "Form IDs that point past the save's plugin list", findings, [$"{unresolved.Count:N0} found"]);
    }

    static RuleResult S3(SaveContext ctx, List<Use> uses, int limit)
    {
        foreach (var grp in uses.GroupBy(u => u.Form.Plugin, StringComparer.OrdinalIgnoreCase))
            ctx.Source(grp.Key)?.Load(grp.Key, grp.Select(u => u.Form.LocalId).Distinct(), warnMissing: false);
        var gone = uses.Where(u => ctx.Source(u.Form.Plugin) is { } from && from.Get(u.Form) is null).ToList();
        // Engine forms (low IDs such as 3A6) exist in the game itself, not in Starfield.esm (seen in the ships work).
        var engine = gone.Where(u => u.Form.Plugin.Equals("Starfield.esm", StringComparison.OrdinalIgnoreCase) && u.Form.LocalId < 0x800).ToList();
        gone = gone.Except(engine).ToList();
        // A plugin with a master the reader finds neither in the --data folder nor in the Documents one: the reader counts
        // that master as a full plugin (its warning says so), so when it is a light or medium one,
        // it takes the plugin's own forms for a master's. Such a plugin's forms can't be called gone. A master the save lists
        // as a full plugin was counted right, so it is no reason to skip the plugin.
        // Nor can the forms of a plugin the reader couldn't read (a damaged Data copy; the quest checks may read a good one
        // in the Documents folder).
        var notChecked = new List<string>();
        var skipped = new List<Skipped>();
        foreach (var grp in gone.GroupBy(u => u.Form.Plugin, StringComparer.OrdinalIgnoreCase).ToList())
        {
            const string Tail = "; counted as a full plugin";
            var from = ctx.Source(grp.Key)!;
            // The reader keeps its first 50 warnings only. With that many, this plugin's may be missing, so a reader of its
            // own reads the plugin again.
            if (from.Warnings.Count >= 50)
            {
                from = new GameData(from.DataDir, from.Language, from.MastersDir);
                from.Load(grp.Key, grp.Select(u => u.Form.LocalId).Distinct(), warnMissing: false);
            }
            var mine = from.Warnings.Where(w => w.StartsWith($"{grp.Key}: ", StringComparison.OrdinalIgnoreCase)).Select(w => w[(grp.Key.Length + 2)..]).ToList();
            var why = mine.Where(w => w.EndsWith(Tail)).Select(w => w[..^Tail.Length])
                .Where(w => !ctx.Save.Plugins.Any(p => p.Kind == "full" && w.Contains($"master {p.Name} ", StringComparison.OrdinalIgnoreCase)))
                .Concat(mine.Where(w => w.StartsWith("can't read its header (") || w.StartsWith("can't read its records ("))).ToList();
            if (why.Count == 0) continue;
            notChecked.Add($"not checked: {grp.Key}, {grp.Select(u => u.Form.FormId).Distinct().Count():N0} form(s) not found ({string.Join("; ", why)})");
            skipped.Add(new Skipped("S3", grp.Key, string.Join("; ", why)));
            Log.Write($"S3 {notChecked[^1]}");
            gone = gone.Except(grp).ToList();
        }
        var findings = new List<Finding>();
        foreach (var grp in gone.GroupBy(u => u.Form.Plugin, StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Count()))
        {
            int distinct = grp.Select(u => u.Form.FormId).Distinct().Count();
            bool official = IsOfficial(grp.Key);
            Log.Write($"S3 {grp.Key}: {distinct} distinct forms not found{(official ? " (official plugin: note)" : "")}");
            findings.Add(new Finding("S3", official ? Level.Note : Level.Problem, Reliability.Exact, grp.Key.ToLowerInvariant(),
                $"{grp.Key}: {distinct:N0} forms no longer exist in the plugin",
                official
                    ? "The save refers to forms this official Bethesda plugin doesn't have any more. In long playthroughs these are left over from earlier game updates (seen in 8 Xbox saves made since 2024, 2026-11-10); the game ignores them."
                    : "The save refers to forms this plugin doesn't have any more (the mod was probably updated and removed or renumbered them). Things tied to them may be missing or broken.",
                Examples(grp.ToList(), ctx, limit)) { Count = distinct });
        }
        int total = gone.Select(u => u.Form.FormId).Distinct().Count();
        var summary = new List<string> { $"{total:N0} distinct ({gone.Count(u => !u.IsReference):N0} change records, {gone.Count(u => u.IsReference):N0} references)" };
        if (engine.Count > 0)
            summary.Add($"not counted: {engine.Select(u => u.Form.FormId).Distinct().Count()} engine form(s) below Starfield.esm:800, which live in the game itself");
        summary.AddRange(notChecked);
        return new RuleResult("S3", "Forms not found in their plugin", findings, summary) { NotChecked = skipped };
    }

    /// <summary>Bethesda's own plugins: the game, its DLC, the edition extras, ship blueprints and Bethesda Creations
    /// (SFBGSxxx and their parts such as SFBGSxxx_a, Trackers Alliance sfta01-06). The one list every rule uses.</summary>
    public static bool IsOfficial(string plugin) => System.Text.RegularExpressions.Regex.IsMatch(plugin,
        @"^(Starfield|ShatteredSpace|Constellation|OldMars|BlueprintShips-[^.]+|SFBGS[0-9A-F]{3}(?:_[^.]+)?|sfta\d\d)\.esm$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    static List<string> Examples(List<Use> list, SaveContext ctx, int limit)
    {
        var lines = new List<string>();
        foreach (var u in list.GroupBy(u => u.Form.FormId).Take(limit))
        {
            var first = u.First();
            string owner = ctx.Source(first.Record.Form.Plugin)?.Describe(first.Record.Form) is { Length: > 0 } d ? d : $"save form type {first.Record.FormType}";
            string where = first.IsReference
                ? $"referenced by {first.Record.Form} ({owner})"
                : $"change record #{first.Record.Index}, save form type {first.Record.FormType}";
            lines.Add($"{first.Form,-36} {where}{(u.Count() > 1 ? $"  (+{u.Count() - 1} more uses)" : "")}");
        }
        int more = list.Select(u => u.Form.FormId).Distinct().Count() - limit;
        if (more > 0) lines.Add($"... {more:N0} more (use --limit N)");
        return lines;
    }
}
