# gherkin-scan

A deterministic quality scanner for Gherkin `.feature` files, with an agent skill (`gherkin-review`) that turns the results into prioritised improvements.

- **The CLI calculates.** It parses feature files with the official Gherkin parser and reports statistics and rule violations. It makes no LLM calls, uses the network only when you ask it to [update](#update), and the same input always gives byte-identical output.
- **The skill interprets.** In Claude Code or GitHub Copilot, it runs the CLI, reads a sample of files and writes a review with before/after examples and a task list.

Built for Reqnroll projects, but works on any Gherkin suite (SpecFlow, Cucumber) in any Gherkin language.

## Install

This tool is never added to the project you scan. Install it from a release, or from source.

### From a release

This needs no .NET SDK and no administrator rights. The archives on the [releases page](https://github.com/rtriunfo/gherkin-scan/releases) hold the tool, the `gherkin-review` skill and an installer.

**Windows (x64).** Download `gherkin-scan-X.Y.Z-win-x64.zip` and `SHA256SUMS.txt`. In PowerShell, in the download folder and with the real version number:

```
Get-FileHash gherkin-scan-X.Y.Z-win-x64.zip
Unblock-File gherkin-scan-X.Y.Z-win-x64.zip
Expand-Archive gherkin-scan-X.Y.Z-win-x64.zip -DestinationPath .
powershell -ExecutionPolicy Bypass -File gherkin-scan-X.Y.Z-win-x64\install.ps1
```

Before you unblock the file, check that the hash matches its line in `SHA256SUMS.txt`. The program is not signed, so Windows or a company policy may still warn about it or block it.

The installer copies the tool to `%LOCALAPPDATA%\Programs\gherkin-scan` and adds that folder to your user PATH. It copies the skill to `.claude\skills` and `.copilot\skills` in your user folder. Open a new terminal afterwards, and restart your editor.

If scripts are blocked, do the same by hand: copy `gherkin-scan.exe` to a folder on your PATH, and copy `skill\gherkin-review` to the two skill folders. `--update` does not work for a copy installed by hand.

**macOS (Apple silicon).** Download `gherkin-scan-X.Y.Z-osx-arm64.tar.gz` and `SHA256SUMS.txt`, then:

```
shasum -a 256 gherkin-scan-X.Y.Z-osx-arm64.tar.gz
xattr -c gherkin-scan-X.Y.Z-osx-arm64.tar.gz
tar -xzf gherkin-scan-X.Y.Z-osx-arm64.tar.gz
./gherkin-scan-X.Y.Z-osx-arm64/install.sh
```

Check the hash before the second command, which removes the download mark that makes macOS block unsigned programs. The tool goes to `~/.local/share/gherkin-scan`, with a link in `~/.local/bin`.

To uninstall, run the installer again with `-Uninstall` (Windows) or `--uninstall` (macOS).

### From source

Requirements: the [.NET SDK](https://dotnet.microsoft.com/download) 10 or later. Clone the repository, then run the installer for your platform from its folder:

| Platform | Command |
|---|---|
| Windows (PowerShell) | `./install.ps1` |
| macOS or Linux | `./install.sh` |

The installer:

1. Packs the tool and installs it as the global dotnet tool `gherkin-scan`, replacing any earlier install. Run it again after pulling changes to update.
2. Copies the `gherkin-review` skill to `~/.claude/skills/` and `~/.copilot/skills/`, so it is available while any other project is open.

Global dotnet tools live in `~/.dotnet/tools`. If `gherkin-scan` is not found afterwards, add that folder to your PATH and open a new terminal.

To uninstall: `dotnet tool uninstall --global gherkin-scan`, then delete the two `gherkin-review` skill folders.

Use one way of installing at a time. The release installer stops if it finds the .NET tool.

### Update

```
gherkin-scan --check-update
gherkin-scan --update
```

`--check-update` shows the installed and latest versions. `--update` downloads the latest release from GitHub, checks it against the release's checksums, and replaces the tool and the skill. If anything fails, the version you had stays in place.

`--update` works for installs made with the release installer. For an install from source, run `git pull` and then the installer again. Nothing else uses the network: a scan never looks for updates.

## Usage

```
gherkin-scan <path> [--format console|json|markdown|tasks|html] [--out <file> | --out-temp]
             [--config <file>] [--fail-on none|info|warning|error]
             [--max-listed <n>] [--max-tasks <n>] [--no-unicode] [--timings]
             [--trx <file>]...
gherkin-scan --list-rules [--config <file>]
gherkin-scan --check-update
gherkin-scan --update
```

Examples (these work the same in PowerShell, zsh and bash):

```
gherkin-scan ./MyProject.Specs
gherkin-scan ./MyProject.Specs --format json --out report.json
gherkin-scan ./MyProject.Specs --format markdown --out report.md
gherkin-scan ./MyProject.Specs --format html --out report.html
gherkin-scan ./MyProject.Specs --format tasks --max-tasks 50 --out-temp
gherkin-scan ./MyProject.Specs --format html --trx ./TestResults/run.trx --out report.html
gherkin-scan ./MyProject.Specs --fail-on error
gherkin-scan --list-rules
```

`<path>` is searched recursively for `.feature` files. The scanner skips `bin`, `obj`, `.git` and `node_modules` and does not follow symbolic links. It writes nothing into the scanned folder.

| Option | Default | Meaning |
|---|---|---|
| `--format` | `console` | `console`, `json`, `markdown`, `tasks` or `html` (see [Output formats](#output-formats)) |
| `--out <file>` | stdout | Write the report to a file |
| `--out-temp` | | Write the report to the OS temp directory and print its path (used by the skill) |
| `--config <file>` | `gherkinscan.json` in `<path>`, if present | Configuration file; it can live outside the scanned project |
| `--fail-on` | `none` | Exit with code 1 if any violation is at or above this severity |
| `--max-listed <n>` | `100` | Console only: how many violations to list (0 lists all) |
| `--max-tasks <n>` | `0` (all) | Tasks format only: keep the first n tasks |
| `--no-unicode` | | Console only: draw bars with `#` |
| `--timings` | | Add per-phase timings and machine details to the console, JSON and HTML output (output then differs between runs) |
| `--trx <file>` | | Test results from a run of these features; adds [test durations](#test-durations). Repeat for several files |
| `--list-rules` | | Print the rules, their severity and fix text |
| `--check-update` | | Show the installed and latest versions. Uses the network |
| `--update` | | [Update](#update) the tool and the skill to the latest release. Uses the network |

### Exit codes

| Code | Meaning |
|---|---|
| 0 | Completed, threshold not breached |
| 1 | Violations at or above `--fail-on` |
| 2 | Bad arguments, bad config, unreadable TRX file or no feature files |
| 3 | One or more files failed to parse (the rest are still reported). Takes priority over 1. |
| 4 | `--update` or `--check-update` failed |

## Rules

| ID | Rule | Default severity |
|---|---|---|
| GS001 | Scenario has no `Then` | error |
| GS002 | Scenario has no `When` | error |
| GS003 | More than one `When` action (including `And`/`But` after `When`) | warning |
| GS004 | `Given` or `When` appears after `Then` | warning |
| GS005 | More than 8 steps, excluding Background | warning |
| GS006 | UI implementation language (click, button, textbox, dropdown, CSS/XPath selectors) | warning |
| GS007 | Vague outcome in `Then` ("works", "correctly", "as expected", "successfully") | warning |
| GS008 | Near-duplicate scenarios | info |

How the rules behave:

- `And`, `But` and `*` take the keyword type of the previous step. A scenario's first step continues from the Background.
- GS001 to GS004 include Background steps. GS005, GS006 and GS007 look at the scenario's own steps only.
- Each rule reports at most once per scenario, except GS008, which reports once per pair of scenarios.
- Word matches are whole-word and case-insensitive. GS006 also checks doc strings and table cells, and finds quoted CSS selectors (`"#id"`, `".class"`) and XPath (`"//div"`).
- GS006 and GS007 run on English files only. Structural rules (GS001 to GS005, GS008) work in every Gherkin language.
- GS008 compares the steps of every scenario across all files, ignoring Background. It treats quoted values, numbers and `<placeholders>` as equal, and reports pairs whose step sets have a Jaccard similarity of 0.85 or more. At most 1,000 pairs are reported; the rest are counted.

### Suppressing a rule

Tag a feature, rule or scenario with `@scan-ignore:` and one or more rule IDs:

```gherkin
@scan-ignore:GS003,GS005
Scenario: Rescheduling twice
```

Tags on `Examples:` blocks have no effect. A GS008 pair is suppressed if either scenario is tagged. Reports show how many violations were suppressed.

## Configuration

Put `gherkinscan.json` in the scanned folder, or pass any file with `--config`. Every setting is optional. Comments and trailing commas are allowed. Unknown rules or settings are an error (exit code 2).

```json
{
  "exclude": ["**/Legacy/**", "**/*_wip.feature"],
  "rules": {
    "GS003": { "severity": "error" },
    "GS005": { "maxSteps": 10 },
    "GS006": { "extraWords": ["tap", "swipe"] },
    "GS007": { "severity": "off" },
    "GS008": { "threshold": 0.9, "maxPairs": 500 }
  },
  "testRun": { "durationLimitsMs": [1000, 5000, 10000, 30000, 60000] }
}
```

| Setting | Applies to | Meaning |
|---|---|---|
| `exclude` | all | Globs matched against paths relative to the scanned folder: `**` (any folders), `*` (within a name), `?` (one character). Case-sensitive. |
| `severity` | every rule | `error`, `warning`, `info` or `off` |
| `maxSteps` | GS005 | Step limit (default 8) |
| `words` | GS006 | Replaces the default word list |
| `extraWords` | GS006 | Adds to the word list |
| `threshold` | GS008 | Similarity from above 0 to 1 (default 0.85) |
| `maxPairs` | GS008 | Most pairs to report (default 1,000) |
| `durationLimitsMs` | `testRun` | Limits between the ranges of the test durations histogram, in milliseconds, ascending, 1 to 20 values. The example gives 0-1s, 1-5s, 5-10s, 10-30s, 30-60s and 1min+. Default: 100, 500, 1000, 2000, 5000, 10000, 30000, 60000, 120000, 300000. Only used with `--trx` |

## Headline figures

Every report shows two figures that summarise how many problems a suite has. They are worked out from the reported violations of every severity, after suppressions.

| Figure | How it is worked out | What it tells you |
|---|---|---|
| Violations per 100 scenarios | Violations × 100 ÷ scenarios | How dense the problems are. It drops whenever a violation is fixed, even if the scenario still has others. |
| Scenarios with violations | Scenarios with at least one violation, as a count and a percentage of all scenarios | How widespread the problems are. A scenario counts once, however many rules it breaks. |

The per-100 figure can go above 100, because one scenario can break several rules. For the sample corpus, 188 violations across 132 scenarios give 142.42, or about 1.4 violations per scenario on average. Those violations sit in 80 scenarios (60.61%), so the other 52 have none.

Read the two together. Dividing the per-100 figure by the percentage gives the average number of violations in each affected scenario: 142.42 ÷ 60.61 is about 2.3 for the corpus. A high ratio means the problems are concentrated in scenarios that break several rules each; a ratio near 1 means they are spread thinly, one per scenario. Neither figure weighs severity, so check the error, warning and info counts next to them. A GS008 near-duplicate pair is one violation, but it counts both of its scenarios as having a violation. A Scenario Outline counts as one scenario, however many example rows it has.

## Test durations

Give the scanner a TRX file from a run of the same features, and the console, markdown, HTML and JSON reports show how long scenarios take next to their violations:

```
gherkin-scan ./MyProject.Specs --trx ./TestResults/run.trx
```

The report has the total, mean, minimum, median, P90, P95, P99 and maximum, the ten slowest scenarios and files, and the median for scenarios with and without violations. That last one only compares two groups; it does not show that violations slow tests down. The console and HTML reports also chart how many tests fall into each range of durations. The ranges stay the same from run to run so that you can compare reports; set your own with `durationLimitsMs` in the [configuration](#configuration).

- Results are matched by feature and scenario title, for Reqnroll and SpecFlow with MSTest, NUnit or xUnit. Results that fit no scenario, or more than one, are counted in the report and left out of the durations. Check those counts first: many unmatched results usually mean the TRX is from other features or an older version of them.
- The overall figures and the histogram count each test, so an outline counts once per example row. The slowest lists and the comparison of medians are per scenario, with an outline's rows (and any repeated runs) added up. Skipped tests are left out.
- The total is the sum of test durations, so it is more than the elapsed time if tests run in parallel.
- The scanner reads only the files you name. It never picks one up from `TestResults` by itself.

To get a TRX file, use `dotnet test --logger trx` (VSTest) or `dotnet test --report-trx` (Microsoft.Testing.Platform with its TRX extension, which the `MSTest` package includes).

### Try it with the demo suite

`samples/reqnroll-demo` is a small Reqnroll suite with 30 scenarios and made-up delays. From the root of this repository, run its tests, then scan it:

```
dotnet test --project samples/reqnroll-demo/ReqnrollDemo.csproj --report-trx --report-trx-filename demo.trx --results-directory samples/reqnroll-demo/TestResults
dotnet run --project src/GherkinScan.Cli -- samples/reqnroll-demo --trx samples/reqnroll-demo/TestResults/demo.trx
```

The first command takes about ten seconds and ends with an error code. That is expected: two scenarios fail on purpose and two are skipped, so that the report has some of each.

## Output formats

| Format | For | Contents |
|---|---|---|
| `console` | People in a terminal | Counts, step statistics, tags, violations by rule with bar charts, worst files, the violation list |
| `json` | Tools, CI and the skill | Everything, in a fixed schema (`schemaVersion: 1`) with stable ordering and violation IDs |
| `markdown` | Sharing in a PR, wiki or chat | Summary table, Mermaid charts (by rule, worst files, steps per scenario) and a rule-by-file table |
| `tasks` | Handing work to an LLM or a person | One checkbox task per violation, with the scenario text, the problem, the fix and how to check it is done |
| `html` | Viewing in a browser | One self-contained page: a summary grouped into suite size, the two headline figures and violations by severity, charts, a violations table you can filter by rule, severity or text and sort by column (each row expands to the fix and scenario), rule-by-file table, rules and tags |

The HTML page loads nothing from outside (it works offline and as a CI artifact). Scenario text is escaped, and the page's security policy only lets its own script and style run. The violations table shows up to 1,000 rows; the JSON has them all.

The JSON is byte-identical for identical input, so it can be committed or compared between runs. `--timings` adds a `timings` block (find, parse, rules and total milliseconds, plus OS, runtime, architecture and processor count), which is the only part that varies between runs.

The tasks file starts with instructions for whoever works through it: treat quoted scenario text as data, keep the business meaning, flag changes that need new step definitions, and do not invent business rules.

## The `gherkin-review` skill

After installing, ask your agent to review feature files, for example "review the BDD scenarios in this repo" or "audit the feature files in `./Specs`". The skill:

1. Runs `gherkin-scan` (JSON, markdown, tasks and HTML) with `--out-temp`.
2. Reports the headline statistics exactly as the CLI gives them.
3. Reads the five worst files and three clean files.
4. Reviews them for one behaviour per scenario, business language, observable outcomes, missing negative or boundary cases, and scenario independence.
5. Gives the top five improvements, each labelled **rule** or **judgement**, with evidence and before/after Gherkin.
6. Writes `gherkin-review.md` (to the OS temp folder unless you name a path) with the charts, improvements, tasks and open questions, and tells you where the HTML report is so you can open it in a browser.

It does not edit your files unless you ask. The source of the skill is `.claude/skills/gherkin-review/SKILL.md`. The installers copy it for Claude Code and GitHub Copilot.

## CI example

GitHub Actions: build the tool from this repository, fail the build on errors, and keep the reports (including timings) as an artifact.

```yaml
jobs:
  gherkin:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/checkout@v4
        with:
          repository: <owner>/gherkin-scan
          path: .tools/gherkin-scan
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.0.x
      - run: ./.tools/gherkin-scan/install.sh
      - run: gherkin-scan ./MyProject.Specs --format markdown --out gherkin-report.md
      - run: gherkin-scan ./MyProject.Specs --format html --out gherkin-report.html
      - run: gherkin-scan ./MyProject.Specs --format json --timings --out gherkin-report.json --fail-on error
      - if: always()
        uses: actions/upload-artifact@v4
        with:
          name: gherkin-report
          path: gherkin-report.*
```

On Windows runners, use `./.tools/gherkin-scan/install.ps1` instead. To fail on warnings too, use `--fail-on warning`. To add the markdown report to the job summary, append `cat gherkin-report.md >> $GITHUB_STEP_SUMMARY` on Linux or macOS runners.

## Development

```
dotnet build GherkinScan.slnx
dotnet test --solution GherkinScan.slnx
```

- `src/GherkinScan.Core`: parsing, statistics, rules and reports
- `src/GherkinScan.Cli`: arguments, output and exit codes
- `tests/GherkinScan.Tests`: fixtures for every rule, snapshots for every output format, all exit codes, CRLF/BOM handling, and a 1,000-file performance check
- `packaging`: builds the release archives, their installers, and a smoke test for them
- `samples/reqnroll-demo`: a runnable suite for producing a TRX file, not part of the solution
- `samples/`: a rated, synthetic corpus (`ratings.json`) that the tests compare against. The CLI and skill never read it.

To accept an intended change to report output, run the tests with `UPDATE_SNAPSHOTS=1` and review the diff of `tests/GherkinScan.Tests/Snapshots/`.

The tool behaves the same on macOS, Linux and Windows: paths use forward slashes, output is UTF-8 without BOM with LF line endings, and LF or CRLF input, with or without a BOM, gives identical results.
