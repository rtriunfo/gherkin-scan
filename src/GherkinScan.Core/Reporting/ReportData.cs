using System.Runtime.InteropServices;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Core.Reporting;

public sealed record FileSummary(string Path, bool Parsed, int Scenarios, int Errors, int Warnings, int Info);

public sealed record RuleCount(string Rule, int Count);

/// <summary>Elapsed milliseconds per phase plus the machine they were measured on, for tracking in CI.</summary>
public sealed record RunTimings(
    double FindMs,
    double ParseMs,
    double RulesMs,
    double TotalMs,
    string Os,
    string Runtime,
    string Architecture,
    int Processors)
{
    public static RunTimings From(ScanResult scan, AnalysisResult analysis, TimeSpan total)
    {
        var timings = scan.Timings ?? ScanTimings.None;
        return new RunTimings(
            Ms(timings.Find),
            Ms(timings.Parse),
            Ms(analysis.Elapsed),
            Ms(total),
            RuntimeInformation.OSDescription,
            RuntimeInformation.FrameworkDescription,
            RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant(),
            Environment.ProcessorCount);
    }

    private static double Ms(TimeSpan span) => Math.Round(span.TotalMilliseconds, 1, MidpointRounding.AwayFromZero);
}

/// <summary>Everything the reports show, computed once so console, JSON and later formats agree.</summary>
public sealed record ReportData(
    Counts Counts,
    StepStats StepsPerScenario,
    IReadOnlyList<TagCount> Tags,
    int UntaggedScenarios,
    double ViolationsPer100Scenarios,
    int ScenariosWithViolations,
    double ScenariosWithViolationsPercent,
    int Suppressions,
    int DuplicatePairsOmitted,
    IReadOnlyList<RuleCount> ByRule,
    int Errors,
    int Warnings,
    int Info,
    IReadOnlyList<EffectiveRule> Rules,
    IReadOnlyList<FileSummary> Files,
    IReadOnlyList<FileSummary> WorstFiles,
    IReadOnlyList<Violation> Violations,
    IReadOnlyList<ParseError> ParseErrors,
    RunTimings? Timings,
    TestRunStats? TestRun = null)
{
    public const int WorstFileCount = 10;

    /// <param name="durationLimitsMs">Limits for the test durations histogram; null means the default.</param>
    public static ReportData Build(
        ScanResult scan,
        AnalysisResult analysis,
        RunTimings? timings = null,
        IReadOnlyList<TestResult>? testResults = null,
        IReadOnlyList<int>? durationLimitsMs = null)
    {
        var counts = Statistics.Count(scan);
        var violations = analysis.Violations;
        var byFile = violations.ToLookup(v => v.Path, StringComparer.Ordinal);

        var files = scan.Files
            .Select(f => Summarise(f.Path, parsed: true, f.Scenarios.Count, byFile[f.Path]))
            .Concat(scan.FailedPaths.Select(p => Summarise(p, parsed: false, 0, [])))
            .OrderBy(f => f.Path, StringComparer.Ordinal)
            .ToList();

        var worst = files
            .Where(f => f.Errors + f.Warnings > 0)
            .OrderByDescending(f => f.Errors)
            .ThenByDescending(f => f.Warnings)
            .ThenBy(f => f.Path, StringComparer.Ordinal)
            .Take(WorstFileCount)
            .ToList();

        var byRule = violations
            .GroupBy(v => v.Rule, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new RuleCount(g.Key, g.Count()))
            .ToList();

        var (tags, untagged) = Statistics.Tags(scan);

        return new ReportData(
            counts,
            Statistics.Steps(scan),
            tags,
            untagged,
            Statistics.Per100(violations.Count, counts.Scenarios),
            analysis.ScenariosWithViolations,
            Statistics.Per100(analysis.ScenariosWithViolations, counts.Scenarios),
            analysis.Suppressions,
            analysis.DuplicatePairsOmitted,
            byRule,
            violations.Count(v => v.Severity == Severity.Error),
            violations.Count(v => v.Severity == Severity.Warning),
            violations.Count(v => v.Severity == Severity.Info),
            analysis.Rules,
            files,
            worst,
            violations,
            scan.ParseErrors,
            timings,
            testResults is null ? null : TestRunStats.Build(scan, violations, testResults, durationLimitsMs));
    }

    private static FileSummary Summarise(string path, bool parsed, int scenarios, IEnumerable<Violation> violations)
    {
        var list = violations.ToList();
        return new FileSummary(
            path,
            parsed,
            scenarios,
            list.Count(v => v.Severity == Severity.Error),
            list.Count(v => v.Severity == Severity.Warning),
            list.Count(v => v.Severity == Severity.Info));
    }
}
