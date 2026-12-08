namespace GherkinScan.Core;

public sealed record Counts(
    int Files,
    int Features,
    int Rules,
    int Scenarios,
    int ScenarioOutlines,
    int ExampleRows,
    int Steps);

public sealed record HistogramBucket(string Label, int Min, int Max, int Count);

/// <summary>Steps per scenario counts the scenario's own steps, excluding Background, as GS005 does.</summary>
public sealed record StepStats(double Mean, double Median, int P95, int Max, IReadOnlyList<HistogramBucket> Histogram);

public sealed record TagCount(string Tag, int Scenarios);

public static class Statistics
{
    /// <summary>Buckets for the steps-per-scenario histogram. "0" catches scenarios with no steps.</summary>
    public static IReadOnlyList<(string Label, int Min, int Max)> Buckets { get; } =
    [
        ("0", 0, 0),
        ("1-3", 1, 3),
        ("4-6", 4, 6),
        ("7-8", 7, 8),
        ("9-12", 9, 12),
        ("13+", 13, int.MaxValue),
    ];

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

    public static StepStats Steps(ScanResult result)
    {
        var counts = result.Files.SelectMany(f => f.Scenarios).Select(s => s.Steps.Count).Order().ToArray();
        var histogram = Buckets
            .Select(b => new HistogramBucket(b.Label, b.Min, b.Max, counts.Count(c => c >= b.Min && c <= b.Max)))
            .ToList();

        if (counts.Length == 0)
        {
            return new StepStats(0, 0, 0, 0, histogram);
        }

        var middle = counts.Length / 2;
        var median = counts.Length % 2 == 1 ? counts[middle] : (counts[middle - 1] + counts[middle]) / 2.0;

        // Nearest-rank percentile: the smallest value with at least 95% of values at or below it.
        var rank = (int)Math.Ceiling(0.95 * counts.Length);

        return new StepStats(
            Round2(counts.Average()),
            Round2(median),
            counts[rank - 1],
            counts[^1],
            histogram);
    }

    /// <summary>Scenarios per tag, including tags inherited from the feature and rule, and Examples tags.</summary>
    public static (IReadOnlyList<TagCount> Tags, int Untagged) Tags(ScanResult result)
    {
        var scenarios = result.Files.SelectMany(f => f.Scenarios).ToList();
        var tagSets = scenarios.Select(s => s.Tags.Concat(s.ExamplesTags).ToHashSet(StringComparer.Ordinal)).ToList();

        var tags = tagSets
            .SelectMany(t => t)
            .GroupBy(t => t, StringComparer.Ordinal)
            .Select(g => new TagCount(g.Key, g.Count()))
            .OrderByDescending(t => t.Scenarios)
            .ThenBy(t => t.Tag, StringComparer.Ordinal)
            .ToList();

        return (tags, tagSets.Count(t => t.Count == 0));
    }

    /// <summary>Rounds to 2 decimal places, midpoint away from zero, as the spec requires for all non-integer statistics.</summary>
    public static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static double Per100(int count, int scenarios) =>
        scenarios == 0 ? 0 : Round2(count * 100.0 / scenarios);
}
