using System.Globalization;
using GherkinScan.Core.Reporting;
using GherkinScan.Core.Rules;

namespace GherkinScan.Core.TestRun;

/// <param name="Runs">Executed results: 1 for a scenario, one per example row for an outline. 0 when skipped.</param>
/// <param name="TotalMs">Sum of the runs.</param>
/// <param name="Steps">The scenario's own steps, excluding Background, as GS005 counts them.</param>
public sealed record ScenarioTiming(
    string Path,
    int Line,
    string Scenario,
    TestOutcome Outcome,
    int Runs,
    double TotalMs,
    double SlowestRunMs,
    int Steps,
    int Violations);

public sealed record FileTiming(string Path, int Scenarios, int Failed, double TotalMs);

/// <summary>Tests that took at least the previous bucket's limit and less than this one's.</summary>
public sealed record DurationBucket(string Label, int Count);

/// <param name="MedianMs">Null when the group is empty.</param>
public sealed record TimingGroup(int Scenarios, double? MedianMs);

/// <summary>
/// What a test run says about the scanned scenarios. The overall durations and the histogram are per test, where each
/// outline row is one test. The groups and slowest lists are per scenario, with an outline's rows added up. Skipped
/// tests are left out of both. Milliseconds are rounded to 2 decimal places.
/// </summary>
public sealed record TestRunStats(
    int Results,
    int Matched,
    int Unmatched,
    int Ambiguous,
    int ScenariosRun,
    int Passed,
    int Failed,
    int Skipped,
    int WithoutResult,
    int TestsRun,
    double TotalMs,
    double MeanMs,
    double MinMs,
    double MedianMs,
    double P90Ms,
    double P95Ms,
    double P99Ms,
    double MaxMs,
    IReadOnlyList<DurationBucket> Histogram,
    TimingGroup WithViolations,
    TimingGroup WithoutViolations,
    IReadOnlyList<ScenarioTiming> SlowestScenarios,
    IReadOnlyList<FileTiming> SlowestFiles)
{
    public const int SlowestCount = 10;

    /// <summary>
    /// Default limits between the histogram's ranges. They widen, because a few scenarios are usually far slower than the
    /// rest, and are fixed so that reports can be compared.
    /// </summary>
    public static IReadOnlyList<int> DefaultDurationLimitsMs { get; } = 
        [100, 500, 1000, 2000, 5000, 10000, 30000, 60000, 120000, 300000];

    public static TestRunStats Build(
        ScanResult scan,
        IReadOnlyList<Violation> violations,
        IReadOnlyList<TestResult> results,
        IReadOnlyList<int>? durationLimitsMs = null)
    {
        var match = ScenarioMatcher.Match(scan, results);
        var violationCounts = CountByScenario(scan, violations);

        var scenarios = match.Matched
            .GroupBy(m => (m.Path, m.Scenario.Line))
            .Select(g => Combine(g.Key.Path, g.First().Scenario, g.Select(m => m.Result), violationCounts.GetValueOrDefault(g.Key)))
            .ToList();
        var run = scenarios
            .Where(s => s.Timing.Runs > 0)
            .OrderByDescending(s => s.Total)
            .ThenBy(s => s.Timing.Path, StringComparer.Ordinal)
            .ThenBy(s => s.Timing.Line)
            .ToList();

        var tests = match.Matched.Where(m => m.Result.Outcome != TestOutcome.Skipped).Select(m => m.Result.Duration).Order().ToArray();
        var total = Sum(tests);
        return new TestRunStats(
            Results: results.Count,
            Matched: match.Matched.Count,
            Unmatched: match.Unmatched,
            Ambiguous: match.Ambiguous,
            ScenariosRun: run.Count,
            Passed: run.Count(s => s.Timing.Outcome == TestOutcome.Passed),
            Failed: run.Count(s => s.Timing.Outcome == TestOutcome.Failed),
            Skipped: scenarios.Count - run.Count,
            WithoutResult: scan.Files.Sum(f => f.Scenarios.Count) - scenarios.Count,
            TestsRun: tests.Length,
            TotalMs: Ms(total),
            MeanMs: tests.Length == 0 ? 0 : Statistics.Round2(total.TotalMilliseconds / tests.Length),
            MinMs: Percentile(tests, 0),
            MedianMs: Median(tests) ?? 0,
            P90Ms: Percentile(tests, 90),
            P95Ms: Percentile(tests, 95),
            P99Ms: Percentile(tests, 99),
            MaxMs: Percentile(tests, 100),
            Histogram: BuildHistogram(tests, durationLimitsMs ?? DefaultDurationLimitsMs),
            WithViolations: Group(run.Where(s => s.Timing.Violations > 0)),
            WithoutViolations: Group(run.Where(s => s.Timing.Violations == 0)),
            SlowestScenarios: run.Take(SlowestCount).Select(s => s.Timing).ToList(),
            SlowestFiles: run
                .GroupBy(s => s.Timing.Path, StringComparer.Ordinal)
                .Select(g => (Path: g.Key, Scenarios: g.Count(), Failed: g.Count(s => s.Timing.Outcome == TestOutcome.Failed), Total: Sum(g.Select(s => s.Total))))
                .OrderByDescending(f => f.Total)
                .ThenBy(f => f.Path, StringComparer.Ordinal)
                .Take(SlowestCount)
                .Select(f => new FileTiming(f.Path, f.Scenarios, f.Failed, Ms(f.Total)))
                .ToList());
    }

    /// <summary>One range below the first limit, one between each pair, and one from the last limit up.</summary>
    private static List<DurationBucket> BuildHistogram(TimeSpan[] durations, IReadOnlyList<int> limitsMs)
    {
        var buckets = new List<DurationBucket>();
        for (var i = 0; i <= limitsMs.Count; i++)
        {
            var from = i == 0 ? TimeSpan.Zero : TimeSpan.FromMilliseconds(limitsMs[i - 1]);
            var below = i == limitsMs.Count ? TimeSpan.MaxValue : TimeSpan.FromMilliseconds(limitsMs[i]);
            var label = Label(i == 0 ? 0 : limitsMs[i - 1], i == limitsMs.Count ? null : limitsMs[i]);
            buckets.Add(new DurationBucket(label, durations.Count(d => d >= from && d < below)));
        }

        return buckets;
    }

    /// <summary>
    /// "0-0.1s", "30-60s", "1-2min", "5min+". Minutes are used from one minute up, where they are exact to one decimal
    /// place. Labels are never rounded, so two ranges cannot share one.
    /// </summary>
    private static string Label(int from, int? to)
    {
        var minutes = from >= 60_000 && from % 6_000 == 0 && (to ?? 0) % 6_000 == 0;
        var (size, unit) = minutes ? (60_000m, "min") : (1_000m, "s");
        return to is { } limit ? $"{Number(from)}-{Number(limit)}{unit}" : $"{Number(from)}{unit}+";

        string Number(int ms) => (ms / size).ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static (ScenarioTiming Timing, TimeSpan Total) Combine(string path, ScenarioInfo scenario, IEnumerable<TestResult> results, int violations)
    {
        var executed = results.Where(r => r.Outcome != TestOutcome.Skipped).ToList();
        var outcome = executed.Count == 0
            ? TestOutcome.Skipped
            : executed.Any(r => r.Outcome == TestOutcome.Failed) ? TestOutcome.Failed : TestOutcome.Passed;
        var total = Sum(executed.Select(r => r.Duration));
        var slowest = executed.Select(r => r.Duration).DefaultIfEmpty().Max();

        return (new ScenarioTiming(path, scenario.Line, scenario.Name, outcome, executed.Count, Ms(total), Ms(slowest), scenario.Steps.Count, violations), total);
    }

    /// <summary>Violations per scenario. A GS008 pair counts for both of its scenarios, as in the headline figures.</summary>
    private static Dictionary<(string Path, int Line), int> CountByScenario(ScanResult scan, IReadOnlyList<Violation> violations)
    {
        var text = new ScenarioText(scan);
        var counts = new Dictionary<(string Path, int Line), int>();
        foreach (var v in violations)
        {
            if (text.For(v) is { } scenario)
            {
                Add(v.Path, scenario.Line);
            }

            if (v.RelatedPath is not null && text.Related(v) is { } related)
            {
                Add(v.RelatedPath, related.Line);
            }
        }

        return counts;

        void Add(string path, int line) => counts[(path, line)] = counts.GetValueOrDefault((path, line)) + 1;
    }

    private static TimingGroup Group(IEnumerable<(ScenarioTiming Timing, TimeSpan Total)> scenarios)
    {
        var totals = scenarios.Select(s => s.Total).ToList();
        return new TimingGroup(totals.Count, Median(totals));
    }

    /// <summary>Nearest rank, as for steps per scenario: the smallest value with at least this percentage at or below it.</summary>
    private static double Percentile(TimeSpan[] sorted, int percent) =>
        sorted.Length == 0 ? 0 : Ms(sorted[Math.Max(1, (percent * sorted.Length + 99) / 100) - 1]);

    private static double? Median(IEnumerable<TimeSpan> durations)
    {
        var sorted = durations.Order().ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }

        var middle = sorted.Length / 2;
        return Ms(sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2);
    }

    private static TimeSpan Sum(IEnumerable<TimeSpan> durations) => new(durations.Sum(d => d.Ticks));

    private static double Ms(TimeSpan span) => Statistics.Round2(span.TotalMilliseconds);
}
