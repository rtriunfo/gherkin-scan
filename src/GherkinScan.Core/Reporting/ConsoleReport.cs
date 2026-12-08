using System.Globalization;
using System.Text;

namespace GherkinScan.Core.Reporting;

/// <summary>Plain-text report. Always uses LF line endings, whatever the OS.</summary>
public static class ConsoleReport
{
    public static string Render(ScanResult result)
    {
        var counts = Statistics.Count(result);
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

        if (result.ParseErrors.Count > 0)
        {
            Line(sb);
            Line(sb, string.Create(CultureInfo.InvariantCulture, $"Parse errors ({result.ParseErrors.Count})"));
            foreach (var error in result.ParseErrors)
            {
                var location = error.Line > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"{error.Path}:{error.Line}")
                    : error.Path;
                Line(sb, $"  {location}  {error.Message}");
            }
        }

        return sb.ToString();
    }

    private static void Row(StringBuilder sb, string label, int value) =>
        Line(sb, string.Create(CultureInfo.InvariantCulture, $"  {label,-20}{value,8}"));

    private static void Line(StringBuilder sb, string text = "") => sb.Append(text).Append('\n');
}
