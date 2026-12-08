using System.Globalization;
using System.Text;
using GherkinScan.Core.Rules;

namespace GherkinScan.Core.Reporting;

/// <summary>Plain-text report. Always uses LF line endings, whatever the OS.</summary>
public static class ConsoleReport
{
    public const int DefaultMaxListed = 100;

    /// <param name="maxListed">How many violations to list individually; 0 lists them all.</param>
    public static string Render(ReportData data, int maxListed = DefaultMaxListed)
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

        Line(sb);
        Row(sb, "Violations", data.Violations.Count);
        Row(sb, "  error", data.Errors);
        Row(sb, "  warning", data.Warnings);
        Row(sb, "  info", data.Info);
        Line(sb, Inv($"  {"Per 100 scenarios",-20}{data.ViolationsPer100Scenarios,8:0.00}"));
        Row(sb, "Suppressed", data.Suppressions);
        Row(sb, "Parse errors", data.ParseErrors.Count);

        if (data.ByRule.Count > 0)
        {
            Line(sb);
            Line(sb, "By rule");
            var severities = data.Rules.ToDictionary(r => r.Id, r => r.Severity?.ToName() ?? "off", StringComparer.Ordinal);
            foreach (var rule in data.ByRule)
            {
                Row(sb, $"{rule.Rule} {severities.GetValueOrDefault(rule.Rule, "")}", rule.Count);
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

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void Row(StringBuilder sb, string label, int value) =>
        Line(sb, Inv($"  {label,-20}{value,8}"));

    private static void Line(StringBuilder sb, string text = "") => sb.Append(text).Append('\n');
}
