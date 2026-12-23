# Changelog

## 0.8.5 (unreleased)

### Fixes

- The verdict said "Healthy" when a rule had left something out: a plugin that S3 said was `not checked`, a plugin the quest checks couldn't open because a master it needs isn't installed (only the log said so), or a quest record that couldn't be decoded. The verdict now says that not everything was checked and names the rule and the plugin, in `check` and in `solo`. 0.8.0, 0.8.1, 0.8.2, 0.8.3 and 0.8.4 have this bug.
- Rule S3 (forms that no longer exist) didn't check a plugin that is only in `Documents\My Games\Starfield\Data`, and the report said "Healthy". It now does. **S3 can now report a PROBLEM (exit code 2) on a save that an older version called healthy.** 0.8.0, 0.8.1, 0.8.2, 0.8.3 and 0.8.4 have this bug.
- With 51 or more plugins whose light master is in neither folder, S3 called the forms of the 51st and later plugins gone (PROBLEM, exit code 2), where it says `not checked` for the first 50. It now says `not checked` for all of them. 0.8.1, 0.8.2, 0.8.3 and 0.8.4 have this bug. 0.8.0 called all such forms gone.
- When `solo` couldn't read the zip, or couldn't write its temporary folder, the fix line was about the save. The error and the fix line now name the zip or the temporary folder. 0.8.0, 0.8.1, 0.8.2, 0.8.3 and 0.8.4 have this bug (tried on Linux).
- On Windows, a zip made to do harm could make `solo` write its two saves outside the temporary folder and leave them there, by putting a drive letter in a save's name (`D:x.sfs` went to the current folder of drive D). It couldn't replace a file. `solo` now refuses a zip with a colon in a save's name (exit code 3). A zip from sf-log-collector never has one. 0.7.4, 0.7.5, 0.8.0, 0.8.1, 0.8.2, 0.8.3 and 0.8.4 have this bug; older versions were not tried.

**Check these saves again:** any that an older version called healthy while you had plugins in `Documents\My Games\Starfield\Data` that aren't in the game's Data folder, or while its report or log had a `not checked` or `WARNING reading plugins` line, or its log a line that ends `could not be opened with Mutagen`. Only the log showed that last one, so without a log, check the save again if a mod may lack a master it needs. Check again, too, a save where S3 reported a PROBLEM and the report also had `WARNING reading plugins` lines.

### Changes

- New verdicts, such as `No problems were found, but not everything was checked. ...`. The exit codes are the same as in 0.8.4: a run that finds nothing still exits 0, also when it couldn't check everything.
- `check --json` has a new field, `notChecked`: what a rule had to leave out, each with `rule`, `what` and `why`, and an empty list when everything was checked. A script that treats exit code 0 as "all checked" should read it.
- The report has a `not checked by Q2 to Q4` line for plugins the quest checks couldn't open, and the line about quest records that can't be decoded has the same form. `solo` now shows the `not checked` lines.
- The log says when a master's kind (full, light or medium) was read from the Documents folder.

### Correction to older entries

The entries for 0.8.0, 0.8.1 and 0.8.4 below say that Steam keeps downloaded Creations in `Documents\My Games\Starfield\Data`. That was never shown to be true. The tool looks in both that folder and the game's Data folder, so it finds a Creation in whichever one holds it.

### Example

Made-up files: the plugin `MadeUpPatch.esm` and its light master `MadeUpCreation.esm` are only in the Documents Data folder, and the save uses two of the patch's forms, one of which the patch no longer has. `sf-save-health check s.sfs --data Data` with 0.8.4:

    S3. Forms not found in their plugin: 0 distinct (0 change records, 0 references)
    Healthy: no problems found.

With 0.8.5:

    S3. Forms not found in their plugin: 1 distinct (1 change records, 1 references)
      PROBLEM MadeUpPatch.esm: 1 forms no longer exist in the plugin
                01000900 MadeUpPatch.esm:900         change record #1, save form type 18  (+1 more uses)
    1 problem(s), 0 warning(s), 0 note(s).

The exit code is 0 with 0.8.4 and 2 with 0.8.5. In a second set of made-up files, the patch is in the Data folder and needs a master that is in neither folder. 0.8.4 ended "Healthy: no problems found." below its own `not checked` line. 0.8.5 ends:

    No problems were found, but not everything was checked. S3 couldn't fully check MadeUpPatch.esm. Q2 to Q4 couldn't fully check MadeUpPatch.esm.

Only the lines about S3 and the verdict are shown. The lines come from runs of the two builds on the same files, on Linux.

## 0.8.4 (2026-12-22)

### Fixes

- Rule S3 (forms that no longer exist) now checks a plugin whose light or medium master is only in `Documents\My Games\Starfield\Data`, where Steam keeps downloaded Creations. 0.8.3 said `not checked` for such a plugin, so it could call a save healthy that uses forms the plugin no longer has. **S3 can now report a PROBLEM (exit code 2) on a save that 0.8.3 called healthy: if its report had a `not checked` line, check that save again.** A `solo` report doesn't have that line: look for a `WARNING reading plugins` line that ends with `counted as a full plugin` (0.8.2 and 0.8.3; 0.8.1 has it only in the log). 0.8.1, 0.8.2 and 0.8.3 have this bug. 0.8.0 instead called all such forms gone, also the ones the plugin still has.
- When the Data folder's copy of a plugin couldn't be read and a good copy was in the Documents folder, S3 said the plugin's forms no longer exist (PROBLEM, exit code 2). It now says `not checked` with the reason (Known limits in the README has a rare case that is left). 0.8.0, 0.8.1, 0.8.2 and 0.8.3 have this bug.
- A save that your account may not read got a `fix:` line about another program using the file or a damaged save. The line now starts with the access rights. 0.8.0, 0.8.1, 0.8.2 and 0.8.3 have this bug.
- `check --json --redact` could print invalid JSON when a plugin list line held the text of a JSON code such as `\u003Cplayer>`. 0.8.3 has this bug; 0.8.2, 0.8.1 and 0.8.0 do not.

### Changes

- The save parser is now [sf-save-reader](https://github.com/taosecurity/sf-save-reader) 0.7.1 (0.8.3 used 0.4.0).
- The warning about a missing master, and the reason in a `not checked` line, now name the folder or folders that were searched, where they said "the Data folder".

### Correction to 0.8.3

Four of 0.8.3's lines below say "older versions were not tried": the profile folder's name, the two `check --json --redact` faults and the two-letter user name. They have been tried since, and 0.7.4, 0.7.5, 0.8.0 and 0.8.1 have those faults too. If you shared a `--redact` report (text or JSON) or log made with 0.7.4 or a later version before 0.8.3, look at it again: the profile folder's name and the two-letter user name could show in all three.

### Example

Made-up files: the plugin `MadeUpPatch.esm` is in the Data folder `A`, its light master `MadeUpCreation.esm` is only in the Documents Data folder, and the save uses two of the patch's forms, one of which the patch no longer has. `sf-save-health check gone.sfs --data A` with 0.8.3:

    S3. Forms not found in their plugin: 0 distinct (0 change records, 0 references)
        not checked: MadeUpPatch.esm, 2 form(s) not found (master MadeUpCreation.esm isn't in the Data folder)
    Healthy: no problems found.
    WARNING reading plugins: MadeUpPatch.esm: master MadeUpCreation.esm isn't in the Data folder; counted as a full plugin

With 0.8.4:

    S3. Forms not found in their plugin: 1 distinct (1 change records, 1 references)
      PROBLEM MadeUpPatch.esm: 1 forms no longer exist in the plugin
                01000900 MadeUpPatch.esm:900         change record #1, save form type 8  (+1 more uses)
    1 problem(s), 0 warning(s), 0 note(s).

Only the lines about S3 and the verdict are shown. The exit code is 0 with 0.8.3 and 2 with 0.8.4. The lines come from runs of the two builds on the same files.

## 0.8.3 (2026-12-22)

### Fixes

- With `--redact`, part of the character's name could stay readable when your Windows user name or your computer name is a separate word of that name (a character `sam Kestrel` for the user `sam` printed `<user> Kestrel`). The whole name is now hidden.
  - Joined with an underscore (`sam_Kestrel`, `Kestrel_sam`): a step back in 0.8.2, which has this bug. In a file or folder named just like the character, 0.8.1, 0.8.0, 0.7.5 and 0.7.4 hid the whole name.
  - Joined with a space or a hyphen: 0.8.2, 0.8.1, 0.8.0, 0.7.5 and 0.7.4 have this bug. Older versions were not tried.
  - With the computer name (tried with a space): 0.8.2, 0.8.1, 0.8.0, 0.7.5 and 0.7.4 have this bug.
  - If you shared a `--redact` report or log made with one of these versions, and your Windows user name or computer name is a word of your character's name, look at it again.
- With `--redact`, a folder whose name starts with your profile folder's name (`C:\Users\sam_Kestrel` for the profile `C:\Users\sam`) showed the character's name in it (`%USERPROFILE%_Kestrel`) in the reports and the log. In the paths of the run, the names in such a folder are now hidden, as in any other folder. The rest of the folder's name stays: `C:\Users\sam.old` shows as `C:\Users\<user>.old`, and `C:\Users\samantha` still shows as `%USERPROFILE%antha` (Known limits in the README). 0.8.2, 0.8.1, 0.8.0, 0.7.5 and 0.7.4 have this bug. If you shared a report or log that names such a folder, look at it again.
- With `--redact`, the name of your profile folder stayed readable in other paths of the run when it isn't your Windows user name (`D:\Backup\sam.CONTOSO` for the user `sam` showed `CONTOSO`). It is now hidden there. 0.8.2 has this bug; older versions were not tried.
- `check --json --redact` could show a name that the text report hides: one right after a character that JSON writes as a code, such as `+`, `&`, `'` or a line break (a plugin `Rick+Sam.esm` for the user `sam`). The JSON report now hides the same names as the text report. A character's name still stays in the lower-case plugin names of `Key` (Known limits in the README). 0.8.2 has this bug; older versions were not tried. If you shared a JSON report that lists such a plugin, look at it again.
- `check --json --redact` could change what it should keep. A part of a word was hidden when an accented or non-Latin letter came after it (a plugin `Café.esm` for a character called `Caf` showed `<player>é.esm`), and a character called like a field of the report, such as `Title`, changed that field's name. 0.8.2 has this bug; older versions were not tried.
- With `--redact`, a Windows user name or computer name of two letters stayed readable next to an underscore in a save name the game wrote (`Jo_Save3_143C1F9EM....sfs` for the user `jo`). It is now hidden there. 0.8.2 has this bug; older versions were not tried.
- With `--redact`, the log of `check --plugins` showed the character's name in lower case when the list turns on a plugin that holds the name and isn't installed (`M2 kestrel armor.esm`). The log now writes the plugin's name as the list does, so the name in it is hidden (`M2 <player> Armor.esm`). 0.8.2, 0.8.1, 0.8.0, 0.7.5 and 0.7.4 have this bug. If you shared a log of such a run, look at it again.
- `solo --redact` could replace one character's saved report with another's, because both got the same file name once the names were hidden. When a name was hidden in the file name and the file exists, the report is now saved as `-2`, `-3` and so on. A second run for the same character is numbered too. 0.8.2, 0.8.1, 0.8.0, 0.7.5 and 0.7.4 have this bug. If you kept `solo --redact` reports for more than one character in one folder, check that each file is the report you think it is.

### Example

Two made-up log-collector zips, `Kestrel.zip` and `Raven.zip`, hold the saves of the characters Kestrel and Raven. Both reports go to the same folder. With 0.8.2 (paths shortened):

    > sf-save-health solo Kestrel.zip --data Data --redact
    Report saved to ...\sf-save-health-reports\_player_.txt
    > sf-save-health solo Raven.zip --data Data --redact
    Report saved to ...\sf-save-health-reports\_player_.txt

Kestrel's report is gone. With 0.8.3:

    > sf-save-health solo Kestrel.zip --data Data --redact
    Report saved to ...\sf-save-health-reports\_player_.txt
    > sf-save-health solo Raven.zip --data Data --redact
    Report saved to ...\sf-save-health-reports\_player_-2.txt

Only the last line of each output is shown. All four runs end with exit code 0, and the lines come from runs of the two builds on the same files.

## 0.8.2 (2026-12-22)

### Fixes

- `--redact` now hides the character's name, the Windows user name and the computer name where they touch an underscore in a path, such as a folder named `Kestrel_saves`. 0.8.1 has this bug.
- `--redact` now hides a character name of one or two letters where it stands as its own word in a folder or file name. 0.8.1 has this bug.
- The text report no longer shows the plugin reader's warnings about string files that are missing or damaged; they only leave out display names, and they are in the log. 0.8.1 has this bug.
- `check --json` and `solo` now show the plugin reader's other warnings, such as a missing master, as the text report does. In the JSON they are the new field `pluginWarnings`. Verdicts and exit codes are unchanged. 0.8.1 has this bug.
- When a plugin folder, a plugin or the plugins file may not be read, the fix line now starts with the access rights instead of another program using it. 0.8.1 has this bug.
- A save with an older header version and save version 153 is no longer called one from a newer game. Its fix line now says to load it in the current game and save it again. 0.8.1 has this bug.

### Example

A made-up save, `Kestrel_old.sfs`, in a folder `Kestrel_saves`, whose character is named Kestrel. 0.8.1 printed the name in its first line:

    > sf-save-health check Kestrel_saves\Kestrel_old.sfs --data Data --redact
    sf-save-health 0.8.1: Kestrel_old.sfs
      <player>, level 3, Nowhere, playtime 0 days 1 hours 2 minutes, saved 2024-09-06 01:56 UTC

0.8.2 prints:

    sf-save-health 0.8.2: <player>_old.sfs
      <player>, level 3, Nowhere, playtime 0 days 1 hours 2 minutes, saved 2024-09-06 01:56 UTC

Both runs end with exit code 2, because the made-up save has a problem to report. Both outputs come from runs of the two builds on the same files.

## 0.8.1 (2026-12-22)

### What's new

- It now uses BuildKit 0.9.1 to read plugins.
- The usage text (`--help`) shows `--data <folder>|auto`, as the README does.

### Fixes

- A good plugin with a very large header list was wrongly called damaged: `check` and `solo` stopped with exit code 3 and told you to reinstall the mod. It is now read like any other.
- S3 no longer says that a good plugin's forms are gone when one of its masters is a light or medium plugin that is not in the `--data` folder, such as a Creation that Steam keeps in `Documents\My Games\Starfield\Data`. The text and JSON reports now say `not checked` for that plugin and name the master; `solo` says it only in the log.
- `--redact` now also hides names and paths in the warnings the plugin reader prints itself.
- `--redact` now also hides the character's name in the error and the log for a save it refuses because an older game version made it. The name stayed visible when it was part of the save's file name or folder.
- When `solo` can't list a plugin folder, the error names that folder instead of saying it couldn't read a save.
- The error for an unsupported save version now says which versions are supported as "header version 27, save version 153".
- PRIVACY.md now says that the quest checks also read the plugins in `Documents\My Games\Starfield\Data`. It said the tool only looks at which plugins are there. README.md and AGENTS.md no longer say that the tool checks against one Data folder. PRIVACY.md and AGENTS.md now name the temporary copies of string tables it can make on Linux. README.md and AGENTS.md now say that on Linux the `Documents` folder inside the Proton prefix is not searched, README.md, AGENTS.md and PRIVACY.md say when a character name in a file name or folder stays visible with `--redact`, README.md and AGENTS.md list the JSON field `documentsData`, and README.md has a correct example of a plugin name that `--redact` changes. The tool itself didn't change here.

### Example

A made-up save that lists one made-up plugin, `MadeUpCity.esm`, whose header holds a list of 80,000 bytes. 0.8.0 said:

    > sf-save-health check Save1_MadeUp.sfs --data Data
    error: couldn't read the plugin MadeUpCity.esm: Data\MadeUpCity.esm is damaged: its header can't be read (The output char buffer is too small to contain the decoded characters, encoding codepage '65001' and fallback 'System.Text.DecoderReplacementFallback'. (Parameter 'chars'))
      fix: MadeUpCity.esm may be cut short or damaged (an interrupted download or install); reinstall that mod, then run again

0.8.1 reads it and ends:

    Healthy: no problems found.
    Not checked yet: Papyrus script data (orphaned scripts, stuck stacks).

The exit code is 0, where 0.8.0 exited with 3. Both outputs come from runs of the two builds on the same files.

## 0.8.0 (2026-12-17)

### What's new

- The tool now runs on .NET 10 (the zip needs the .NET 10 runtime) and uses sf-save-reader 0.4.0 and BuildKit 0.8.0.
- Plugins are also looked for in `Documents\My Games\Starfield\Data`, where Steam keeps downloaded Creations, after the game's Data folder. Rules S1, M1, M2 and the quest rules (Q1 to Q5) and `solo`'s plugin lines count a plugin there as installed, and the quest rules read its quests. The JSON report has a new field, `documentsData`.

### Fixes

- A save that claims a size far larger than the file (a damaged save) is refused by `check` and `solo` with exit code 3 and a fix line, instead of trying to read it. Every save the parser refuses now gets the damaged-save fix line, not the "it may be in use" advice (a save from a newer game keeps the "game updated" line).
- A damaged plugin zip or a cut-short plugin now gets an error that names the file and says what to do.
- The release script refuses an unreleased CHANGELOG heading and checks every version line.

### Behavior change

- A plugin that exists only in `Documents\My Games\Starfield\Data` is now counted as installed, so a save that used to report it missing (S1) no longer does. Rule S3 and the form names it shows still read only `--data`, and a plugin in both folders is read from the Documents copy by the quest rules (see Known limits).

### Example

A 100-byte made-up file whose header claims 2 GB of save data:

    > sf-save-health check broken.sfs
    error: broken.sfs: the container claims 2,000,000,000 bytes of save data from a 100-byte file, more than 8 times its size, the most this reader accepts (real saves unpack to under 3.5 times)
      fix: this file is not a Starfield save, or a damaged one; try another save, or copy it again from the game's Saves folder

The run ends with exit code 3. The output was checked with the 0.8.0 build.

## 0.7.5 (2026-12-10)

### Fixes

- `solo` no longer lists unchanged quests as both `new` and `gone` when a plugin was added or removed in front of their plugin between the two saves. Quests are now matched by plugin name and the form's number inside that plugin, not by the save's form ID (which a save numbers by its own plugin list).
- `solo` no longer lists B1 (objects created during play) as a new note in every run once a save is past 60,000 created objects. B1 counts as new only when it first appears or rises from note to warning; other findings still count as new when their count grows.
- `solo` given a file that is not a zip now says so, naming the file and what to pass instead, instead of showing a raw "End of Central Directory" message.
- A save made by an older game version (before save version 153) now says to load it in the current game and save it again; a newer one still says the game has probably been updated.
- A bad `--limit`, or `--before` without `--after` (or the reverse), is refused before the log file is opened, so a refused command line writes no log.
- A `--plugins` file or a Data-folder plugin that can't be read (in use, no access) now names that file or folder with its own fix line, not "error reading" the save.

### Behavior change

- The `Key` of a Q2 or Q3 finding in the JSON report is now `<plugin>:<form number>` in lower case (for example `starfield.esm:3448`), not the save's form ID (`00003448`). The schema name stays `savehealth-report/1`.

### What's new

- The release zip is now built by the repository's own release job from the tagged commit, and holds `PRIVACY.md`. The README has a "Known limits" section.

### Example

A file that is not a zip, given to `solo` (here a text file renamed `notes.zip`):

    > sf-save-health solo notes.zip
    error: notes.zip is not a zip file
      fix: pass the zip that sf-log-collector made with its p option (StarfieldLogs-*.zip); if it is one, it may be damaged, so make it again. For two saves use --before <a.sfs> --after <b.sfs>

The run ends with exit code 3. The output was checked with the 0.7.5 build.

## 0.7.4 (2026-11-23)

### What's new

`--help`, `-h` and `help` now show the usage text and exit 0, wherever they are on the command line. A new `--version` prints the version and exits 0, so a setup check can ask for the version without reading the help screen. A real usage error still exits 3.

### Example

    > sf-save-health --version
    sf-save-health 0.7.4

The run ends with exit code 0. The output was checked on 2026-11-23 with the 0.7.4 build.

### Behavior change

- `--help`, `-h` and `help` anywhere on the line exit 0 (0.7.3 and older: 3). The usage text is still printed on stderr, and nothing else runs.
- `--version` anywhere on the line prints `sf-save-health 0.7.4` on stdout, exits 0 and runs nothing. If `--help` is there too, the usage text is shown.
- These still exit 3: an unknown command (`chek --help`, `chek --version`), a command with nothing after it (`check` alone), and every other usage error.
- The help and version words are case-sensitive, like the options: a lone `--VERSION` or `HELP` now says `unknown command --VERSION` (or `HELP`) before the usage text, and exits 3.
- If the version can't be written to the output (for example a full disk behind a redirect), `--version` prints an `error:` line and a `fix:` line and exits 3.

## 0.7.3 (2026-11-22)

### What's new

This release stops quietly ignoring extra words on the command line. A second save, or a path with a space that you forgot to quote, is now refused with a clear error. `-h` and `help` now show the usage text anywhere on the line, the same as `--help`.

### Example

    > sf-save-health check C:\My Saves\x.sfs
    error: "C:\My" and "Saves\x.sfs" look like one path with a space in it, split in two
      fix: a path with spaces needs quotes: sf-save-health check "C:\My Saves\x.sfs"

The run ends with exit code 3. The output was checked on 2026-11-22 with the 0.7.3 build.

### Behavior change

- A word that is not an option, not the value of an option and not the save (or the zip for `solo`) is a usage error (exit code 3). Before, it was silently ignored.
- `-h` or `help` anywhere on the line shows the usage text and runs nothing (exit code 3). Before, only `--help` did that, and `check x.sfs help` ran the check.
- A word right after an option that takes a value is that option's value, so `--reports help` names a folder called `help` and is not a help request.

### Fixes

- The error for an extra word names the word and the command, and suggests quoting a path with spaces. With `--redact` the words are redacted like other user text. A refused run writes no log.
- The README's sample outputs now show the 0.7.3 banner, and the release build refuses a README or AGENTS.md whose banner shows another version.
- The usage text now mentions `-h` and `help`.
- Two complete paths, such as two `.sfs` files or two zips, are no longer called one path split in two.
- A mistyped option with one dash, such as `-json`, is now reported as an option that needs two dashes (and names the close option), not as an extra word.
- A complete option value followed by a stray word, such as `--plugins C:\p\Plugins.txt oops`, is no longer called one path split in two.
- The README notes that a save or zip named `help` needs a path such as `.\help`, because the word `help` alone shows the usage.
- When the first word after the command starts with one dash and isn't a `.sfs` or `.zip` name, the error now says to write it as `.\-name` if it is a file.
- New tests cover each of these cases.

## 0.7.2 (2026-11-22)

### What's new

This release stops quietly ignoring mistakes on the command line. A mistyped option, an option of the other command or an option with its value missing is now refused with a clear error, instead of the run going on without it. `solo` also keeps its saved report when printing fails.

### Example

    > sf-save-health check "Save3_....sfs" --plugin Plugins.txt
    error: check doesn't know --plugin
      fix: use --plugins (sf-save-health --help lists them)

The run ends with exit code 3. The output was checked on 2026-11-22 with the 0.7.2 build.

### Behavior change

- A bare `--data` (at the end of the line, or followed by another option) no longer means the automatic search. It is now a usage error (exit code 3). Write `--data auto` instead.

### Fixes

- Every option that takes a value (`--data`, `--plugins`, `--limit`, `--lang`, `--log`, `--reports`, `--before`, `--after`), given without one, is a usage error (exit code 3) that names the option.
- An option the command doesn't know, such as `--plugin` or `--JSON`, is a usage error (exit code 3). Options stay case-sensitive. When the name is close to a real option, the fix line names it, and it says that options are case-sensitive only when the letter case is the difference.
- An option of the other command, such as `--json` with `solo` or `--reports` with `check`, is a usage error that says which command the option works with.
- A mistyped option of the other command, such as `--JSON` with `solo`, now asks whether you meant that option (`--json`) and says which command it works with.
- An unknown command given alone or with `--help`, such as `sf-save-health chek`, now says `unknown command chek` before the usage text. With `--redact` on the line, the profile folder and the user and computer names in a path given in its place are hidden there too. The character's name in such a path stays visible, because no save is read.
- An option before the save, such as `check --json Save3.sfs`, is a usage error that says to put the save first. Before, the option was read as the save's name.
- `solo` with both a zip and `--before`/`--after` is a usage error. Before, the zip was silently ignored.
- When `solo` can't print its short report (exit code 3), the error now says where the full report was saved, or that it couldn't be saved either.
- A slip in the program's own option table is now reported as an internal error, not as a damaged plugin.
- `--help` anywhere on the line shows the usage and runs nothing. Before, it was ignored when it wasn't first.
- `solo` saves its full report in `--reports` before it prints the short one, so a failed write to the output (exit code 3) no longer loses the saved copy.
- The fix line for a report that can't be written now also names room on the drive and access rights.
- `solo`'s cleanup of its temporary folder no longer stops on an access-denied error. It stays best-effort and writes a log line.
- A refused command line still writes no log file.
- The parser, the usage text and the tests now read one table of options, so a new option can't be left out of the checks.
- New tests cover each of these cases.

## 0.7.1 (2026-11-20)

### What's new

This release tightens the command line and the error messages. An option that takes a value, given twice, is now refused instead of quietly using the first value, and a few error paths now say what really went wrong.

### Example

    > sf-save-health check "Save3_....sfs" --limit 5 --limit 50
    error: --limit is given 2 times
      fix: give --limit only once

The run ends with exit code 3. The output was checked on 2026-11-20 with the 0.7.1 build.

### Fixes

- An option that takes a value (`--data`, `--plugins`, `--limit`, `--lang`, `--log`, `--reports`, `--before`, `--after`), given twice, is now a usage error (exit code 3) that names the option. Before, the first value was used and the second was silently ignored.
- A switch given twice (`--json --json`, `--redact --redact`, `--verbose --verbose`) means the same as once and runs as before.
- An unknown command is reported as an unknown command, even when the rest of the command line also has a repeated option. A refused run writes no log.
- If the report itself can't be written to the output (for example a full disk behind a redirect), the error now says so instead of saying the save couldn't be read.
- The usage text and error messages are written on a best-effort basis: if a write to the error stream fails, that line is skipped and the run still ends with exit code 3.
- A comment about the log's failure note now says which error codes come from the system on Linux and macOS.
- New tests cover `--limit`, repeated options and switches, an unknown command with a repeated option, a report that can't be written, a log that can't be flushed when it closes, and a failing error stream.

### Download

Download `sf-save-health-0.7.1.zip` and its `.sha256` file below, and follow the Install steps in the README.

## 0.7.0 (2026-11-20)

### What's new

This is the first public release of sf-save-health, a read-only checker for Starfield saves.

It compares a save with the mods you have installed now and reports what looks broken: plugins the save needs that are gone, data those mods left behind, forms a mod update removed, quests whose stages or objectives no longer exist, quests from removed mods that are still running, and save bloat. With `solo`, it compares a save from before a test with one from after it and reports only what changed.

### Example

A real save, checked with `--redact` after the player removed some mods (mod names changed, and lines marked `...` were left out):

    > sf-save-health check "Save3_....sfs" --redact
    sf-save-health 0.7.0: Save3_C875E8D7_<name>_000024_20261029193005_1_0_4.sfs
      <player>, level 1, Jemison - The Lodge, playtime 0 days 0 hours 24 minutes, saved 2026-10-29 19:30 UTC
      78 plugins in the save; checked against C:\Program Files (x86)\Steam\steamapps\common\Starfield\Data

    S1. Plugins in the save that are missing from the Data folder: 18 of 78 plugins in the save are missing from the Data folder (10 with data left behind)
      PROBLEM full plugin missing: NewModA.esm [New Mod A]
                2 change records, 3 references inside records
    ...
    B1. Objects created during play (bloat): 6,378 objects created during play (OK; normal 25,000-35,000, note from 60,000, warning from 150,000); save file 1.9 MB
    ...
    11 problem(s), 6 warning(s), 8 note(s).
    Not checked yet: Papyrus script data (orphaned scripts, stuck stacks).

### How it works

- It finds the game's Data folder by itself on Steam and Game Pass installs, and on Linux with Proton.
- `--plugins` also checks the save against a load order (the game's Plugins.txt or a Vortex export of it).
- `--redact` hides the character name, your user and computer names and the profile folder, so you can share a report.
- `--log <file>` and `--verbose` write a troubleshooting log.
- It never changes, moves or locks a save, and it never uploads anything.
- It reads saves with [sf-save-reader](https://github.com/taosecurity/sf-save-reader) 0.1.2 and plugins with [BuildKit](https://github.com/taosecurity/BuildKit) 0.4.1 and Mutagen 0.54.4.

### Download

Download `sf-save-health-0.7.0.zip`, unpack it into a folder of its own, and run `sf-save-health check "<your save>.sfs"`. It needs the .NET 9 runtime. Check the download with `sf-save-health-0.7.0.zip.sha256`. The README has the details, and AGENTS.md has step-by-step instructions for AI assistants.

## Earlier versions

Versions before 0.7.0 were private test builds and were not released.
