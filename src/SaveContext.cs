using SfsReader;

namespace SaveHealth;

/// <summary>One save, parsed, with the game's Data folder to check it against.</summary>
public sealed class SaveContext
{
    /// <summary>Header versions the parser has been verified on (game 1.16.244 writes header version 27, save
    /// version 153, in every sample so far). Others are refused.</summary>
    public static readonly (uint Header, byte Save)[] SupportedVersions = [(27, 153)];

    /// <summary>The supported versions as the version error names them.</summary>
    internal static string Supported => string.Join(", or ", SupportedVersions.Select(v => $"header version {v.Header}, save version {v.Save}"));

    public required string Path { get; init; }
    public required SfsContainer Container { get; init; }
    public required SaveGame Save { get; init; }
    public required SaveBody Body { get; init; }
    public required GameData Game { get; init; }
    /// <summary>The second plugin folder, <c>Documents\My Games\Starfield\Data</c>, where Steam installs Creations
    /// bought in the game; null when it doesn't exist (or is the --data folder itself). The game loads plugins from
    /// both, so S1, M1, M2, Q1 and solo's plugin lines count a plugin in either as installed.</summary>
    public GameData? Documents { get; init; }

    /// <summary>Whether the game's Data folder or the Documents Data folder holds this plugin.</summary>
    public bool HasPlugin(string plugin) => Source(plugin) is not null;

    /// <summary>The reader of the folder that S3 reads this plugin from: the game's Data folder when it holds the plugin,
    /// else the Documents Data folder; null when neither does.</summary>
    public GameData? Source(string plugin) => Game.HasPlugin(plugin) ? Game : Documents?.HasPlugin(plugin) == true ? Documents : null;

    /// <summary>The folder or folders the report says it checked against.</summary>
    public string CheckedAgainst => Documents is null ? Game.DataDir : $"{Game.DataDir} and {Documents.DataDir}";

    /// <summary><c>Documents\My Games\Starfield\Data</c> of this Windows user (found as sf-mod-check finds it); null when
    /// the system has no Documents folder.</summary>
    internal static string? MyGamesData() =>
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } docs ? System.IO.Path.Combine(docs, "My Games", "Starfield", "Data") : null;

    /// <summary>The Documents Data folder to search after <paramref name="dataDir"/>, or null: none given and none on
    /// this PC, a folder that doesn't exist, or the same folder as --data.</summary>
    internal static GameData? DocumentsData(string dataDir, string? documentsData, string language)
    {
        documentsData ??= MyGamesData();
        if (string.IsNullOrWhiteSpace(documentsData) || !Directory.Exists(documentsData)) return null;
        string full = System.IO.Path.GetFullPath(documentsData).TrimEnd('\\', '/');
        if (string.Equals(full, System.IO.Path.GetFullPath(dataDir).TrimEnd('\\', '/'),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return null;
        Redact.AddPath(full);
        Log.Write($"plugins are also looked for in {full} (after {dataDir})");
        return new GameData(full, language, dataDir);
    }

    /// <summary>The fix line for a version Save Health doesn't support: older than the oldest supported one (by save
    /// version, then by header version) means the save needs loading and saving again in the current game; anything
    /// else, the game has moved on.</summary>
    internal static string VersionFix(uint headerVersion, byte saveVersion) =>
        (saveVersion, headerVersion).CompareTo(SupportedVersions.Min(v => (v.Save, v.Header))) < 0
            ? "this save was made by an older game version: load it in the current game and save it again, then check the new save"
            : "the game has probably been updated; this save can't be checked until Save Health supports the new version";

    /// <param name="documentsData">the Documents Data folder (tests; null: this user's real one)</param>
    public static SaveContext Open(string path, string dataDir, string language, string? documentsData = null)
    {
        // Not always on the command line: solo's saves come out of the zip, and the Data folder may have been searched for.
        Redact.AddPath(path);
        Redact.AddPath(dataDir);
        if (!File.Exists(path)) throw new UserError($"no save file {path}", "check the path; saves end in .sfs");
        if (!Directory.Exists(dataDir)) throw new UserError($"no Data folder {dataDir}", "pass --data <your Starfield\\Data folder>");
        Log.Write($"reading {path} ({new FileInfo(path).Length:N0} bytes)");
        var (c, g) = Damaged(path, () => SaveFile.Open(path));
        // Before the version check, so --redact also hides the name in that error and in the log.
        Redact.AddPlayer(g.PlayerName);
        if (!SupportedVersions.Contains((g.EngineVersion, g.SaveVersion)))
            throw new UserError($"{System.IO.Path.GetFileName(path)} has header version {g.EngineVersion}, save version {g.SaveVersion} " +
                                $"(game {g.CurrentGameVersion}); Save Health supports {Supported}",
                VersionFix(g.EngineVersion, g.SaveVersion));
        var body = Damaged(path, () => SaveBody.Parse(c.Inner, g));
        foreach (var w in g.Warnings.Concat(body.Warnings)) Log.Write($"parser warning: {w}");
        Log.Write($"parsed: save {g.SaveNumber}, {Redact.Name(g.PlayerName)} level {g.PlayerLevel}, {g.Plugins.Count} plugins, {body.Records.Count} change records");
        var docs = DocumentsData(dataDir, documentsData, language);
        // Each reader gets the other folder as its second one, which only tells it what kind (full, light or medium) a
        // master is that its own folder doesn't have.
        var game = new GameData(dataDir, language, docs?.DataDir) { Log = MasterFromDocuments };
        return new SaveContext { Path = path, Container = c, Save = g, Body = body, Game = game, Documents = docs };
    }

    /// <summary>Puts into the log the parser's line on a master whose kind came from the Documents folder, and no other
    /// line of the parser. For the Data folder's reader only: the Documents reader's "second folder" is Data.</summary>
    static void MasterFromDocuments(string line)
    {
        if (line.Contains(" is only in the second folder: "))
            Log.Write($"plugin data: {line.Replace("the second folder", "the Documents folder")}");
    }

    /// <summary>Runs a parser read of the save. Bytes the parser refuses (a header that claims far more data than the
    /// file holds, a cut-off chunk, a body that doesn't add up) mean the file is not a save or a damaged one, so the
    /// error names the file and says that, instead of the "in use" advice meant for a file that can't be opened.</summary>
    static T Damaged<T>(string path, Func<T> read)
    {
        try { return read(); }
        catch (InvalidDataException e)
        {
            throw new UserError($"{System.IO.Path.GetFileName(path)}: {e.Message}", DamagedFix(e.Message));
        }
    }

    /// <summary>The fix line for a save the parser refused: a save from a newer game keeps the "game updated" wording
    /// (the save is fine); anything else is not a save or a damaged one.</summary>
    internal static string DamagedFix(string parserMessage) =>
        parserMessage.Contains("is newer than this reader")
            ? VersionFix(uint.MaxValue, byte.MaxValue)
            : "this file is not a Starfield save, or a damaged one; try another save, or copy it again from the game's Saves folder";
}

/// <summary>An error the user can fix: says what went wrong and what to do, without a stack trace.</summary>
public sealed class UserError(string message, string fix) : Exception(message)
{
    public string Fix { get; } = fix;
}

/// <summary>The error for a file or folder that couldn't be read: it names it and says what to do, the likely cause
/// (no access, or in use) first.</summary>
public static class IoErrors
{
    public static UserError Unreadable(string what, string path, Exception e) =>
        new($"couldn't read {what} {path}: {e.Message}",
            e is UnauthorizedAccessException
                ? $"check that you may read {what} (its access rights); if you may, close any program that uses it (the game, Vortex, an editor) and try again"
                : $"if {what} is in use by another program (the game, Vortex, an editor), close it and try again; check that you may read it");
}

/// <summary>A programming slip: the code asked about an option that CommandLine.Options lacks (or read a switch as
/// an option with a value). Reported as an internal error, never as a problem with the save or a plugin.</summary>
public sealed class OptionTableError(string message) : InvalidOperationException(message);
