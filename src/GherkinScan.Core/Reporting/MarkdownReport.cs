using System.Globalization;
using System.Text;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Core.Reporting;

/// <summary>
/// Human-readable Markdown with Mermaid charts that render on GitHub, in VS Code and in Copilot Chat.
/// Deterministic: same input, same bytes.
/// </summary>
public static class MarkdownReport
{
    public const int MaxTableFiles = 50;

    public static string Render(ReportData d)
    {
        var sb = new StringBuilder();
        var c = d.Counts;

        Line(sb, "# Gherkin scan report");
        Line(sb);
        Line(sb, "| Measure | Value |");
        Line(sb, "|---|---:|");
        Row(sb, "Files", c.Files);
        Row(sb, "Features", c.Features);
        Row(sb, "Rules (`Rule:` blocks)", c.Rules);
        Row(sb, "Scenarios", c.Scenarios);
        Row(sb, "Scenario outlines", c.ScenarioOutlines);
        Row(sb, "Example rows", c.ExampleRows);
        Row(sb, "Steps", c.Steps);
        Row(sb, "Violations", d.Violations.Count);
        Line(sb, Inv($"| Violations per 100 scenarios | {d.ViolationsPer100Scenarios:0.00} |"));
        Line(sb, Inv($"| Scenarios with violations | {d.ScenariosWithViolations} ({d.ScenariosWithViolationsPercent:0.00}%) |"));
        Row(sb, "Errors", d.Errors);
        Row(sb, "Warnings", d.Warnings);
        Row(sb, "Info", d.Info);
        Row(sb, "Suppressed", d.Suppressions);
        Row(sb, "Parse errors", d.ParseErrors.Count);
        Row(sb, "Untagged scenarios", d.UntaggedScenarios);
        if (d.DuplicatePairsOmitted > 0)
        {
            Line(sb);
            Line(sb, Inv($"{d.DuplicatePairsOmitted} more near-duplicate pairs (GS008) were found but not reported; raise `maxPairs` in the config to see them."));
        }

        if (d.ByRule.Count > 0)
        {
            Line(sb);
            Line(sb, "## Violations by rule");
            Line(sb);
            BarChart(sb, "Violations by rule", d.ByRule.Select(r => r.Rule), "Violations", d.ByRule.Select(r => r.Count), horizontal: false);
            Line(sb);
            Line(sb, "| Rule | Severity | Count | Description |");
            Line(sb, "|---|---|---:|---|");
            var rules = d.Rules.ToDictionary(r => r.Id, StringComparer.Ordinal);
            foreach (var rule in d.ByRule)
            {
                var info = rules[rule.Rule];
                Line(sb, Inv($"| {rule.Rule} | {info.Severity?.ToName() ?? "off"} | {rule.Count} | {Cell(info.Description)} |"));
            }
        }

        if (d.WorstFiles.Count > 0)
        {
            Line(sb);
            Line(sb, "## Worst files");
            Line(sb);
            BarChart(sb, "Errors + warnings", d.WorstFiles.Select(f => f.Path), "Errors + warnings", d.WorstFiles.Select(f => f.Errors + f.Warnings), horizontal: true);
            Line(sb);
            Line(sb, "| File | Errors | Warnings |");
            Line(sb, "|---|---:|---:|");
            foreach (var file in d.WorstFiles)
            {
                Line(sb, Inv($"| {Cell(file.Path)} | {file.Errors} | {file.Warnings} |"));
            }
        }

        var steps = d.StepsPerScenario;
        Line(sb);
        Line(sb, "## Steps per scenario");
        Line(sb);
        Line(sb, Inv($"Excluding Background: mean {steps.Mean:0.00}, median {steps.Median:0.##}, 95th percentile {steps.P95}, max {steps.Max}."));
        Line(sb);
        BarChart(sb, "Scenarios by step count", steps.Histogram.Select(b => b.Label), "Scenarios", steps.Histogram.Select(b => b.Count), horizontal: false);

        if (d.TestRun is { } run)
        {
            TestRun(sb, run, c.Scenarios);
        }

        RuleFileTable(sb, d);

        if (d.ParseErrors.Count > 0)
        {
            Line(sb);
            Line(sb, "## Parse errors");
            Line(sb);
            Line(sb, "| File | Line | Message |");
            Line(sb, "|---|---:|---|");
            foreach (var e in d.ParseErrors)
            {
                Line(sb, Inv($"| {Cell(e.Path)} | {e.Line} | {Cell(e.Message)} |"));
            }
        }

        return sb.ToString();
    }

    private static void TestRun(StringBuilder sb, TestRunStats run, int scenarios)
    {
        Line(sb);
        Line(sb, "## Test run");
        Line(sb);
        Line(sb, $"{TestRunText.Results(run)} {TestRunText.Scenarios(run, scenarios)}");
        if (run.ScenariosRun == 0)
        {
            return;
        }

        Line(sb);
        Line(sb, Inv($"Durations of {run.TestsRun} tests: {TestRunText.Durations(run)}. {TestRunText.DurationNote}"));
        Line(sb);
        Line(sb, $"{TestRunText.Comparison(run)} {TestRunText.ComparisonNote}");
        Line(sb);
        Line(sb, "### Slowest scenarios");
        Line(sb);
        Line(sb, "| Scenario | Location | Outcome | Time | Runs | Slowest run | Steps | Violations |");
        Line(sb, "|---|---|---|---:|---:|---:|---:|---:|");
        foreach (var s in run.SlowestScenarios)
        {
            Line(sb, Inv($"| {Cell(s.Scenario)} | {Cell(s.Path)}:{s.Line} | {TestRunText.Outcome(s.Outcome)} | {TestRunText.Duration(s.TotalMs)} | {s.Runs} | {TestRunText.Duration(s.SlowestRunMs)} | {s.Steps} | {s.Violations} |"));
        }

        Line(sb);
        Line(sb, "### Slowest files");
        Line(sb);
        Line(sb, "| File | Time | Scenarios run | Failed |");
        Line(sb, "|---|---:|---:|---:|");
        foreach (var f in run.SlowestFiles)
        {
            Line(sb, Inv($"| {Cell(f.Path)} | {TestRunText.Duration(f.TotalMs)} | {f.Scenarios} | {f.Failed} |"));
        }
    }

    /// <summary>Counts per rule for each file with violations; "·" marks zero.</summary>
    private static void RuleFileTable(StringBuilder sb, ReportData d)
    {
        var files = d.Files
            .Where(f => f.Errors + f.Warnings + f.Info > 0)
            .OrderByDescending(f => f.Errors)
            .ThenByDescending(f => f.Warnings)
            .ThenByDescending(f => f.Info)
            .ThenBy(f => f.Path, StringComparer.Ordinal)
            .ToList();
        if (files.Count == 0)
        {
            return;
        }

        var rules = d.ByRule.Select(r => r.Rule).ToList();
        var counts = d.Violations
            .GroupBy(v => (v.Path, v.Rule))
            .ToDictionary(g => g.Key, g => g.Count());

        Line(sb);
        Line(sb, "## Violations by file and rule");
        Line(sb);
        Line(sb, "| File | " + string.Join(" | ", rules) + " | Total |");
        Line(sb, "|---|" + string.Concat(rules.Select(_ => "---:|")) + "---:|");
        foreach (var file in files.Take(MaxTableFiles))
        {
            var cells = rules.Select(r => counts.TryGetValue((file.Path, r), out var n) ? n.ToString(CultureInfo.InvariantCulture) : "·");
            Line(sb, Inv($"| {Cell(file.Path)} | {string.Join(" | ", cells)} | {file.Errors + file.Warnings + file.Info} |"));
        }

        if (files.Count > MaxTableFiles)
        {
            Line(sb);
            Line(sb, Inv($"{files.Count - MaxTableFiles} more files with violations are not shown; see the JSON report."));
        }
    }

    private static void BarChart(StringBuilder sb, string title, IEnumerable<string> labels, string axis, IEnumerable<int> values, bool horizontal)
    {
        Line(sb, "```mermaid");
        Line(sb, horizontal ? "xychart-beta horizontal" : "xychart-beta");
        Line(sb, $"    title \"{Quote(title)}\"");
        Line(sb, "    x-axis [" + string.Join(", ", labels.Select(l => $"\"{Quote(l)}\"")) + "]");
        Line(sb, $"    y-axis \"{Quote(axis)}\"");
        Line(sb, "    bar [" + string.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]");
        Line(sb, "```");
    }

    private static string Quote(string text) => text.Replace('"', '\'');

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).Replace('\n', ' ');

    private static void Row(StringBuilder sb, string label, int value) => Line(sb, Inv($"| {label} | {value} |"));

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void Line(StringBuilder sb, string text = "") => sb.Append(text).Append('\n');
}
