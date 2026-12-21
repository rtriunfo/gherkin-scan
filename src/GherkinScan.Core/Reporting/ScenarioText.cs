using System.Text;
using GherkinScan.Core.Rules;

namespace GherkinScan.Core.Reporting;

/// <summary>Finds the scenario a violation belongs to and rebuilds its Gherkin text, for reports that show it.</summary>
public sealed class ScenarioText
{
    private readonly Dictionary<(string Path, int Line), ScenarioInfo> _scenarios;
    private readonly Dictionary<string, int[]> _scenarioLines;

    public ScenarioText(ScanResult scan)
    {
        _scenarios = scan.Files
            .SelectMany(f => f.Scenarios.Select(s => (Key: (f.Path, s.Line), Scenario: s)))
            .ToDictionary(x => x.Key, x => x.Scenario);
        _scenarioLines = scan.Files.ToDictionary(
            f => f.Path,
            f => f.Scenarios.Select(s => s.Line).Order().ToArray(),
            StringComparer.Ordinal);
    }

    /// <summary>The scenario containing the violation's line (some rules point at a step, not the scenario).</summary>
    public ScenarioInfo? For(Violation v) => _scenarios.GetValueOrDefault((v.Path, ScenarioLine(v.Path, v.Line)));

    /// <summary>The other scenario of a GS008 pair.</summary>
    public ScenarioInfo? Related(Violation v) =>
        v.RelatedPath is not null && v.RelatedLine is { } line ? _scenarios.GetValueOrDefault((v.RelatedPath, line)) : null;

    private int ScenarioLine(string path, int line)
    {
        if (!_scenarioLines.TryGetValue(path, out var lines) || lines.Length == 0)
        {
            return line;
        }

        var index = Array.BinarySearch(lines, line);
        return index >= 0 ? lines[index] : lines[Math.Max(0, ~index - 1)];
    }

    /// <summary>
    /// The scenario rebuilt from the parsed steps, LF line endings, no trailing newline.
    /// Background steps appear as comments; Examples tables are not included.
    /// </summary>
    public static string Gherkin(ScenarioInfo scenario)
    {
        var sb = new StringBuilder();
        if (scenario.BackgroundSteps.Count > 0)
        {
            Line(sb, "# Background (shared with other scenarios):");
            foreach (var step in scenario.BackgroundSteps)
            {
                Step(sb, step, "#   ");
            }
        }

        if (scenario.Tags.Count > 0)
        {
            Line(sb, string.Join(' ', scenario.Tags));
        }

        Line(sb, $"{(scenario.IsOutline ? "Scenario Outline" : "Scenario")}: {scenario.Name}");
        foreach (var step in scenario.Steps)
        {
            Step(sb, step, "  ");
        }

        return sb.ToString().TrimEnd('\n');
    }

    private static void Step(StringBuilder sb, StepInfo step, string indent)
    {
        Line(sb, $"{indent}{step.Keyword} {step.Text}");
        if (step.DocString is { } doc)
        {
            Line(sb, $"{indent}  \"\"\"");
            foreach (var line in doc.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
            {
                Line(sb, $"{indent}  {line}");
            }

            Line(sb, $"{indent}  \"\"\"");
        }

        foreach (var row in step.Table)
        {
            Line(sb, $"{indent}  | {string.Join(" | ", row)} |");
        }
    }

    private static void Line(StringBuilder sb, string text) => sb.Append(text).Append('\n');
}
