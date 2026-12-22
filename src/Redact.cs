using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SaveHealth;

/// <summary>--redact: hides what could identify the player in everything the tool writes (the text and JSON reports, the
/// saved solo report, error messages and the log), so a report can be posted publicly. It hides the character's name
/// (as text, and as the hex code the game puts in save file names), the Windows user name, the computer name and the
/// user profile folder. Finding counts, plugin names, form IDs and quest names stay, because they are what a report
/// is for.</summary>
public static class Redact
{
    public const string Player = "<player>";

    static bool on;
    static readonly List<(Regex Pattern, string With)> profile = [];
    static readonly List<(string Name, string Parent)> profileNames = [];   // the last part of each profile folder, and a pattern for the folder it is in

    // The names to hide in any text, the longest first: a character's name can hold the Windows user name (Sam Kestrel for
    // the user sam), and hiding the user name first would leave the rest of it readable.
    static readonly List<(string Word, Regex Pattern, string With)> rules = [];

    // The parts (folders and file names) of the paths this run uses, and the names to hide in them. A path may join a
    // name to other words with an underscore (Kestrel_saves), which in other text marks an editor ID or a plugin name
    // (Kestrel_Armor.esm), so the looser rule applies to these parts only. The longest name comes first here too.
    static readonly HashSet<(string Text, bool Alone)> pathParts = [];
    static readonly List<(string Word, string With, RegexOptions Case)> pathWords = [];
    static List<(Regex Pattern, string With, bool First)>? pathRules;   // built from the two when first needed

    /// <summary>Starfield save names: Save12_143C1F9E M 536F6C6F _ ... (player ID, sex, the name in hex, then the rest).
    /// Some saves have "_" instead of the sex letter (Save3_143C1F9E_536F6C6F_...). The hex name is hidden even before
    /// the save is read.</summary>
    static readonly Regex SaveNameHex = new(@"(?<=(?:Save|Autosave|Quicksave|Exitsave)\d*_[0-9A-Fa-f]{8}[MFmf_]?)[0-9A-Fa-f]{2,}(?=_)",
        RegexOptions.CultureInvariant);

    /// <summary>The start of a save name as the game writes it.</summary>
    static readonly Regex SaveName = new(@"(?:Save|Autosave|Quicksave|Exitsave)\d*_[0-9A-Fa-f]{8}", RegexOptions.CultureInvariant);

    public static bool On => on;

    static int expected = 1, added;

    /// <summary>True once every expected save has been read (<see cref="AddPlayer"/>, once per save); the log waits for it.</summary>
    public static bool HasPlayer => added >= expected;

    /// <summary>How many saves will be read (1 for check, 2 for solo), so the log holds its lines until the last
    /// character name is known: two saves of a solo pair can be different characters.</summary>
    public static void ExpectPlayers(int count) => expected = Math.Max(count, 1);

    /// <summary>Turns redaction on. Call before the log opens, so the log's first line is redacted too.</summary>
    /// <param name="args">the command line; each word that isn't an option may be a path (<see cref="AddPath"/>)</param>
    public static void Enable(params string[] args)
    {
        on = true;
        var users = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Environment.UserName };
        foreach (var dir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable("HOME") })
            if (dir is { Length: > 3 })
            {
                string d = dir.TrimEnd('\\', '/'), name = Path.GetFileName(d);
                profileNames.Add((name, string.Join('|', Forms(d[..^name.Length]).Select(Regex.Escape))));
                foreach (var form in Forms(d))
                    profile.Add((new Regex(Regex.Escape(form), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                        OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~"));
                // Not always the user name (sam.CONTOSO for sam in a domain): hiding only sam would leave the rest in a path.
                if (name.Length > 1 && users.Add(name)) AddPathWord(name, "<user>", RegexOptions.IgnoreCase);
            }
        AddWord(Environment.UserName, "<user>");
        AddWord(Environment.MachineName, "<computer>");
        foreach (var a in args)
            if (!a.StartsWith("--")) AddPath(a);
    }

    /// <summary>A folder as written, with JSON's doubled backslashes (and its \uXXXX escapes), and with forward slashes.</summary>
    static IEnumerable<string> Forms(string d) =>
        new[] { d, d.Replace("\\", "\\\\"), Json(d), d.Replace('\\', '/'), Json(d.Replace('\\', '/')) }.Distinct();

    /// <summary>Hides names in the parts of this path too where they touch an underscore, and a character name of one or
    /// two letters. The path is taken as given and in full, so the current folder is covered for a relative one.</summary>
    public static void AddPath(string? path)
    {
        if (!on || string.IsNullOrWhiteSpace(path)) return;
        bool file = File.Exists(path);
        foreach (var form in new[] { path, Path.GetFullPath(path) })
        {
            var parts = form.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
            // The name of a file that was read is also printed without its folder, and so is a path that has only one part.
            for (int i = 0; i < parts.Length; i++)
                pathParts.Add((parts[i], parts.Length == 1 || i == parts.Length - 1 && file));
        }
        pathRules = null;
    }

    /// <summary>Hides a character name read from a save wherever it appears as a whole word with the same capitals
    /// (names of 3 or more characters). Shorter names are hidden only where the tool prints the name on purpose
    /// (<see cref="Name"/>) and in paths (<see cref="AddPath"/>), because replacing them everywhere would also hit
    /// ordinary words.</summary>
    public static void AddPlayer(string? name)
    {
        if (!on) return;
        added++;
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();
        // Case-sensitive: a character called "Solo" must not turn the command word "solo" into <player>.
        // The name's hex code is hidden only inside save file names (SaveNameHex), so a form ID that happens to spell
        // the same hex digits stays.
        if (name.Length >= 3) AddWord(name, Player, RegexOptions.None);
        else AddPathWord(name, Player, RegexOptions.None);
    }

    /// <summary>The name as the report prints it: <see cref="Player"/> when redacting.</summary>
    public static string Name(string name) => on ? Player : name;

    /// <summary>Applies every rule to <paramref name="text"/> (no change when redaction is off).</summary>
    public static string Apply(string text)
    {
        if (!on || string.IsNullOrEmpty(text)) return text;
        // The profile folder first, so it becomes %USERPROFILE% rather than C:\Users\<user>. Then the path parts: the word
        // rules would change a part that holds the name twice, and it would no longer match. Only a folder beside the profile
        // folder whose name starts with the same name (C:\Users\sam_Kestrel) comes before it, or the rest of that name would stay.
        var parts = pathRules ??= PathRules();
        foreach (var (pattern, with, first) in parts) if (first) text = pattern.Replace(text, with);
        foreach (var (pattern, with) in profile) text = pattern.Replace(text, with);
        foreach (var (pattern, with, first) in parts) if (!first) text = pattern.Replace(text, with);
        foreach (var (_, pattern, with) in rules) text = pattern.Replace(text, with);
        return SaveNameHex.Replace(text, "<name>");
    }

    /// <summary>Writes each string of the JSON report with redaction applied before it is escaped. In the finished JSON a code
    /// such as \n or \u00E9 looks like letters beside a name.</summary>
    public sealed class JsonStrings : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.GetString();
        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(Apply(value));
    }

    /// <summary>The finished JSON report with the &lt; and &gt; of the placeholders written as such, so they can be searched for.</summary>
    /// <remarks>Only after an even number of backslashes: after an odd one, \u003C is text that holds a backslash.</remarks>
    public static string JsonPlaceholders(string json) =>
        on ? Regex.Replace(json, @"(?<!\\)((?:\\\\)*)\\u003C(player|name|user|computer)\\u003E", "$1<$2>", RegexOptions.CultureInvariant) : json;

    static List<(Regex, string, bool)> PathRules()
    {
        const string NoWordBefore = @"(?<![\p{L}\p{N}_])", End = @"(?![\p{L}\p{N}_]|(?i:\.es[mpl]))";
        var built = new List<(Regex, string, bool)>();
        foreach (var (text, alone) in pathParts.OrderByDescending(p => p.Text.Length))
        {
            string hidden = HideInPart(text);
            if (hidden == text) continue;
            string beside = string.Join('|', profileNames.Where(n => text.Length > n.Name.Length && text.StartsWith(n.Name, StringComparison.OrdinalIgnoreCase)).Select(n => n.Parent));
            // As written, and as the JSON report writes it (where the placeholders keep their < and >, as everywhere).
            foreach (var (from, to) in new[] { (text, hidden), (Json(text), Json(hidden).Replace("\\u003C", "<").Replace("\\u003E", ">")) }.Distinct())
            {
                string part = Regex.Escape(from), with = to.Replace("$", "$$");   // a $ in a folder name is only a $
                if (beside != "") built.Add((new Regex($"(?<=(?i:{beside})){part}{End}", RegexOptions.CultureInvariant), with, true));
                // A folder's name, or a part too short to be told from other text, counts only next to a \ or /.
                built.Add((new Regex(alone && text.Length > 2 ? NoWordBefore + part + End
                    : $@"(?<=[\\/]){part}{End}|{NoWordBefore}{part}(?=[\\/])", RegexOptions.CultureInvariant), with, false));
            }
        }
        return built;
    }

    /// <summary>One folder or file name with every name in it hidden where no letter or digit touches it. In a save name
    /// as the game writes it, "_" separates the game's own letters and numbers, so there a character name of one or two
    /// letters must stand clear of underscores too. A drive letter (C:) stays.</summary>
    static string HideInPart(string part)
    {
        foreach (var (word, with, caseOption) in pathWords)
        {
            string joined = with == Player && word.Length < 3 && SaveName.IsMatch(part) ? "_" : "";
            part = Regex.Replace(part, $@"(?<![\p{{L}}\p{{N}}{joined}]){Regex.Escape(word)}(?![\p{{L}}\p{{N}}{joined}:])", with, caseOption | RegexOptions.CultureInvariant);
        }
        return part;
    }

    /// <summary>Runs <paramref name="read"/>. With --redact, what it writes to stderr by itself (BuildKit prints its folder
    /// warnings there) is held back and then written with redaction applied. For code that doesn't use Log or Apply.</summary>
    public static T Stderr<T>(Func<T> read)
    {
        if (!on) return read();
        var real = Console.Error;
        var held = new StringWriter();
        Console.SetError(held);
        try { return read(); }
        finally
        {
            Console.SetError(real);
            Output.BestEffort(() => real.Write(Apply(held.ToString())));
        }
    }

    /// <summary>A file name with redaction applied and the &lt;&gt; of the placeholders made safe for every file system.</summary>
    public static string FileName(string name)
    {
        if (!on) return name;
        var bad = Path.GetInvalidFileNameChars().Concat(['<', '>']).ToHashSet();
        return new string(Apply(HideInPart(name)).Select(c => bad.Contains(c) ? '_' : c).ToArray());
    }

    /// <summary>True when <see cref="FileName"/> hides a name in this file name, so another character's file can get the same
    /// one. The hex code in a save name the game wrote doesn't count: the player ID next to it stays.</summary>
    public static bool HidesNameIn(string name) => on && Apply(HideInPart(name)) != SaveNameHex.Replace(name, "<name>");

    /// <summary>Turns redaction off and forgets every rule (for the unit tests, which share this static state).</summary>
    internal static void Reset()
    {
        lock (rules) { profile.Clear(); profileNames.Clear(); rules.Clear(); pathParts.Clear(); pathWords.Clear(); pathRules = null; on = false; expected = 1; added = 0; }
    }

    static void AddWord(string? word, string with, RegexOptions caseOption = RegexOptions.IgnoreCase)
    {
        if (string.IsNullOrWhiteSpace(word) || word.Length < 2) return;
        AddPathWord(word, with, caseOption);
        // As written, and as the JSON report writes it (System.Text.Json escapes non-ASCII and characters such as ' as \uXXXX).
        foreach (var form in new[] { word, Json(word) }.Distinct())
            AddRule(word, new Regex(@"(?<![\p{L}\p{N}_])" + Regex.Escape(form) + @"(?![\p{L}\p{N}_])", caseOption | RegexOptions.CultureInvariant), with);
    }

    static void AddPathWord(string word, string with, RegexOptions caseOption)
    {
        pathWords.Insert(pathWords.Count(w => w.Word.Length >= word.Length), (word, with, caseOption));
        pathRules = null;
    }

    /// <summary>A string as the JSON report writes it, without the quotes (the serializer's default escaping).</summary>
    static string Json(string s) => JsonEncodedText.Encode(s).ToString();

    static void AddRule(string word, Regex pattern, string with)
    {
        lock (rules)
        {
            if (rules.Any(r => r.Pattern.ToString() == pattern.ToString())) return;
            rules.Insert(rules.Count(r => r.Word.Length >= word.Length), (word, pattern, with));
        }
    }
}
