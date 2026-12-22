using System.Globalization;
using System.Text;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Core.Reporting;

/// <summary>Plain-text report. Always uses LF line endings, whatever the OS.</summary>
public static class ConsoleReport
{
    public const int DefaultMaxListed = 100;
    public const int BarWidth = 30;
    public const int TopTags = 10;

    /// <param name="maxListed">How many violations to list individually; 0 lists them all.</param>
    /// <param name="unicode">Draw bars with block characters; false uses '#' for consoles without Unicode.</param>
    public static string Render(ReportData data, int maxListed = DefaultMaxListed, bool unicode = true)
    {
        var counts = data.Counts;
        var sb = new StringBuilder();

        Line(sb, "gherkin-scan");
        Line(sb);
        Row(sb, "Files", counts.Files);
        Row(sb, "Features", counts.Features);
        Row(sb, "Rules", counts.Rules);
        Row(sb, "Scenarios", counts.Scenarios);
        Row(sb, "Scenario outlines", counts.ScenarioOutlines);
        Row(sb, "Example rows", counts.ExampleRows);
        Row(sb, "Steps", counts.Steps);

        var steps = data.StepsPerScenario;
        Line(sb);
        Line(sb, "Steps per scenario (excluding Background)");
        Line(sb, Inv($"  mean {steps.Mean:0.00}  median {steps.Median:0.##}  p95 {steps.P95}  max {steps.Max}"));
        var maxBucket = steps.Histogram.Max(b => b.Count);
        foreach (var bucket in steps.Histogram)
        {
            Line(sb, Inv($"  {bucket.Label,-6}{bucket.Count,6}  {Bar(bucket.Count, maxBucket, unicode)}").TrimEnd());
        }

        Line(sb);
        Line(sb, Inv($"Tags ({data.Tags.Count} distinct, {data.UntaggedScenarios} untagged scenarios)"));
        foreach (var tag in data.Tags.Take(TopTags))
        {
            Line(sb, Inv($"  {tag.Scenarios,6}  {tag.Tag}"));
        }

        if (data.Tags.Count > TopTags)
        {
            Line(sb, Inv($"  ... {data.Tags.Count - TopTags} more"));
        }

        Line(sb);
        Row(sb, "Violations", data.Violations.Count);
        Row(sb, "  error", data.Errors);
        Row(sb, "  warning", data.Warnings);
        Row(sb, "  info", data.Info);
        Line(sb, Inv($"  {"Per 100 scenarios",-20}{data.ViolationsPer100Scenarios,8:0.00}"));
        Line(sb, Inv($"  {"Scenarios affected",-20}{data.ScenariosWithViolations,8} ({data.ScenariosWithViolationsPercent:0.00}%)"));
        Row(sb, "Suppressed", data.Suppressions);
        Row(sb, "Parse errors", data.ParseErrors.Count);
        if (data.DuplicatePairsOmitted > 0)
        {
            Row(sb, "GS008 pairs omitted", data.DuplicatePairsOmitted);
        }

        if (data.ByRule.Count > 0)
        {
            Line(sb);
            Line(sb, "By rule");
            var severities = data.Rules.ToDictionary(r => r.Id, r => r.Severity?.ToName() ?? "off", StringComparer.Ordinal);
            var maxRule = data.ByRule.Max(r => r.Count);
            foreach (var rule in data.ByRule)
            {
                var label = $"{rule.Rule} {severities.GetValueOrDefault(rule.Rule, "")}";
                Line(sb, Inv($"  {label,-20}{rule.Count,8}  {Bar(rule.Count, maxRule, unicode)}"));
            }
        }

        if (data.WorstFiles.Count > 0)
        {
            Line(sb);
            Line(sb, "Worst files (errors, warnings)");
            foreach (var file in data.WorstFiles)
            {
                Line(sb, Inv($"  {file.Errors,4} {file.Warnings,4}  {file.Path}"));
            }
        }

        if (data.TestRun is { } run)
        {
            TestRun(sb, run, counts.Scenarios, unicode);
        }

        if (data.Violations.Count > 0)
        {
            var listed = maxListed <= 0 ? data.Violations : data.Violations.Take(maxListed).ToList();
            Line(sb);
            Line(sb, "Violations");
            foreach (var v in listed)
            {
                Line(sb, Inv($"  {v.Path}:{v.Line}  {v.Rule} {v.Severity.ToName()}  {v.Message}  [{v.Scenario}]"));
            }

            var hidden = data.Violations.Count - listed.Count;
            if (hidden > 0)
            {
                Line(sb, Inv($"  ... {hidden} more not shown (use --max-listed 0 to list all, or --format json)"));
            }
        }

        if (data.ParseErrors.Count > 0)
        {
            Line(sb);
            Line(sb, Inv($"Parse errors ({data.ParseErrors.Count})"));
            foreach (var error in data.ParseErrors)
            {
                var location = error.Line > 0 ? Inv($"{error.Path}:{error.Line}") : error.Path;
                Line(sb, $"  {location}  {error.Message}");
            }
        }

        if (data.Timings is { } t)
        {
            Line(sb);
            Line(sb, "Timings (ms)");
            Line(sb, Inv($"  find {t.FindMs:0.0}  parse {t.ParseMs:0.0}  rules {t.RulesMs:0.0}  total {t.TotalMs:0.0}"));
            Line(sb, Inv($"  {t.Os}, {t.Runtime}, {t.Architecture}, {t.Processors} processors"));
        }

        return sb.ToString();
    }

    private static void TestRun(StringBuilder sb, TestRunStats run, int scenarios, bool unicode)
    {
        Line(sb);
        Line(sb, "Test run");
        Line(sb, $"  {TestRunText.Results(run)}");
        Line(sb, $"  {TestRunText.Scenarios(run, scenarios)}");
        if (run.ScenariosRun == 0)
        {
            return;
        }

        Line(sb, Inv($"  Durations of {run.TestsRun} tests: {TestRunText.Durations(run)}"));
        Line(sb, $"  {TestRunText.Comparison(run)}");
        Line(sb);
        Line(sb, "Test durations (tests per bucket)");
        var width = Math.Max(10, run.Histogram.Max(b => b.Label.Length));
        var most = run.Histogram.Max(b => b.Count);
        Line(sb, $"  {"Bucket".PadRight(width)}  Count");
        foreach (var bucket in run.Histogram)
        {
            Line(sb, Inv($"  {bucket.Label.PadRight(width)}  {bucket.Count,5}  {Bar(bucket.Count, most, unicode)}").TrimEnd());
        }
        Line(sb);
        Line(sb, "Slowest scenarios (time, runs, steps, violations)");
        foreach (var s in run.SlowestScenarios)
        {
            var failed = s.Outcome == TestOutcome.Failed ? "  failed" : "";
            Line(sb, Inv($"  {TestRunText.Duration(s.TotalMs),9} {s.Runs,4} {s.Steps,4} {s.Violations,4}  {s.Path}:{s.Line}  [{s.Scenario}]{failed}"));
        }

        Line(sb);
        Line(sb, "Slowest files (time, scenarios run, failed)");
        foreach (var f in run.SlowestFiles)
        {
            Line(sb, Inv($"  {TestRunText.Duration(f.TotalMs),9} {f.Scenarios,4} {f.Failed,4}  {f.Path}"));
        }
    }

    /// <summary>Text for <c>--list-rules</c>.</summary>
    public static string RenderRules(IReadOnlyList<EffectiveRule> rules)
    {
        var sb = new StringBuilder();
        foreach (var rule in rules)
        {
            Line(sb, $"{rule.Id}  {rule.Severity?.ToName() ?? "off",-8} {rule.Description}");
            Line(sb, $"       Fix: {rule.Fix}");
        }

        return sb.ToString();
    }

    /// <summary>Bar length scaled with integer arithmetic, so output is identical on every machine.</summary>
    public static string Bar(int value, int max, bool unicode)
    {
        if (value <= 0 || max <= 0)
        {
            return "";
        }

        var length = Math.Max(1, value * BarWidth / max);
        return new string(unicode ? '█' : '#', length);
    }

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void Row(StringBuilder sb, string label, int value) =>
        Line(sb, Inv($"  {label,-20}{value,8}"));

    private static void Line(StringBuilder sb, string text = "") => sb.Append(text).Append('\n');
}
