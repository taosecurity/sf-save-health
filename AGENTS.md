# AGENTS.md: sf-save-health

Instructions for AI assistants (and people) using sf-save-health. Every command below was run once before release.

## 1. What it is for

sf-save-health checks a Starfield `.sfs` save against the plugins (mods) installed in the game's Data folder, read-only, and reports what looks broken: plugins the save was made with that are missing (and whether they left data behind), forms that no longer exist in their plugin, quests whose done stages or objectives the installed plugins no longer define, running quests from removed mods, save bloat, and (with a load order file) plugins the load order doesn't turn on. `solo` compares a save from before a test with one from after it and reports only what is new.

Use it when a player asks whether a save is safe after changing mods, what a removed mod left behind, why a quest is stuck after a mod update, whether a save is bloated, or what one mod changed in a save.

Don't use it to edit, clean or repair a save: it never writes to a save.

## 2. Prerequisites

1. Windows 10 or 11 for the release zip. Linux works when built from source; there the automatic Data search checks only `~/.steam/steam`, so pass `--data`.
2. To run the release zip: the .NET 10 runtime. To build from source: the .NET 10 SDK (tested with 10.0.405, building for net10.0) and Git. Check with `dotnet --version`.
3. An installed copy of Starfield (Steam or Game Pass), or its Data folder.
4. A save written by Starfield 1.16.244 (header version 27, save version 153). Game Pass saves must be exported to `.sfs` first (README, "Where saves and plugins are").

## 3. Install

From the release: download `sf-save-health-<version>.zip` from https://github.com/taosecurity/sf-save-health/releases and unpack it into an empty folder. The program is `sf-save-health.exe` in the `sf-save-health-<version>` folder inside it.

From source:

```
git clone --recursive https://github.com/taosecurity/sf-save-health
cd sf-save-health
dotnet publish src/SaveHealth.csproj -c Release -o publish
```

The program is `publish\sf-save-health.exe` (Windows) or `dotnet publish/sf-save-health.dll` (Linux). The build also makes `bin` and `obj` folders in the clone, and `-o publish` overwrites the `publish` folder; git ignores all three. If the clone was made without `--recursive`, run `git submodule update --init` first.

How to start it. The commands below call it `sf-save-health`; replace that with the program's path:

- Command Prompt (cmd): `"C:\path\to\publish\sf-save-health.exe" --help`
- PowerShell: `& "C:\path\to\publish\sf-save-health.exe" --help` (from the clone folder, `.\publish\sf-save-health.exe --help` also works)
- Linux: `dotnet /path/to/publish/sf-save-health.dll --help`

To type plain `sf-save-health` instead, add the folder to PATH for the current window: `set PATH=%PATH%;C:\path\to\publish` (cmd) or `$env:PATH += ";C:\path\to\publish"` (PowerShell).

## 4. Prove the install works

```
sf-save-health --help
```

Expected: the usage text on stderr, starting `usage: sf-save-health check <save.sfs>`, and exit code 0 (since 0.7.4; 0.7.3 and older exit 3 here). To read only the version, run `sf-save-health --version`: it prints `sf-save-health 0.8.5` on stdout and exits 0. The version is also in the first line of every report, for example `sf-save-health 0.8.5: Save3_....sfs`.

To run the unit tests from a source clone (made-up files only, no game or saves needed): `dotnet test tests/SfSaveHealth.Tests -c Release` (expect all tests passed).

## 5. Common tasks

Steam saves are in `%USERPROFILE%\Documents\My Games\Starfield\Saves`. Quote every path. The Data folder is found automatically on Steam and Game Pass; add `--data "<Starfield\Data>"` when it isn't.

The paths below use Command Prompt (cmd) syntax. In PowerShell, write `%USERPROFILE%` as `$env:USERPROFILE` and `%LOCALAPPDATA%` as `$env:LOCALAPPDATA`, inside double quotes, for example `"$env:LOCALAPPDATA\Starfield\Plugins.txt"`.

What to expect: each command exits 0, 1 or 2 when the check ran (section 7). Exit 2 is normal for a save made with mods that are no longer installed; it means the report found problems, not that the tool failed. Only exit 3 means the check didn't run.

1. Check one save against the installed mods:
   `sf-save-health check "<save.sfs>"`
2. Also check it against the load order the game will use:
   `sf-save-health check "<save.sfs>" --plugins "%LOCALAPPDATA%\Starfield\Plugins.txt"`
   This adds rules M1 and M2 to the report, so it usually lists more problems and notes than task 1 for the same save.
3. The same report as JSON:
   `sf-save-health check "<save.sfs>" --json`
4. More examples per finding (default 10):
   `sf-save-health check "<save.sfs>" --limit 50`
   `--limit` takes a whole number from 0 up to 2147483647. Rules Q2 and Q3 list one finding per quest, up to 10 times the limit; the rest become one `... N more quest(s)` finding, so the exit code still counts them.
5. What changed between a save made before a test and one made after it:
   `sf-save-health solo --before "<a.sfs>" --after "<b.sfs>"`
6. The same from an sf-log-collector zip that holds `saves\before-*` and `saves\after-*`:
   `sf-save-health solo "<StarfieldLogs-*.zip>"`
7. Output to share (hides the character's, user's and computer's name and the profile folder):
   add `--redact` to any command, then read the output before it is shared: a name can stay visible (section 9, limit 5).
8. A log for troubleshooting:
   add `--verbose` (log to stderr) or `--log "<file.log>"` to any command.

## 6. Inputs and outputs

- Input: one `.sfs` file for `check`; two `.sfs` files (`--before`, `--after`) or one sf-log-collector zip for `solo`.
- `--data <folder>|auto`: the game's Data folder. With no `--data`, or with `--data auto`: the `STARFIELD_DATA` environment variable, then every Steam library, then `<drive>:\XboxGames\Starfield\Content\Data`. The first folder that holds `Starfield.esm` is used.
- `--plugins <file>` (check only): the game's `%LOCALAPPDATA%\Starfield\Plugins.txt` or a Vortex export of it. A modlist JSON is refused.
- Output: the text report on stdout; with `--json`, one JSON object (`schema` `savehealth-report/1`, `version`, `save`, `data`, `documentsData`, `verdict`, `exitCode`, `rules`, `pluginWarnings`, `notChecked`). `notChecked` lists what a rule had to leave out, each with `rule`, `what` and `why` (an empty list when everything was checked). `pluginWarnings` lists what the plugin reader warned about, such as a missing master (empty when there is nothing). The text report and `solo` end with the same warnings as `WARNING reading plugins:` lines. Errors and `--verbose` lines go to stderr.
- Files written: `--log <file>` (appended to), and `solo`'s full report, `<name>.txt` in `--reports <folder>` (default `sf-save-health-reports` in the current folder; the folder, given or default, is created if needed). A file of that name is replaced, except with `--redact` when a name was hidden in the file name: then the report is saved as `<name>-2.txt`, `-3` and so on. `solo` with a zip unpacks the two saves to a temporary folder and deletes it afterwards. On Linux, a plugin's string tables may be copied to a temporary folder (`buildkit-strings-...`), deleted when the quest checks end. Nothing else.

## 7. Exit codes

| Code | Meaning |
|---|---|
| 0 | No findings. The verdict says `Healthy` when everything was checked. When a rule had to leave something out it says that not everything was checked, and the exit code is still 0, so read the verdict or `notChecked`, not the code alone. Also `--help`, `-h` or `help` anywhere on the line (the usage text; runs nothing) and `--version` anywhere on the line (prints the version; runs nothing). A word right after an option that takes a value is that value, so `--reports help` is no help request. |
| 1 | Only warnings or notes. |
| 2 | At least one problem. |
| 3 | Couldn't check: usage error (an extra word that is not an option, an option's value or the save or zip, such as a second save or a path with a space that isn't in quotes (write `check "C:\My Saves\x.sfs"`); an unknown command, such as `chek` alone or with `--help` or `--version`, which prints `unknown command chek` and the usage (a lone `--VERSION` or `HELP` counts as one too: the help and version words are case-sensitive); a command with nothing after it (`check` alone), or `sf-save-health` with no words at all, which prints the usage; an option the command doesn't know, such as `--plugin` or `--JSON` (options are case-sensitive; the `fix:` line names a close option when there is one); an option of the other command, such as `--json` with `solo` or `--reports` with `check`, mistyped or not; an option before the save or zip, such as `check --json Save3.sfs` (the save comes right after the command); `solo` with both a zip and `--before`/`--after`; an option that takes a value given without one, such as `--data` at the end of the line or before another option (a bare `--data` no longer means auto: write `--data auto`); an option that takes a value (`--data`, `--plugins`, `--limit`, `--lang`, `--log`, and solo's `--reports`, `--before`, `--after`; the rule covers all eight for every command) given more than once, or a `--limit` that isn't a number from 0 up or is larger than 2147483647), a missing or unreadable file, a file that isn't a save, an unsupported save version, a `--log` file that can't be opened, a report or version that couldn't be written to the output (for example a full disk behind a redirect), a plugin that can't be read, a `solo` zip or temporary folder that can't be used (the `error:` line names it), or no Data folder found. The `error:` line names the file and the `fix:` line says what to do. A switch (`--json`, `--redact`, `--verbose`) given twice is accepted. |

If `solo` can't save its full report into `--reports`, it prints an `error:` line on stderr but still exits 0, 1 or 2, because the check ran and the report was printed on stdout. `solo` saves that full report before it prints, so if the stdout write fails (exit 3), the saved copy in `--reports` is kept. A refused command line (any usage error) writes no log file.

## 8. Log

No log file unless asked for. If the `--log` file can't be written during a run (a full disk, a removed drive), logging stops with one `note:` line on stderr, and the result and exit code are unchanged. `--verbose` writes timestamped lines to stderr; `--log <file>` appends the same lines to that file, starting with the version and the command line. The log holds the save's size and header, the Data folder used, each rule's counts and decisions (each missing plugin, each quest rule's totals) and parser warnings. Warnings about missing or damaged string files (they only leave out display names) are only here, as `plugin data:` lines. So is a line that says a master's kind was read from the Documents folder (`plugin data: <plugin>: master <name> is only in the Documents folder: light plugin`). With `--redact` the log is redacted too. Without it, the log holds the full command line and save paths, which can include the user's profile folder and a character name in a folder name; add `--redact` to any run whose log or report will be shared.

## 9. Limits

1. It never changes, moves or locks a save, never uploads anything and doesn't use the network.
2. Only saves written by Starfield 1.16.244 (header version 27, save version 153) are checked; others exit 3. Loading an old save in the current game and saving again makes a supported save. A save from an older game version gets that advice in the error's `fix:` line; a newer one is told the game has probably been updated.
3. It checks against the `--data` folder and, when that folder exists, the user's own `Documents\My Games\Starfield\Data`. The game loads plugins from both, so a Creation is found in whichever of the two holds it. A plugin in either one counts as installed, also when `--data` names a test folder, and there is no option to turn the second folder off. On Linux that is the Linux user's own `Documents` folder, not the one inside the Proton prefix, so plugins that are only in the prefix are reported as missing. Rule S3 checks a plugin's forms in the `--data` copy, or in the Documents copy when only that folder has the plugin. It says `not checked` for a plugin whose forms it can't find when one of that plugin's masters is in neither folder and is a light or medium plugin, or one the save doesn't list, and for a plugin whose `--data` copy can't be read when a good copy is in the Documents folder. The verdict then says that not everything was checked, and JSON lists it in `notChecked`: report it. When the only copy of a plugin can't be read, or the `--data` copy can't and there is no good copy in Documents, the run stops with exit code 3 and names the plugin; in both cases, if one of the plugin's masters is missing from both folders too, the run goes on and the report says `not checked`. S3 doesn't notice a `--data` copy that was cut off exactly between two records or inside the 24 bytes that start a record, and still calls the forms after the cut gone. S3 can also be wrong about a plugin whose master changed between full and light (or medium) without the plugin being rebuilt: update or reinstall that plugin, then check again. Under Mod Organizer 2, run it from MO2 as an MO2 executable, or the mods' plugins are not seen and every mod looks missing.
4. Papyrus script data (orphaned scripts, stuck stacks) is not checked yet. Rules Q4, Q5 and B1 are heuristics and can raise false alarms; say so when you report them.
5. `--redact` hides the character's, user's and computer's names and the profile folder, not plugin names, form IDs, quest names or locations. Only the whole character name is hidden: one word of a longer name stays readable (`Mara` of `Mara Kestrel`, in a file `Mara.sfs`). The name's hex code stays in a save file name written in lower case or cut right after the code. An accented name stays in a folder or file name that stores the accent as a separate character. A character name also stays visible when the save wasn't read (damaged, from a newer game version, or not reached because the run stopped first: a usage error, a missing file or folder, the same save twice or an exit save for `solo`, or an earlier save that `solo` couldn't read) or when it is written with other capitals (the JSON report's `Key` writes plugin names in lower case, so the name in a plugin name stays there). A character, user or computer name stays where it touches a letter or a digit and, outside the paths of the run (the command line, the saves read, the Data folders used), where an underscore touches it. The rest of a folder name that starts with the profile folder's name and goes on with a letter or a digit stays (`C:\Users\samantha` shows as `%USERPROFILE%antha` for the profile `C:\Users\sam`). The start of a name stays in a path given in Windows' short form (`C:\Users\SAMKES~1`, which `%TEMP%` can hold): give the long path. A character name of one or two letters is hidden outside those paths only where the tool prints it as the name; in a path it also stays next to an underscore in a save name the game wrote, and in a relative path that is only that name unless a `\` or `/` follows it. A user or computer name of one letter isn't hidden (the profile folder still is). The profile folder's name, when it isn't the user name (`sam.CONTOSO` for `sam`), is hidden in the paths of the run; outside them only the user name in it is. In the log's `--data auto` lines, a folder that wasn't used keeps a name next to an underscore, a name of one or two letters and the rest of a folder name that starts with the profile folder's name.
6. Don't tell a player a save is "safe" from exit code 0 alone: report what was checked and what wasn't (the verdict, the `not checked` lines or JSON's `notChecked`, and the last lines of the report).
7. Known small limits are listed in the README under "Known limits" (for example `--log` naming an input file, and `--redact` also hiding a plugin name that holds the user name). Mention them only if a user runs into one.
