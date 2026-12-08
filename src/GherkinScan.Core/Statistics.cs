namespace GherkinScan.Core;

public sealed record Counts(
    int Files,
    int Features,
    int Rules,
    int Scenarios,
    int ScenarioOutlines,
    int ExampleRows,
    int Steps);

public static class Statistics
{
    /// <summary>
    /// Counts for successfully parsed files. A Scenario Outline counts as one scenario.
    /// Steps are counted as written, so Background steps are counted once.
    /// </summary>
    public static Counts Count(ScanResult result)
    {
        var files = result.Files;
        var scenarios = files.SelectMany(f => f.Scenarios).ToList();

        return new Counts(
            Files: result.FilesFound,
            Features: files.Count(f => f.FeatureName is not null),
            Rules: files.Sum(f => f.RuleCount),
            Scenarios: scenarios.Count,
            ScenarioOutlines: scenarios.Count(s => s.IsOutline),
            ExampleRows: scenarios.Sum(s => s.ExampleRows),
            Steps: files.Sum(f => f.WrittenSteps));
    }

    /// <summary>Rounds to 2 decimal places, midpoint away from zero, as the spec requires for all non-integer statistics.</summary>
    public static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static double Per100(int count, int scenarios) =>
        scenarios == 0 ? 0 : Round2(count * 100.0 / scenarios);
}
