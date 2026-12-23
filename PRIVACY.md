# Privacy

sf-save-health runs on your own computer. It collects no data and sends nothing anywhere.

## What it does not do

- It makes no network connections.
- It has no telemetry, analytics, crash reporting or update checks.
- It never changes a save, a plugin or any game file. It doesn't repair saves.
- It starts no other program.

## What it reads

- the save you name (`.sfs`), which it opens for reading only;
- the game's Data folder (`--data`, or the automatic search): the plugins, and the string tables and archives that hold
  the quests' names. The automatic search looks at the `STARFIELD_DATA` environment variable, Steam's
  `libraryfolders.vdf` and the Game Pass folders, only to find a folder that holds `Starfield.esm`;
- the second plugin folder, `Documents\My Games\Starfield\Data` of your Windows user, when it exists: which plugins are
  installed there, the plugins themselves for the quest checks and, for rule S3, the plugins that only this folder has
  and the header of a master that the Data folder doesn't have. For names, it also reads the string tables and archives
  of those plugins there;
- with `--plugins`, the load order file you give (the game's own `%LOCALAPPDATA%\Starfield\Plugins.txt` or a Vortex
  export of it);
- for `solo`, the saves you give with `--before` and `--after`, or the saves inside the sf-log-collector zip you give.

## What it writes

It prints its report to the console. `check --json` prints the report as JSON on the console. Nothing else is written
unless you ask, apart from the temporary copies on Linux in the last point:

- `solo` saves its full report as a text file in the folder you give with `--reports`, or in `sf-save-health-reports`
  in the current folder.
- `--log <file>` adds a troubleshooting log to the file you name. There is no log file unless you ask for one.
  `--verbose` prints the same lines on the console instead.
- `solo` with a zip unpacks the two saves into a temporary folder (`%TEMP%\sf-save-health-solo-...`) and removes it
  when it ends. A file that another program holds open can stay behind; the log says so.
- On Linux only: when a plugin's file name or its `Strings` folder is spelled with other upper and lower case letters
  than expected, that plugin's loose string tables are copied into a temporary folder (`buildkit-strings-...`), which
  is removed when the quest checks end. If the tool is stopped before that, the folder stays behind.

The report, the JSON and the log name the save file, the character's name, the plugins in your load order, your
quests and the folders it used. They can also include your Windows user name and your computer name. Without
`--redact`, read them before you share them.

## `--redact`

`--redact` hides the character's name (in the text and as the hex code in a save's file name), your profile folder,
your Windows user name and your computer name in everything the tool writes: the reports, the JSON, the saved `solo`
report, the errors and the log. Plugin names, form IDs, quest names and locations stay, because they are what a report
is for.

The character's name is read from the save and hidden as a whole word with the same capitals. Your profile folder, user
name and computer name are hidden in any capitals. The longest name is hidden first, so a character's name that holds
your user name is hidden as a whole. In the paths of a run (what you give on the command line, the saves read and the
Data folders used), these names are also hidden where an underscore touches them (`Kestrel_saves`), so is a character
name of one or two letters, and so are the names in a folder whose name starts with your profile folder's name.

These are the known cases where a name stays visible. Read the output before you share it.

- Only the whole character name is hidden. One word of a longer name stays readable: for `Mara Kestrel`, a folder
  `Kestrel saves` or a file `Mara.sfs` shows the word.
- The hex code of the name in a save file name that was changed: written in lower case, or cut right after the code
  (`Save3_143C1F9EM4B65737472656C.sfs`).
- An accented name in a folder or file name that stores the accent as a separate character (some zips made on a Mac do).
  It looks the same and stays readable.
- The character's name, when the save wasn't read (damaged, made by a newer game version, or not reached because the run
  stopped first: a mistyped option or path, a missing file or folder, the same save twice or an exit save for `solo`, or
  an earlier save that `solo` couldn't read), or when it is written with other capitals. The JSON report's `Key` writes
  plugin names in lower case, so the name in a plugin name stays there.
- A character, user or computer name that touches a letter or a digit.
- The rest of a folder name that starts with your profile folder's name and goes on with a letter or a digit
  (`C:\Users\samantha` shows as `%USERPROFILE%antha` for the profile `C:\Users\sam`).
- The start of a name in a path you give in Windows' short form, where a long name is cut (`C:\Users\SAMKES~1`).
  `%TEMP%` can hold such a path. Give the long path instead.
- Outside the paths of the run, a name that an underscore touches.
- A character name of one or two letters: outside the paths of the run it is hidden only where the tool prints it as the
  name. In a path, it also stays next to an underscore in a save name the game wrote, and in a relative path that is only
  that name unless a `\` or `/` follows it.
- A Windows user name or computer name of one letter. Your profile folder is still hidden.
- The name of your profile folder, when it isn't your Windows user name (`sam.CONTOSO` for the user `sam`), outside the
  paths of the run. Only the user name in it is hidden there. The profile folder itself is still hidden everywhere.
- The log's `--data auto` lines, which name each folder searched for the game: in a folder that wasn't used, a name next
  to an underscore, a name of one or two letters and the rest of a folder name that starts with your profile folder's
  name stay.

## Personal data

sf-save-health handles none beyond what is in your own save and file paths, as described above. Nothing leaves your
computer unless you copy a report somewhere yourself.

## Downloading it

Downloading sf-save-health from GitHub is covered by GitHub's own
[privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement).
sf-save-health's author receives only the public download counts GitHub shows.

## Questions

Open an issue at https://github.com/taosecurity/sf-save-health/issues.
