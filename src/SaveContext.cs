using SfsReader;

namespace SaveHealth;

/// <summary>One save, parsed, with the game's Data folder to check it against.</summary>
public sealed class SaveContext
{
    /// <summary>Header versions the parser has been verified on (game 1.16.244 writes header version 27, save
    /// version 153, in every sample so far). Others are refused.</summary>
    public static readonly (uint Header, byte Save)[] SupportedVersions = [(27, 153)];

    public required string Path { get; init; }
    public required SfsContainer Container { get; init; }
    public required SaveGame Save { get; init; }
    public required SaveBody Body { get; init; }
    public required GameData Game { get; init; }

    /// <summary>The fix line for a save version Save Health doesn't support: older than the oldest supported one means
    /// the save needs loading and saving again in the current game; anything else, the game has moved on.</summary>
    internal static string VersionFix(byte saveVersion) =>
        saveVersion < SupportedVersions.Min(v => v.Save)
            ? "this save was made by an older game version: load it in the current game and save it again, then check the new save"
            : "the game has probably been updated; this save can't be checked until Save Health supports the new version";

    public static SaveContext Open(string path, string dataDir, string language)
    {
        if (!File.Exists(path)) throw new UserError($"no save file {path}", "check the path; saves end in .sfs");
        if (!Directory.Exists(dataDir)) throw new UserError($"no Data folder {dataDir}", "pass --data <your Starfield\\Data folder>");
        Log.Write($"reading {path} ({new FileInfo(path).Length:N0} bytes)");
        var (c, g) = Damaged(path, () => SaveFile.Open(path));
        if (!SupportedVersions.Contains((g.EngineVersion, g.SaveVersion)))
            throw new UserError($"{System.IO.Path.GetFileName(path)} has header version {g.EngineVersion}, save version {g.SaveVersion} " +
                                $"(game {g.CurrentGameVersion}); Save Health supports {string.Join(", ", SupportedVersions.Select(v => $"{v.Header}/{v.Save}"))}",
                VersionFix(g.SaveVersion));
        Redact.AddPlayer(g.PlayerName);
        var body = Damaged(path, () => SaveBody.Parse(c.Inner, g));
        foreach (var w in g.Warnings.Concat(body.Warnings)) Log.Write($"parser warning: {w}");
        Log.Write($"parsed: save {g.SaveNumber}, {Redact.Name(g.PlayerName)} level {g.PlayerLevel}, {g.Plugins.Count} plugins, {body.Records.Count} change records");
        return new SaveContext { Path = path, Container = c, Save = g, Body = body, Game = new GameData(dataDir, language) };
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
            ? VersionFix(byte.MaxValue)
            : "this file is not a Starfield save, or a damaged one; try another save, or copy it again from the game's Saves folder";
}

/// <summary>An error the user can fix: says what went wrong and what to do, without a stack trace.</summary>
public sealed class UserError(string message, string fix) : Exception(message)
{
    public string Fix { get; } = fix;
}

/// <summary>The error for a file that couldn't be read (in use, no access): it names that file and says what to do.</summary>
public static class IoErrors
{
    public static UserError Unreadable(string what, string path, Exception e) =>
        new($"couldn't read {what} {path}: {e.Message}",
            $"if {what} is in use by another program (the game, Vortex, an editor), close it and try again; check that you may read it");
}

/// <summary>A programming slip: the code asked about an option that CommandLine.Options lacks (or read a switch as
/// an option with a value). Reported as an internal error, never as a problem with the save or a plugin.</summary>
public sealed class OptionTableError(string message) : InvalidOperationException(message);
