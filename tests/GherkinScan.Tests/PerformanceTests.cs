using System.Diagnostics;
using System.Globalization;
using System.Text;
using GherkinScan.Core;
using GherkinScan.Core.Reporting;
using GherkinScan.Core.Rules;

namespace GherkinScan.Tests;

/// <summary>
/// Spec acceptance: 1,000 feature files scan in under 10 seconds. Files are generated in the OS temp
/// directory, not committed, and vary their wording so later similarity rules are not flooded by exact copies.
/// </summary>
public class PerformanceTests(ITestOutputHelper output)
{
    private static readonly string[] Nouns = ["basket", "order", "invoice", "booking", "parcel", "member", "ticket", "loan", "room", "account"];
    private static readonly string[] Verbs = ["created", "cancelled", "refunded", "approved", "declined", "shipped", "renewed", "moved"];

    [Fact]
    public void Thousand_files_scan_in_under_ten_seconds()
    {
        using var temp = new TempFolder();
        var random = new Random(20261208);
        for (var i = 0; i < 1000; i++)
        {
            temp.Write(string.Create(CultureInfo.InvariantCulture, $"area {i % 20:00}/feature_{i:0000}.feature"), Generate(i, random));
        }

        var clock = Stopwatch.StartNew();
        var scan = Scanner.Scan(temp.Path);
        var analysis = Analyzer.Analyze(scan);
        var json = JsonReport.Render(ReportData.Build(scan, analysis));
        clock.Stop();

        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"1,000 files, {scan.Files.Sum(f => f.Scenarios.Count)} scenarios, {analysis.Violations.Count} violations: {clock.ElapsedMilliseconds} ms"));
        Assert.Empty(scan.ParseErrors);
        Assert.Equal(1000, scan.Files.Count);
        Assert.NotEmpty(json);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Took {clock.Elapsed.TotalSeconds:0.0} s");
    }

    private static string Generate(int index, Random random)
    {
        string Pick(string[] words) => words[random.Next(words.Length)];
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"Feature: Generated feature {index}\n\n");
        sb.Append("  Background:\n    Given the system is available\n\n");

        var scenarios = random.Next(2, 9);
        for (var s = 0; s < scenarios; s++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"  Scenario: {Pick(Nouns)} is {Pick(Verbs)} case {s}\n");
            var givens = random.Next(1, 5);
            for (var g = 0; g < givens; g++)
            {
                sb.Append(CultureInfo.InvariantCulture, $"    {(g == 0 ? "Given" : "And")} a {Pick(Nouns)} with {random.Next(1, 500)} items\n");
            }

            sb.Append(CultureInfo.InvariantCulture, $"    When the {Pick(Nouns)} is {Pick(Verbs)}\n");
            if (random.Next(5) == 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"    And the {Pick(Nouns)} is {Pick(Verbs)}\n");
            }

            sb.Append(CultureInfo.InvariantCulture, $"    Then the {Pick(Nouns)} is {Pick(Verbs)}\n\n");
        }

        return sb.ToString();
    }
}
