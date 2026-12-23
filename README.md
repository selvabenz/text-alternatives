# Tamil Divine Name — Paratext 9.5 Plugin

Target: **Paratext 9.5.110.1** on Windows, Plugin API 2.0.100 / .NET Framework 4.8.

Purpose: keep one authoritative Tamil Scripture project in Paratext while managing three editorially approved render profiles for YHWH:

- கர்த்தர்
- யாவே
- யெகோவா

The plugin is **non-destructive**. It reads Scripture, builds a registry of divine-name occurrences, runs Tamil boundary-sandhi QA, and exports publication USFM for one profile. It never writes to the live Paratext project.

## Why boundary-aware rendering is required

The selectable unit is not merely the divine-name word. Tamil can change at both boundaries:

`previous word | left sandhi | divine-name morphology | right sandhi | next word`

Example:

- கர்த்தர் profile: `நம்மைக் கர்த்தர் ...`
- யெகோவா profile: `நம்மை யெகோவா ...`

The preceding word changed because the initial consonant of the selected divine-name form changed.

## What the plugin does

- Adds a panel under Scripture Text > Tools > **Tamil Divine Name...**
- **Scan Chapter / Scan Whole Bible** find every `\nd ...\nd*` span (and nested `\+nd` in footnotes), including names in Psalm titles and book introductions.
- **Lexical fallback** (optional) also finds unmarked forms of கர்த்தர், யாவே and யெகோவா. These get their own keys (`...LEX.n`) and must each be approved or marked **Skip**. In the New Testament கர்த்தர் often refers to Jesus, so review these with care.
- The grid shows each occurrence with its previous and next word, a grammar tag (`NOM`, `ACC`, `DAT`, `GEN`, `INS`, `LOC`, `VOC`, `COMPOUND`, `OTHER`), and for each profile the name form, left join, right join and an approval tick.
- **Skip** publishes an occurrence unchanged in every profile.
- **Run QA** lists what still blocks an export for the selected profile, plus right-boundary sandhi suggestions for accusative forms.
- **Export Profile** writes one `.SFM` file per book for the selected profile.

The form already present in the source text is filled in as a draft for its own profile. Forms for the other two profiles are typed by the editor; nothing is published without an approval tick.

## Export safety rules

An export is all or nothing. It is refused, and nothing is written, unless all of the following hold:

1. The whole project is scanned again at export time, so the registry matches Scripture as it is now.
2. Every divine name found has an approved form for the selected profile, or is marked Skip.
3. Every approved left join can actually be applied to the word before the name.
4. After rendering, the text outside the divine-name zones is identical to the source, and every `\nd` span reads exactly as approved.

When an export is blocked, the reasons are listed below the grid.

## How review state is tracked

- **Context fingerprint.** Each record stores a hash of its reference, previous word, name and next word. If any of these change in Scripture, the next scan marks the record **Stale**, withdraws its approvals and any Skip decision, and shows the new context. Approving it again clears Stale.
- **Orphans.** A record whose divine name is no longer in Scripture is flagged **Orphan**. Orphans are ignored by QA and export and are kept until you choose **Remove Orphans**, because they may hold approved work.
- **Boundaries.** Paragraph and poetry markers (`\q1`, `\p`, ...) do not break sandhi, and footnotes are read across. Punctuation, headings and other markers do: no join is inferred or applied across them.
- **Saving.** The registry is saved after every scan and export, when you press **Save Registry**, when you switch project, and when the panel closes. Each save keeps the previous version as a `.bak` file.

The registry lives outside the Scripture project, in `%LOCALAPPDATA%\TamilDivineName\registries\<project>.json`. It is local to one Windows user on one computer and is **not** shared by Paratext Send/Receive, so include that folder in your backups.

## Not implemented yet

- No automatic generation of the forms for the other two profiles; they are typed per occurrence.
- The files in `config/` are reference samples of the intended rule and morphology tables. The plugin does not load them.
- Left-join suggestions exist in the engine but are not shown in QA, because the grammar of the previous word is not recorded.

## Build and install on the Paratext computer

For Paratext 9.5.110.1, double-click:

```text
build\BUILD-AND-INSTALL-DIAGNOSTIC.cmd
```

The window stays open on errors and writes `build-install.log` in the project root. Administrator permission is requested only for the install step, after compilation succeeds. Then restart Paratext and open a Scripture project.

Other launchers in `build\`:

| Launcher | Use |
| --- | --- |
| `CHECK-PREREQUISITES.cmd` | Show which build prerequisites are present |
| `BUILD-ONLY-DIAGNOSTIC.cmd` | Build without installing |
| `BUILD-WITH-AUTO-DEPENDENCY.cmd` | Build and install; downloads `NETStandard.Library 2.0.3` into `.build-deps` if no local `netstandard.dll` exists |
| `INSTALL-ONLY.cmd` | Install an already built `dist\TamilDivineName.ptxplg` |

The build compiles directly against the Paratext assemblies installed on the computer (`PluginInterfaces.dll`, `CorePluginInterfaces.dll`, `EmbeddedUiPluginInterfaces.dll`) with the .NET Framework compiler that ships with Windows. That compiler only understands C# 5, so the source is kept to C# 5 and checked before each build. See `TROUBLESHOOTING.md` for specific build errors.

To build from PowerShell instead:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\build\build-paratext95.ps1
.\build\install-paratext95.ps1
```

## Tests

```powershell
.\tests\run-tests.ps1
```

This compiles `src\Core` together with `tests\SelfTest.cs` and runs the result. Paratext is not required: everything in `src\Core` (locating names, registry, QA, rendering, export) is independent of the Paratext API. Only `src\Plugin` references Paratext.

## Build on GitHub Actions

The **Build Paratext 9.5 Plugin** workflow runs the C# 5 check and the tests, builds `src/TamilDivineName.csproj` against the Paratext Plugin API 2.0.100 NuGet packages, and uploads `TamilDivineName.ptxplg` as the `TamilDivineName-Paratext95` artifact.

Build output (`dist/`, `.ptxplg`), Paratext DLLs, registries and exported Scripture are excluded from the repository by `.gitignore`.

## Source layout

| Path | Contents |
| --- | --- |
| `src/Core/UsfmOccurrenceLocator.cs` | The one place that decides where divine names are; used by both scan and export |
| `src/Core/UsfmOccurrenceScanner.cs` | Turns located names into registry records and context hashes |
| `src/Core/RegistryUpdater.cs` | Merging scans, applying edits, stale and orphan handling |
| `src/Core/RegistryStore.cs` | Reading and writing registry files |
| `src/Core/TamilSandhiEngine.cs` | QA findings and sandhi suggestions |
| `src/Core/PublicationRenderer.cs`, `TextEdits.cs` | Rendering one book and the integrity checks |
| `src/Core/PublicationExporter.cs` | Whole-project scan and export |
| `src/Plugin/` | The Paratext panel and the adapter that reads books from Paratext |

## Important editorial rule

The algorithm may **suggest** Tamil sandhi. It never turns an unapproved suggestion into publication Scripture.
