# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

`gherkin-scan`: a deterministic .NET 10 CLI that scans Gherkin `.feature` files and reports statistics and rule violations (GS001 to GS008), plus an agent skill (`.claude/skills/gherkin-review/SKILL.md`) that runs the CLI and turns its output into a review. `SPEC.md` is the authoritative spec; `README.md` is the user-facing doc. When behaviour, options or output change, keep both in step with the code.

## Commands

```
dotnet build GherkinScan.slnx
dotnet test --solution GherkinScan.slnx
```

- Tests use xUnit v3 on Microsoft.Testing.Platform (set in `global.json`). Run one class or test with xUnit's MTP filters, e.g. `dotnet test --solution GherkinScan.slnx --filter-class "*HtmlReportTests"` or `--filter-method "*Content_security_policy*"`.
- Accept an intended report change: run tests with `UPDATE_SNAPSHOTS=1`, then review the diff in `tests/GherkinScan.Tests/Snapshots/` (JSON, markdown, tasks and HTML output for `samples/corpus/`; `toolVersion` is masked).
- Produce a real TRX for `--trx`: `dotnet test --project samples/reqnroll-demo/ReqnrollDemo.csproj --report-trx --report-trx-filename demo.trx --results-directory samples/reqnroll-demo/TestResults` (two scenarios fail on purpose; not in the solution).
- Run the tool from source: `dotnet run --project src/GherkinScan.Cli -- samples/corpus --format json`.
- Install locally as a global tool plus the skill: `./install.sh` (or `./install.ps1`). It packs with a unique `local.<timestamp>` pre-release suffix because `dotnet tool update` ignores unchanged versions.
- Build and smoke test the macOS archive: `python3 packaging/build.py out/new --version 1.0.1 --platform osx-arm64`, the same with `out/old` and `1.0.0`, then `python3 packaging/smoke_test.py out/new out/old`. It uses a temporary home folder. The Windows archive is only tested in CI.
- `TreatWarningsAsErrors` is on (`Directory.Build.props`), so any warning fails the build.
- Projects are listed in `GherkinScan.slnx`; edit it by hand rather than with `dotnet sln add`.

## Architecture

Pipeline, all in `src/GherkinScan.Core`:

1. `FeatureFileFinder` + `ScanConfig.IsExcluded` find files (skips bin/obj/.git/node_modules, no symlinks; excludes use the custom `Configuration/Glob`, case-sensitive, on forward-slash relative paths).
2. `FeatureFileParser` parses each file with the official `Gherkin` NuGet parser into the model in `Model.cs`. Never parse feature files with regex. Unreadable or non-UTF-8 files become `ParseError`s; `Scanner.Scan` returns a `ScanResult`.
3. `Rules/Analyzer.Analyze` runs each `IScenarioRule` (GS001 to GS007, in `ScenarioRules.cs` and `TextRules.cs`) per scenario, then `DuplicateRule` (GS008, cross-file Jaccard with size and prefix filtering, capped by `maxPairs`). It applies configured severities and `@scan-ignore:` suppression tags and returns violations in a stable order. Each rule's fixed description and fix text live on the rule itself.
4. With `--trx`, `TestRun/TrxReader` reads test results and `ScenarioMatcher` links them to scenarios by generated class and method name (never guessing); `TestRunStats` holds the figures.
5. `Reporting/ReportData.Build` computes everything the reports show once (counts, step stats, tags, by-rule, worst files); every format (`ConsoleReport`, `JsonReport`, `MarkdownReport`, `TasksReport`, `HtmlReport`) renders from it, so formats cannot disagree. `ScenarioText` rebuilds scenario text from parsed steps for tasks and HTML.

`src/GherkinScan.Cli/Cli.cs` handles arguments (System.CommandLine), config loading, format dispatch, `--out` / `--out-temp`, and exit codes (0 ok, 1 `--fail-on` breached, 2 bad args/config/no files, 3 parse errors, which wins over 1, 4 update failed). `Program.cs` only wires stdout/stderr writers, so tests call `Cli.Run` directly.

`src/GherkinScan.Cli/Updater.cs` handles `--check-update` and `--update`, the only code that may use the network. Tests replace the outside world through `UpdateEnvironment`.

`packaging/` holds `build.py` (release archives for win-x64 and osx-arm64), the installers that go inside them (not the root `install.*`, which install from source) and `smoke_test.py`.

New rule checklist: implement `IScenarioRule` (or extend the duplicate logic), register it in `Analyzer.ScenarioRules`, add pass and fail fixtures under `tests/GherkinScan.Tests/Fixtures/rules/`, and update the rule tables in README and SPEC.

## Invariants that are easy to break

- **Determinism**: same input gives byte-identical output. Use ordinal sorting, invariant culture (`InvariantGlobalization` is on), 2-decimal midpoint-away-from-zero rounding. No timestamps, absolute paths or machine values except in the `--timings` block.
- **Cross-platform**: output paths use forward slashes; output is UTF-8 without BOM with LF endings; LF/CRLF and BOM input must give identical results and violation IDs. `.gitattributes` keeps `.feature` files, `samples/**` and test fixtures byte-exact; do not normalise them.
- **Violation IDs**: `T-<rule>-<first 8 hex of SHA-256 of path>-<line>`, with GS008 appending the related path hash and line.
- **HTML report**: fully self-contained (no external resources), every scanned value HTML-escaped, no inline `style` attributes, and the CSP lists SHA-256 hashes of the embedded style and script. Changing that CSS or JS changes the hashes; tests check they match.
- **Writes nothing into the scanned folder.** Temp output goes to `<OS temp>/gherkin-scan/`.
- **`samples/ratings.json`** holds expected rule hits per corpus file. If `CorpusCountTests`/`RatingsTests` disagree with it, report the difference and ask; do not edit the expectations to make tests pass. The CLI and skill must never read this file.
- **Skill and README commands** must work in both PowerShell and zsh (no bash-only syntax), and the skill uses only the `name` and `description` frontmatter fields (shared with GitHub Copilot).

## Releases

- Add a line under `## [Unreleased]` in CHANGELOG.md for each user-visible change.
- Versions follow semver. Only the release workflow changes the version (`VersionPrefix` in `Directory.Build.props`); never edit it or tag by hand.
- To release: Actions -> release -> Run workflow. It is a dry run by default.

## Agent skills

### Issue tracker

Issues and specs live as GitHub issues in `rtriunfo/gherkin-scan` (public), managed with the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default labels: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.
