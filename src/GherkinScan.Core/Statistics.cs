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
}
