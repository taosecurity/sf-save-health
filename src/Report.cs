using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SaveHealth;

/// <summary>Turns rule results into a plain-text or JSON report, and the exit code.</summary>
public static class Report
{
    public static int ExitCode(IEnumerable<RuleResult> results)
    {
        var all = results.SelectMany(r => r.Findings).ToList();
        return all.Any(f => f.Level == Level.Problem) ? 2 : all.Count > 0 ? 1 : 0;
    }

    public static string Verdict(IEnumerable<RuleResult> results)
    {
        var all = results.SelectMany(r => r.Findings).ToList();
        int p = all.Count(f => f.Level == Level.Problem), w = all.Count(f => f.Level == Level.Warning), n = all.Count(f => f.Level == Level.Note);
        string found = $"{p} problem(s), {w} warning(s), {n} note(s).", skipped = SkippedText(results);
        if (skipped.Length == 0) return all.Count == 0 ? "Healthy: no problems found." : found;
        return (all.Count == 0 ? "No problems were found, but not everything was checked. " : $"{found} Not everything was checked. ") + skipped;
    }

    /// <summary>The verdict's sentences on what the rules left out: one for each rule, with at most three names. Empty when
    /// nothing was left out.</summary>
    internal static string SkippedText(IEnumerable<RuleResult> results) => string.Join(" ", results.SelectMany(r => r.NotChecked)
        .GroupBy(s => s.Rule).Select(g => $"{g.Key} couldn't fully check {Names(g, 3)}."));

    /// <summary>The report's lines on what was left out: one for each rule and reason, with at most <paramref name="limit"/> names.</summary>
    internal static IEnumerable<string> SkippedLines(IEnumerable<Skipped> skipped, int limit) =>
        skipped.GroupBy(s => (s.Rule, s.Why)).Select(g => $"not checked by {g.Key.Rule}: {Names(g, limit)} ({g.Key.Why})");

    static string Names(IEnumerable<Skipped> skipped, int max)
    {
        var all = skipped.Select(s => s.What).ToList();
        if (all.Count <= max) return string.Join(", ", all);
        return (max > 0 ? string.Join(", ", all.Take(max)) + " and " : "") + $"{all.Count - max:N0} more";
    }

    public static string Text(SaveContext ctx, List<RuleResult> results)
    {
        var g = ctx.Save;
        var sb = new StringBuilder();
        sb.AppendLine($"sf-save-health {typeof(Report).Assembly.GetName().Version?.ToString(3)}: {Path.GetFileName(ctx.Path)}");
        sb.AppendLine($"  {Redact.Name(g.PlayerName)}, level {g.PlayerLevel}, {g.Location}, playtime {g.PlaytimeText}, saved {g.SaveTimeUtc:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine($"  {g.Plugins.Count} plugins in the save; checked against {ctx.CheckedAgainst}");
        foreach (var r in results)
        {
            sb.AppendLine();
            sb.AppendLine($"{r.Rule}. {r.Name}: {string.Join("; ", r.Summary.Take(1))}");
            foreach (var s in r.Summary.Skip(1)) sb.AppendLine($"    {s}");
            foreach (var f in r.Findings.OrderByDescending(f => f.Level))
            {
                sb.AppendLine($"  {f.Level.ToString().ToUpperInvariant(),-7} {f.Title}{(f.Reliability == Reliability.Heuristic ? "  (heuristic)" : "")}");
                foreach (var e in f.Evidence) sb.AppendLine($"            {e}");
            }
            // One explanation per kind of finding, not per finding.
            foreach (var m in r.Findings.Select(f => (f.Level, f.Meaning)).Distinct().OrderByDescending(x => x.Level))
                sb.AppendLine($"    What it means ({m.Level.ToString().ToLowerInvariant()}): {m.Meaning}");
        }
        sb.AppendLine();
        sb.AppendLine(Verdict(results));
        sb.AppendLine("Not checked yet: Papyrus script data (orphaned scripts, stuck stacks).");
        foreach (var w in PluginWarnings(ctx)) sb.AppendLine($"WARNING reading plugins: {w}");
        return sb.ToString();
    }

    /// <summary>The plugin reader's warnings that a report shows. A string file that is missing or can't be read only
    /// leaves out display names, so those warnings (known by the end of their text) go to the log instead.</summary>
    internal static List<string> PluginWarnings(SaveContext ctx)
    {
        var all = ctx.Game.Warnings.Concat(ctx.Documents?.Warnings ?? []).ToList();
        var names = all.Where(w => w.EndsWith("; names are left out")).ToList();
        foreach (var w in names) Log.Write($"plugin data: {w}");
        return all.Except(names).ToList();
    }

    /// <summary>The report as JSON, with redaction already applied (<see cref="Redact.JsonStrings"/>).</summary>
    public static string Json(SaveContext ctx, List<RuleResult> results) => Redact.JsonPlaceholders(JsonSerializer.Serialize(new
    {
        schema = "savehealth-report/1",
        version = typeof(Report).Assembly.GetName().Version?.ToString(3),
        save = new { file = Path.GetFileName(ctx.Path), ctx.Save.SaveVersion, ctx.Save.PlayerLevel, plugins = ctx.Save.Plugins.Count },
        data = ctx.Game.DataDir,
        documentsData = ctx.Documents?.DataDir,
        verdict = Verdict(results),
        exitCode = ExitCode(results),
        notChecked = results.SelectMany(r => r.NotChecked).Select(s => new { rule = s.Rule, what = s.What, why = s.Why }),
        rules = results,
        pluginWarnings = PluginWarnings(ctx),
    }, new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter(), new Redact.JsonStrings() } }));
}
