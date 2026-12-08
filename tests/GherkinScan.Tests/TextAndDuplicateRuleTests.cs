using GherkinScan.Core;
using GherkinScan.Core.Configuration;
using GherkinScan.Core.Rules;

namespace GherkinScan.Tests;

public class TextRuleTests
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

    [Theory]
    [InlineData("GS006", "GS006_fail.feature", new[] { 5, 10, 15, 19, 27, 34 })]
    [InlineData("GS006", "GS006_pass.feature", new int[0])]
    [InlineData("GS007", "GS007_fail.feature", new[] { 6, 12, 17 })]
    [InlineData("GS007", "GS007_pass.feature", new int[0])]
    [InlineData("GS006", "GS006_GS007_non_english_pass.feature", new int[0])]
    [InlineData("GS007", "GS006_GS007_non_english_pass.feature", new int[0])]
    [InlineData("GS008", "GS008_fail.feature", new[] { 3, 3, 8 })]
    [InlineData("GS008", "GS008_pass.feature", new int[0])]
    public void Rule_reports_expected_lines(string rule, string fixture, int[] expectedLines)
    {
        Assert.Equal(expectedLines, Lines(fixture, rule));
    }

    [Fact]
    public void GS006_messages_name_what_was_found()
    {
        var messages = Analyze("GS006_fail.feature").Where(v => v.Rule == "GS006").Select(v => v.Message).ToList();

        Assert.Equal(
        [
            "UI implementation detail in step: \"clicks\".",
            "UI implementation detail in step: \"#checkout-form\".",
            "UI implementation detail in step: \"//form[@id=\".",
            "UI implementation detail in step: \"dropdown\".",
            "UI implementation detail in step: \"button\".",
            "UI implementation detail in step: \"CLICKED\".",
        ], messages);
    }

    [Fact]
    public void GS006_words_replace_and_extra_words_extend_the_defaults()
    {
        var replaced = ScanConfig.Parse("""{ "rules": { "GS006": { "words": ["basket"] } } }""");
        var extended = ScanConfig.Parse("""{ "rules": { "GS006": { "extraWords": ["basket"] } } }""");

        // With "words", "clicks" is no longer listed, but selectors are still detected.
        Assert.Equal([4, 9, 14, 19, 26], Lines("GS006_fail.feature", "GS006", replaced));
        Assert.Equal([4, 9, 14, 19, 26, 34], Lines("GS006_fail.feature", "GS006", extended));
    }

    [Fact]
    public void GS008_pair_points_at_the_other_scenario_and_has_its_own_ID()
    {
        var pairs = Analyze("GS008_fail.feature").Where(v => v.Rule == "GS008").ToList();

        Assert.Equal([(3, 8), (3, 13), (8, 13)], pairs.Select(p => (p.Line, p.RelatedLine!.Value)));
        Assert.All(pairs, p => Assert.Equal("GS008_fail.feature", p.RelatedPath));
        Assert.Equal(3, pairs.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public void GS008_threshold_is_configurable()
    {
        var strict = ScanConfig.Parse("""{ "rules": { "GS008": { "threshold": 1 } } }""");
        var loose = ScanConfig.Parse("""{ "rules": { "GS008": { "threshold": 0.2 } } }""");

        Assert.Equal(3, Lines("GS008_fail.feature", "GS008", strict).Length);
        Assert.Single(Lines("GS008_pass.feature", "GS008", loose)); // They share "the basket is checked out".
    }

    [Fact]
    public void GS008_max_pairs_keeps_the_first_pairs_in_order_and_counts_the_rest()
    {
        var (file, _) = FeatureFileParser.ParseFile(RulesFolder, "GS008_fail.feature");
        var config = ScanConfig.Parse("""{ "rules": { "GS008": { "maxPairs": 2 } } }""");

        var analysis = Analyzer.Analyze(new ScanResult([file!], []), config);

        Assert.Equal([(3, 8), (3, 13)], analysis.Violations.Where(v => v.Rule == "GS008").Select(v => (v.Line, v.RelatedLine!.Value)));
        Assert.Equal(1, analysis.DuplicatePairsOmitted);
    }

    [Fact]
    public void GS008_cap_keeps_memory_bounded_for_large_identical_clusters()
    {
        // 600 identical scenarios form 179,700 pairs; only the first 1,000 are kept.
        var steps = new List<StepInfo> { new(2, "Given", StepKind.Given, "x", null, []), new(3, "When", StepKind.When, "y", null, []) };
        var scenarios = Enumerable.Range(0, 600)
            .Select(i => new ScenarioRef($"f{i:000}.feature", new ScenarioInfo("S", 1, false, null, [], [], [], steps, 0)))
            .ToList();

        var result = DuplicateRule.Find(scenarios, 0.85, 1000, _ => false);

        Assert.Equal(1000, result.Pairs.Count);
        Assert.Equal(179_700 - 1000, result.Omitted);
        Assert.Equal(("f000.feature", "f001.feature"), (result.Pairs[0].First.Path, result.Pairs[0].Second.Path));
        // In (path, line) order: f000's 599 pairs, then f001's first 401 (f001 with f002 to f402).
        Assert.Equal(599, result.Pairs.Count(p => p.First.Path == "f000.feature"));
        Assert.Equal(("f001.feature", "f402.feature"), (result.Pairs[^1].First.Path, result.Pairs[^1].Second.Path));
        Assert.Equal("f001.feature", Assert.Single(DuplicateRule.Find(scenarios, 0.85, 1, _ => false).Pairs).Second.Path);
    }

    [Fact]
    public void GS008_is_suppressed_when_either_scenario_is_tagged()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", """
            Feature: A
              Scenario: One
                Given x
                When y
                Then z
            """);
        temp.Write("b.feature", """
            Feature: B
              @scan-ignore:GS008
              Scenario: Two
                Given x
                When y
                Then z
            """);

        var analysis = Analyzer.Analyze(Scanner.Scan(temp.Path));

        Assert.DoesNotContain(analysis.Violations, v => v.Rule == "GS008");
        Assert.Equal(1, analysis.Suppressions);
    }
}

public class DuplicateRuleTests
{
    [Theory]
    [InlineData("Sam pays \"10\" pounds", "sam pays <value> pounds")]
    [InlineData("a basket with 3 items", "a basket with <value> items")]
    [InlineData("the total is 1,234.50 now", "the total is <value> now")]
    [InlineData("a <count> of 'things'", "a <value> of <value>")]
    [InlineData("  Spaces   are\tcollapsed ", "spaces are collapsed")]
    public void Normalise(string text, string expected)
    {
        Assert.Equal(expected, DuplicateRule.Normalise(text));
    }

    /// <summary>The prefix filter must find exactly the pairs that comparing every pair finds.</summary>
    [Theory]
    [InlineData(0.85)]
    [InlineData(0.6)]
    [InlineData(0.34)]
    [InlineData(1.0)]
    public void Prefix_filtering_matches_brute_force(double threshold)
    {
        var random = new Random(42);
        var vocabulary = Enumerable.Range(0, 40).Select(i => $"step {(char)('a' + (i % 26))}{i / 26}").ToArray();
        var scenarios = new List<ScenarioRef>();
        for (var i = 0; i < 400; i++)
        {
            // A skewed vocabulary gives many overlapping and identical sets.
            var steps = Enumerable.Range(0, random.Next(0, 7))
                .Select(_ => vocabulary[(int)Math.Floor(Math.Pow(random.NextDouble(), 2) * vocabulary.Length)])
                .Select((text, n) => new StepInfo(n + 2, "Given", StepKind.Given, text, null, []))
                .ToList();
            var scenario = new ScenarioInfo($"S{i}", 1 + (i % 7) * 10, false, null, [], [], [], steps, 0);
            scenarios.Add(new ScenarioRef($"f{i / 7:000}.feature", scenario));
        }

        var fast = DuplicateRule.FindPairs(scenarios, threshold)
            .Select(p => (p.First.Path, p.First.Scenario.Line, p.Second.Path, p.Second.Scenario.Line))
            .ToList();

        var brute = new List<(string, int, string, int)>();
        for (var i = 0; i < scenarios.Count; i++)
        {
            for (var j = i + 1; j < scenarios.Count; j++)
            {
                var a = scenarios[i].Scenario.Steps.Select(s => DuplicateRule.Normalise(s.Text)).ToHashSet();
                var b = scenarios[j].Scenario.Steps.Select(s => DuplicateRule.Normalise(s.Text)).ToHashSet();
                if (a.Count == 0 || b.Count == 0)
                {
                    continue;
                }

                var shared = a.Intersect(b).Count();
                if ((double)shared / (a.Count + b.Count - shared) >= threshold - 1e-12)
                {
                    brute.Add((scenarios[i].Path, scenarios[i].Scenario.Line, scenarios[j].Path, scenarios[j].Scenario.Line));
                }
            }
        }

        Assert.NotEmpty(brute);
        Assert.Equal(brute.Order().ToList(), fast.Order().ToList());
    }
}
