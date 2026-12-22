using System.Globalization;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Core.Reporting;

/// <summary>Wording for the test run section, shared so that console, markdown and HTML read the same.</summary>
public static class TestRunText
{
    public const string DurationNote =
        "Total time is the sum of the tests' durations, not elapsed time. Each outline row is one test, and skipped tests are left out.";

    public const string ComparisonNote = "This compares the two groups; it does not show that violations slow tests down.";

    /// <summary>"65 ms" below a second, "1.56 s" from there.</summary>
    public static string Duration(double ms) => ms < 1000
        ? Math.Round(ms, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " ms"
        : Statistics.Round2(ms / 1000).ToString("0.00", CultureInfo.InvariantCulture) + " s";

    public static string Results(TestRunStats t) =>
        Inv($"{t.Results} results: {t.Matched} matched to scenarios, {t.Unmatched} unmatched, {t.Ambiguous} ambiguous.");

    public static string Scenarios(TestRunStats t, int all) =>
        Inv($"{t.ScenariosRun} of {all} scenarios run: {t.Passed} passed, {t.Failed} failed. {t.Skipped} skipped, {t.WithoutResult} without a result.");

    public static string Durations(TestRunStats t) =>
        $"total {Duration(t.TotalMs)}, mean {Duration(t.MeanMs)}, min {Duration(t.MinMs)}, median {Duration(t.MedianMs)}, "
        + $"P90 {Duration(t.P90Ms)}, P95 {Duration(t.P95Ms)}, P99 {Duration(t.P99Ms)}, max {Duration(t.MaxMs)}";

    public static string Comparison(TestRunStats t) =>
        $"Median scenario with violations {Group(t.WithViolations)}, without {Group(t.WithoutViolations)}.";

    public static string Outcome(TestOutcome outcome) => outcome switch
    {
        TestOutcome.Passed => "passed",
        TestOutcome.Failed => "failed",
        _ => "skipped",
    };

    private static string Group(TimingGroup group) =>
        Inv($"{(group.MedianMs is { } ms ? Duration(ms) : "n/a")} ({group.Scenarios} {(group.Scenarios == 1 ? "scenario" : "scenarios")})");

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
