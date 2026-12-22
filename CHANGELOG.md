# Changelog

gherkin-scan uses [semantic versioning](https://semver.org): `MAJOR.MINOR.PATCH`.

- **MAJOR**: a change that breaks existing use, such as removing or renaming a command-line option, exit code, rule ID, `gherkinscan.json` setting or JSON report field
- **MINOR**: a new feature that keeps existing use working
- **PATCH**: a bug fix or small change with no new features

Note changes under **Unreleased** as you make them. The release workflow turns that section into the next version's entry.

## [Unreleased]

- Scan Gherkin `.feature` files in any Gherkin language and report scenario, step and tag statistics.
- Eight rules (GS001 to GS008) covering missing or misplaced steps, long scenarios, UI wording, vague outcomes and near-duplicates.
- Reports as console, JSON, markdown, a task list or a self-contained HTML page.
- Set severities, limits, word lists and excluded files in `gherkinscan.json`, and suppress rules with `@scan-ignore:` tags.
- `--fail-on` and fixed exit codes for use in CI.
- `--trx` adds test durations from a test run to the reports.
- Windows (x64) and macOS (Apple silicon) downloads that need no .NET SDK or administrator rights, with an installer.
- `--update` installs the latest release and `--check-update` shows whether there is one. Scans never use the network.
- The `gherkin-review` skill for Claude Code and GitHub Copilot turns the results into a review.
