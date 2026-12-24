# Changelog

## 0.2.1

- No change to what the plugin does or shows. Registries, approvals and exported text are the same as in 0.2.0; the registry schema stays 0.2.0.
- The summary shown by **Run QA** (the blocking and other counts and the report lines) is now produced in `src/Core` instead of in the panel, so the self-test covers it. The self-test has 148 checks.

## 0.2.0

Export safety:

- Export now scans the whole project first and refuses to write anything unless every divine name found has an approved form for the selected profile. Previously a name in a chapter that was never scanned, or added after the last scan, was exported in its source form.
- Divine names in Psalm titles and book introductions (text before `\v 1`) and nested `\+nd` spans in footnotes are now found and rendered.
- The left sandhi join is now adjusted across poetry and paragraph line breaks and across footnotes. No join is inferred or applied across punctuation or headings.
- Export is all or nothing: books are rendered in memory and verified before any file is written. The integrity rule (only divine-name zones may differ from the source) is now actually checked.
- Books are read whole from Paratext, so exported files always include the `\id` line and introduction.
- Lexical-fallback occurrences can now be exported. They have their own keys (`...LEX.n`). Records created by the lexical fallback in 0.1.x are moved to the new keys on the first scan when their context is unchanged; any others appear as orphans and can be removed.

Review workflow:

- Approving a profile again clears the Stale flag. Previously a stale occurrence could never be exported again.
- Edits typed in the grid are kept when scanning, and are saved when switching project or closing the panel.
- Occurrences that no longer exist in Scripture are flagged Orphan and ignored by QA and export. New **Remove Orphans** button.
- New **Skip** column to publish an occurrence unchanged.
- QA no longer suggests a right join across punctuation, and reports a left join that cannot be applied.
- The grid is sorted in canonical book order with numeric verse order.
- Errors are reported in the panel instead of being thrown into Paratext. Commands are disabled while one is running.

Registry:

- Schema 0.2.0. Registries from 0.1.x load unchanged; keys and context hashes of `\nd` occurrences are the same, so existing approvals stay valid.
- Saving is atomic and keeps the previous file as `.bak`. A corrupt registry file is reported and left untouched.

Project:

- Source split into `src/Core` (no Paratext dependency) and `src/Plugin`.
- Self-test extended from 6 to over 130 checks covering scanning, registry, QA, rendering and export; `tests/run-tests.ps1` no longer needs Paratext.
- Replaced the placeholder GitHub Actions workflow with one that runs the tests and builds the plugin.
- Added `.gitignore`; build output is no longer committed.
- Plugin version reported to Paratext now matches the changelog.

## 0.1.6

- Standardize the Tamil display spelling to `யெகோவா`.
- Replace previous Tamil `யெஹோவா` examples and labels.
- Keep internal profile identifiers unchanged for registry/config compatibility.
- Keep the three visible Tamil profiles as `கர்த்தர்`, `யாவே`, and `யெகோவா`.
- No change to the rendering algorithm or Paratext 9.5 build compatibility.

## 0.1.5

- Fix a false positive in the C# 5 source compatibility checker.
- Valid verbatim regex strings ending with the regex `$` anchor are no longer mistaken for C# interpolated strings.
- Keep the direct build at C# 5 for the compiler available on the Paratext 9.5.110.1 computer.
- No changes to the Tamil algorithm, registry model, or Scripture rendering logic.

## 0.1.4

- Fix compilation on the legacy .NET Framework C# compiler present on the Paratext 9.5 computer.
- Change direct compiler language target from unsupported C# 7.3 to C# 5.
- Remove unsupported `csc /version` invocation; report the compiler executable file version instead.
- Remove `/utf8output` from the legacy direct compiler arguments.
- Add a C# 5 source-compatibility preflight check.
- Align the optional SDK-style project file to C# 5.
- No changes to the Tamil rendering algorithm or Scripture data.

## 0.1.3

- Search Paratext, NuGet cache, and installed .NET SDK packs for `netstandard.dll`.
- Add one-time bootstrap of official `NETStandard.Library 2.0.3` when no local reference exists.
- Store bootstrapped references only under `.build-deps`.
- Add `BUILD-WITH-AUTO-DEPENDENCY.cmd`.
- Keep live Paratext Scripture untouched until a plugin build succeeds.

## 0.1.2

- Fix `netstandard.dll` detection on machines without the .NET Framework Developer Pack.
- Search Windows .NET Framework runtime `Facades` folders.
- Add targeted fallback search for `netstandard.dll`.
- Add `CHECK-PREREQUISITES.cmd`.
- Keep Developer Pack installation as the final fallback.

## 0.1.1

- Fix build-and-install window closing immediately on errors.
- Add persistent `build-install.log`.
- Add diagnostic build and build-only launchers.
- Auto-detect Paratext 9 plugin interface DLLs.
- Report detected Paratext and interface DLL versions.
- Improve .NET Framework 4.8 facade detection.
- Compile through a response file to avoid Windows path/quoting issues.
- Add additional .NET Standard facade references.
- Request Administrator elevation only for the install step.
- Add installation verification and troubleshooting documentation.

## 0.1.0

- Initial Paratext 9.5.110.1-targeted implementation.
- Boundary-aware YHWH registry.
- Three profiles: கர்த்தர் / யாவே / யெகோவா.
- Current chapter and whole-Bible scanning.
- Context-staleness protection.
- Tamil sandhi suggestion engine.
- Human approval gating.
- Whole-Bible publication USFM export.
- Direct Windows build script against Paratext 9.5 interface assemblies.
