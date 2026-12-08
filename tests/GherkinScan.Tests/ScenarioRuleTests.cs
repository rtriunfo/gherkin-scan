using GherkinScan.Core;
using GherkinScan.Core.Configuration;
using GherkinScan.Core.Rules;

namespace GherkinScan.Tests;

public class ScenarioRuleTests
{
    private static readonly string RulesFolder = Path.Combine(TestPaths.Fixtures, "rules");

    private static IReadOnlyList<Violation> Analyze(string fixture, ScanConfig? config = null)
    {
        var (file, errors) = FeatureFileParser.ParseFile(RulesFolder, fixture);
        Assert.Empty(errors);
        return Analyzer.Analyze(new ScanResult([file!], []), config).Violations;
    }

    private static int[] Lines(string fixture, string rule, ScanConfig? config = null) =>
        Analyze(fixture, config).Where(v => v.Rule == rule).Select(v => v.Line).ToArray();

    private static ScanConfig MaxSteps(int max) =>
        ScanConfig.Parse($$"""{ "rules": { "GS005": { "maxSteps": {{max}} } } }""");

    [Theory]
    [InlineData("GS001", "GS001_fail.feature", new[] { 3 })]
    [InlineData("GS001", "GS001_pass.feature", new int[0])]
    [InlineData("GS002", "GS002_fail.feature", new[] { 3 })]
    [InlineData("GS002", "GS002_pass.feature", new int[0])]
    [InlineData("GS003", "GS003_fail.feature", new[] { 6, 13, 19 })]
    [InlineData("GS003", "GS003_background_fail.feature", new[] { 8 })]
    [InlineData("GS003", "GS003_pass.feature", new int[0])]
    [InlineData("GS004", "GS004_fail.feature", new[] { 7, 14 })]
    [InlineData("GS004", "GS004_pass.feature", new int[0])]
    [InlineData("GS005", "GS005_fail.feature", new[] { 3 })]
    [InlineData("GS005", "GS005_pass.feature", new int[0])]
    [InlineData("GS001", "rule_outline_fail.feature", new[] { 8 })]
    [InlineData("GS003", "non_english_fail.feature", new[] { 7 })]
    [InlineData("GS001", "non_english_fail.feature", new[] { 10 })]
    public void Rule_reports_expected_lines(string rule, string fixture, int[] expectedLines)
    {
        Assert.Equal(expectedLines, Lines(fixture, rule));
    }

    [Fact]
    public void Pass_fixtures_for_GS003_to_GS005_are_completely_clean()
    {
        foreach (var fixture in new[] { "GS003_pass.feature", "GS004_pass.feature", "GS005_pass.feature" })
        {
            Assert.Empty(Analyze(fixture));
        }
    }

    [Fact]
    public void Violation_carries_rule_severity_path_scenario_and_message()
    {
        var violation = Assert.Single(Analyze("GS003_fail.feature"), v => v.Line == 19);

        Assert.Equal(new Violation("GS003", Severity.Warning, "GS003_fail.feature", 19, "Three actions are one violation", "Scenario has 3 When actions; expected one."), violation);
    }

    [Fact]
    public void GS005_limit_is_configurable()
    {
        Assert.Equal([8], Lines("GS005_pass.feature", "GS005", MaxSteps(7)));
        Assert.Empty(Lines("GS005_fail.feature", "GS005", MaxSteps(9)));
    }

    [Fact]
    public void Each_scenario_rule_reports_at_most_once_per_scenario()
    {
        // GS008 compares pairs, so one scenario can own several GS008 violations.
        var corpus = Scanner.Scan(TestPaths.Corpus);
        var violations = Analyzer.Analyze(corpus).Violations.Where(v => v.Rule != "GS008");

        Assert.All(
            violations.GroupBy(v => (v.Path, v.Scenario, v.Rule)),
            g => Assert.Single(g));
    }

    [Fact]
    public void Default_severities_match_the_spec()
    {
        Assert.Equal(
            ["GS001 Error", "GS002 Error", "GS003 Warning", "GS004 Warning", "GS005 Warning", "GS006 Warning", "GS007 Warning", "GS008 Info"],
            Analyzer.EffectiveRules(ScanConfig.Default).Select(r => $"{r.Id} {r.DefaultSeverity}"));
    }
}
