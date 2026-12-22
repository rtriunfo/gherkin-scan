using System.Text;
using System.Text.Json;
using GherkinScan.Core;
using GherkinScan.Core.Reporting;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;
using TestResult = GherkinScan.Core.TestRun.TestResult;

namespace GherkinScan.Tests;

/// <summary>
/// The fixtures are real TRX files from samples/reqnroll-demo, run once per test framework, with output, paths,
/// machine names and dates removed.
/// </summary>
public class TestRunTests
{
    private static readonly string Demo = Path.Combine(TestPaths.Samples, "reqnroll-demo");

    private static string Trx(string name) => Path.Combine(TestPaths.Fixtures, "trx", $"reqnroll-demo.{name}.trx");

    private static string Output(string format, string trx = "mstest") =>
        CliRunner.Run(Demo, "--format", format, "--trx", Trx(trx)).Out;

    private static TestRunStats Stats(string root, params TestResult[] results)
    {
        var scan = Scanner.Scan(root);
        return ReportData.Build(scan, Analyzer.Analyze(scan), testResults: results).TestRun!;
    }

    private static TestResult Result(string className, string method, int ms, TestOutcome outcome = TestOutcome.Passed, string display = "") =>
        new("", className, method, display, outcome, TimeSpan.FromMilliseconds(ms));

    private static IReadOnlyList<TestResult> Read(string body) => TrxReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(
        "<TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\">" + body + "</TestRun>")));

    [Theory]
    [InlineData("mstest")]
    [InlineData("mstest-vstest")]
    [InlineData("nunit")]
    [InlineData("xunit")]
    public void Every_demo_result_matches_and_slow_scenarios_rank_as_designed(string framework)
    {
        var run = Stats(Demo, [.. TrxReader.ReadFiles([Trx(framework)])]);

        Assert.Equal((34, 34, 0, 0), (run.Results, run.Matched, run.Unmatched, run.Ambiguous));
        Assert.Equal((28, 26, 2, 2, 0), (run.ScenariosRun, run.Passed, run.Failed, run.Skipped, run.WithoutResult));
        Assert.Equal((14, 14), (run.WithViolations.Scenarios, run.WithoutViolations.Scenarios));
        Assert.Equal(
            ["Paying by card", "Registering a new customer", "Booking a delivery slot", "Surcharge by payment method"],
            run.SlowestScenarios.Take(4).Select(s => s.Scenario));
        Assert.Equal(TestRunStats.SlowestCount, run.SlowestScenarios.Count);
        Assert.Equal(6, run.SlowestFiles.Count);

        var outline = run.SlowestScenarios[3];
        Assert.Equal(2, outline.Runs);
        Assert.InRange(outline.TotalMs, 500, 600);
        Assert.InRange(outline.SlowestRunMs, 300, 400);
    }

    [Fact]
    public void Durations_are_per_test_groups_are_per_scenario_and_skipped_ones_are_left_out()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", """
            Feature: Loans
              Scenario: One
                Given a
                When b
                Then c
              Scenario Outline: Two
                Given d <x>
                When e
                Then f
                Examples:
                  | x |
                  | 1 |
                  | 2 |
              Scenario: Three
                Given g
                When h
                Then it works
              Scenario: Four
                Given i
                When j
                Then k
              Scenario: Five
                Given l
                When m
                Then n
            """);

        var run = Stats(
            temp.Path,
            Result("X.LoansFeature", "One", 100),
            Result("X.LoansFeature", "Two(\"1\")", 150),
            Result("X.LoansFeature", "Two(\"2\")", 50, TestOutcome.Failed),
            Result("X.LoansFeature", "Three", 600),
            Result("X.LoansFeature", "Four", 5, TestOutcome.Skipped),
            Result("X.CalculatorTests", "Adds", 9000));

        Assert.Equal((6, 5, 1), (run.Results, run.Matched, run.Unmatched));
        Assert.Equal((3, 2, 1, 1, 1), (run.ScenariosRun, run.Passed, run.Failed, run.Skipped, run.WithoutResult));
        Assert.Equal((4, 900.0, 225.0, 50.0, 125.0, 600.0), (run.TestsRun, run.TotalMs, run.MeanMs, run.MinMs, run.MedianMs, run.MaxMs));
        Assert.Equal([1, 2, 1, 0], run.Histogram.Take(4).Select(b => b.Count)); // 50; 100 and 150; 600
        Assert.Equal(new TimingGroup(1, 600), run.WithViolations);
        Assert.Equal(new TimingGroup(2, 150), run.WithoutViolations);
        Assert.Equal(new FileTiming("a.feature", 3, 1, 900), Assert.Single(run.SlowestFiles));
    }

    [Fact]
    public void Percentiles_use_the_nearest_rank()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", "Feature: T\n  Scenario Outline: S\n    Given <n>\n    Examples:\n      | n |\n      | 1 |\n");

        var run = Stats(temp.Path, [.. Enumerable.Range(1, 200).Select(ms => Result("X.TFeature", $"S({ms})", ms))]);

        Assert.Equal((200, 1), (run.TestsRun, run.ScenariosRun));
        Assert.Equal((1.0, 100.5, 180.0, 190.0, 198.0, 200.0), (run.MinMs, run.MedianMs, run.P90Ms, run.P95Ms, run.P99Ms, run.MaxMs));
    }

    [Fact]
    public void Histogram_buckets_include_their_lower_limit_and_leave_out_skipped_scenarios()
    {
        int[] times = [0, 99, 100, 499, 500, 1000, 2000, 5000, 10000, 29999, 30000, 60000, 120000, 299999, 300000];
        using var temp = new TempFolder();
        temp.Write("a.feature", "Feature: T\n" + string.Concat(times.Append(1).Select((_, i) => $"  Scenario: S{i}\n    Given a\n")));

        var run = Stats(
            temp.Path,
            [.. times.Select((ms, i) => Result("X.TFeature", $"S{i}", ms)), Result("X.TFeature", $"S{times.Length}", 1, TestOutcome.Skipped)]);

        Assert.Equal([2, 2, 1, 1, 1, 1, 2, 1, 1, 2, 1], run.Histogram.Select(b => b.Count));
        Assert.Equal(run.TestsRun, run.Histogram.Sum(b => b.Count));
        Assert.Equal(
            ["0-0.1s", "0.1-0.5s", "0.5-1s", "1-2s", "2-5s", "5-10s", "10-30s", "30-60s", "1-2min", "2-5min", "5min+"],
            run.Histogram.Select(b => b.Label));
    }

    [Fact]
    public void Console_has_the_histogram_with_aligned_counts_and_ASCII_fallback()
    {
        var output = CliRunner.Run(Demo, "--no-unicode", "--trx", Trx("mstest")).Out;

        Assert.Contains(
            "  Bucket      Count\n  0-0.1s         21  ##############################\n  0.1-0.5s        8  ###########\n",
            output,
            StringComparison.Ordinal);
        Assert.Contains("\n  5min+           0\n", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Histogram_ranges_can_be_set_in_the_config()
    {
        using var temp = new TempFolder();
        var config = temp.Write("c.json", """{ "testRun": { "durationLimitsMs": [100, 1000, 1500, 90000, 100000] } }""");

        var html = CliRunner.Run(Demo, "--format", "html", "--trx", Trx("mstest"), "--config", config).Out;
        using var json = JsonDocument.Parse(CliRunner.Run(Demo, "--format", "json", "--trx", Trx("mstest"), "--config", config).Out);
        var histogram = json.RootElement.GetProperty("testRun").GetProperty("durationMs").GetProperty("histogram")
            .EnumerateObject().Select(b => $"{b.Name}: {b.Value.GetInt32()}");

        Assert.Equal(["0-0.1s: 21", "0.1-1s: 8", "1-1.5s: 1", "1.5-90s: 2", "90-100s: 0", "100s+: 0"], histogram);
        Assert.Contains("<title>1.5-90s: 2 tests</title>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Html_charts_have_a_duration_histogram_only_when_scenarios_ran()
    {
        const string Chart = "aria-label=\"Tests by duration\"";

        Assert.Contains(Chart, Output("html"), StringComparison.Ordinal);
        Assert.DoesNotContain(Chart, CliRunner.Run(Demo, "--format", "html").Out, StringComparison.Ordinal);
        Assert.DoesNotContain(Chart, CliRunner.Run(TestPaths.Corpus, "--format", "html", "--trx", Trx("mstest")).Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Repeated_titles_are_settled_by_folder_or_reported_as_ambiguous()
    {
        const string Feature = "Feature: Orders\n  Scenario: Empty order\n    Given a\n    When b\n    Then c\n";
        using var temp = new TempFolder();
        temp.Write("Shop.Specs/Web/a.feature", Feature);
        temp.Write("Shop.Specs/Api/b.feature", Feature);

        var run = Stats(
            temp.Path,
            Result("Shop.Specs.Web.OrdersFeature", "EmptyOrder", 10),
            Result("Other.OrdersFeature", "EmptyOrder", 20));

        Assert.Equal((1, 0, 1), (run.Matched, run.Unmatched, run.Ambiguous));
        Assert.Equal("Shop.Specs/Web/a.feature", Assert.Single(run.SlowestScenarios).Path);
    }

    [Theory]
    [InlineData("Signed-out customer", "Signed_OutCustomer")]
    [InlineData("3 items, 50% off", "_3Items50Off")]
    [InlineData("Café Überprüfung 日本 Ψ", "CafeUberprufung日本Ψ")]
    [InlineData("Žluťoučký kůň 日本語 Привет don't", "ZlutouckyKun日本語ПриветDont")]
    [InlineData("Æble ēst", "AEbleĒst")]
    public void Titles_and_generated_names_give_the_same_key(string title, string identifier)
    {
        Assert.Equal(ScenarioMatcher.Key(title), ScenarioMatcher.Key(identifier));
    }

    [Fact]
    public void Display_name_is_used_when_there_is_no_method_name()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", "Feature: Pay\n  Scenario: Refund (partial)\n    Given a\n    When b\n    Then c\n");

        Assert.Equal(1, Stats(temp.Path, Result("X.PayFeature", "", 10, display: "Refund (partial)")).Matched);
    }

    [Fact]
    public void Reader_keeps_inner_results_instead_of_their_parent_and_allows_control_characters()
    {
        var results = Read("""
            <Results>
              <UnitTestResult executionId="p" testId="t" testName="Rows" outcome="Failed" duration="00:00:03">
                <Output><StdOut>&#x1B;[31mred</StdOut></Output>
                <InnerResults>
                  <UnitTestResult executionId="a" testId="t" testName="Rows (1)" outcome="Passed" duration="00:00:01" />
                  <UnitTestResult executionId="b" testId="t" testName="Rows (2)" outcome="Timeout" duration="00:00:02"></UnitTestResult>
                </InnerResults>
              </UnitTestResult>
              <UnitTestResult executionId="c" testId="t" testName="Rows (3)" outcome="Inconclusive" />
            </Results>
            <TestDefinitions><UnitTest id="T"><TestMethod className="N.RowsFeature" name="Rows" /></UnitTest></TestDefinitions>
            """);

        Assert.Equal(["a", "b", "c"], results.Select(r => r.ExecutionId));
        Assert.Equal([TestOutcome.Passed, TestOutcome.Failed, TestOutcome.Skipped], results.Select(r => r.Outcome));
        Assert.All(results, r => Assert.Equal(("N.RowsFeature", "Rows"), (r.ClassName, r.MethodName)));
    }

    [Fact]
    public void Several_files_are_combined_and_the_same_file_twice_counts_once()
    {
        Assert.Equal(68, TrxReader.ReadFiles([Trx("mstest"), Trx("nunit")]).Count);
        Assert.Equal(34, TrxReader.ReadFiles([Trx("mstest"), Trx("mstest")]).Count);

        var twice = CliRunner.Run(Demo, "--trx", Trx("mstest"), "--trx", Trx("mstest"));
        Assert.Equal(0, twice.Exit);
        Assert.Contains("34 results: 34 matched", twice.Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not xml")]
    [InlineData("")]
    [InlineData("<html></html>")]
    [InlineData("<TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\"><Results>")]
    [InlineData("<!DOCTYPE TestRun [<!ENTITY x \"y\">]><TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\" />")]
    [InlineData("<TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\"><UnitTestResult duration=\"soon\" /></TestRun>")]
    public void Invalid_file_exits_2(string content)
    {
        using var temp = new TempFolder();
        var file = temp.Write("bad.trx", content);

        var (exit, output, err) = CliRunner.Run(Demo, "--trx", file);

        Assert.Equal(2, exit);
        Assert.Empty(output);
        Assert.Contains("Cannot read TRX file", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_file_or_folder_exits_2()
    {
        Assert.Equal(2, CliRunner.Run(Demo, "--trx", Path.Combine(Demo, "nope.trx")).Exit);
        Assert.Equal(2, CliRunner.Run(Demo, "--trx", Demo).Exit);
    }

    [Theory]
    [InlineData("console", "Test run\n")]
    [InlineData("markdown", "## Test run\n")]
    [InlineData("html", "id=\"test-run\"")]
    [InlineData("json", "\"testRun\": {")]
    public void Section_appears_only_with_trx_and_is_deterministic(string format, string marker)
    {
        var with = Output(format);

        Assert.Contains(marker, with, StringComparison.Ordinal);
        Assert.Equal(with, Output(format));
        Assert.DoesNotContain('\r', with);
        Assert.DoesNotContain(marker, CliRunner.Run(Demo, "--format", format).Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Tasks_format_is_unchanged_by_trx()
    {
        Assert.Equal(CliRunner.Run(Demo, "--format", "tasks").Out, Output("tasks"));
    }

    [Fact]
    public void Json_block_has_the_expected_shape()
    {
        using var doc = JsonDocument.Parse(Output("json"));
        var run = doc.RootElement.GetProperty("testRun");

        Assert.Equal(34, run.GetProperty("results").GetProperty("matched").GetInt32());
        Assert.Equal(28, run.GetProperty("scenarios").GetProperty("run").GetInt32());
        Assert.True(run.GetProperty("durationMs").GetProperty("total").GetDouble() > 7000);
        Assert.Equal(14, run.GetProperty("withViolations").GetProperty("scenarios").GetInt32());
        var slowest = run.GetProperty("slowestScenarios")[0];
        Assert.Equal("Features/Checkout.feature", slowest.GetProperty("path").GetString());
        Assert.Equal("passed", slowest.GetProperty("outcome").GetString());
        Assert.Equal(6, run.GetProperty("slowestFiles").GetArrayLength());
    }

    [Theory]
    [InlineData("console")]
    [InlineData("markdown")]
    [InlineData("html")]
    [InlineData("json")]
    public void Results_that_match_nothing_are_reported_not_fatal(string format)
    {
        var (exit, output, _) = CliRunner.Run(TestPaths.Corpus, "--format", format, "--trx", Trx("mstest"));

        Assert.Equal(0, exit);
        Assert.Contains(format == "json" ? "\"unmatched\": 34" : "34 unmatched", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Html_escapes_scenario_names_in_the_test_run()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", "Feature: Pay\n  Scenario: <img src=x> now\n    Given a\n    When b\n    Then c\n");
        var trx = temp.Write("r.trx", """
            <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
              <Results><UnitTestResult testId="1" testName="&lt;img src=x&gt; now" outcome="Passed" duration="00:00:01" /></Results>
              <TestDefinitions><UnitTest id="1"><TestMethod className="N.PayFeature" name="ImgSrcXNow" /></UnitTest></TestDefinitions>
            </TestRun>
            """);

        var html = CliRunner.Run(temp.Path, "--format", "html", "--trx", trx).Out;

        Assert.Contains("<td>&lt;img src=x&gt; now</td>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "0 ms")]
    [InlineData(74.5, "75 ms")]
    [InlineData(1564.45, "1.56 s")]
    public void Durations_read_as_ms_or_seconds(double ms, string expected)
    {
        Assert.Equal(expected, TestRunText.Duration(ms));
    }
}
