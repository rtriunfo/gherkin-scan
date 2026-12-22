using GherkinScan.Core;
using GherkinScan.Core.Configuration;
using GherkinScan.Core.Rules;

namespace GherkinScan.Tests;

public class ConfigTests
{
    [Fact]
    public void Spec_example_config_loads()
    {
        var config = ScanConfig.Parse("""
            {
              "exclude": ["**/Legacy/**"],
              "rules": {
                "GS005": { "severity": "warning", "maxSteps": 8 },
                "GS006": { "words": ["click", "button", "textbox", "dropdown"] },
                "GS007": { "severity": "off" },
                "GS008": { "threshold": 0.85 }
              }
            }
            """);

        Assert.Equal(8, config.For("GS005").MaxSteps);
        Assert.True(config.For("GS007").Off);
        Assert.Equal(0.85, config.For("GS008").Threshold);
        Assert.Equal(["click", "button", "textbox", "dropdown"], config.For("GS006").Words!);
        Assert.True(config.IsExcluded("Legacy/old.feature"));
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed()
    {
        var config = ScanConfig.Parse("""
            {
              // Long scenarios are fine in this suite.
              "rules": { "GS005": { "maxSteps": 12, }, },
            }
            """);

        Assert.Equal(12, config.ToRuleOptions().MaxSteps);
    }

    [Theory]
    [InlineData("""{ "exlude": [] }""", "Unknown config key \"exlude\"")]
    [InlineData("""{ "rules": { "GS999": {} } }""", "Unknown rule \"GS999\"")]
    [InlineData("""{ "rules": { "GS003": { "maxSteps": 3 } } }""", "Unknown setting \"maxSteps\" for GS003")]
    [InlineData("""{ "rules": { "GS001": { "severity": "fatal" } } }""", "must be \"error\", \"warning\", \"info\" or \"off\"")]
    [InlineData("""{ "rules": { "GS005": { "maxSteps": 0 } } }""", "at least 1")]
    [InlineData("""{ "rules": { "GS005": { "maxSteps": "8" } } }""", "at least 1")]
    [InlineData("""{ "rules": { "GS008": { "threshold": 1.5 } } }""", "at most 1")]
    [InlineData("""{ "rules": { "GS008": { "maxPairs": 0 } } }""", "at least 1")]
    [InlineData("""{ "testRun": { "limits": [1] } }""", "Unknown setting \"limits\" for testRun")]
    [InlineData("""{ "testRun": { "durationLimitsMs": 100 } }""", "testRun.durationLimitsMs must be a JSON array")]
    [InlineData("""{ "testRun": { "durationLimitsMs": [] } }""", "must have 1 to 20 values")]
    [InlineData("""{ "testRun": { "durationLimitsMs": [1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21] } }""", "must have 1 to 20 values")]
    [InlineData("""{ "testRun": { "durationLimitsMs": [0, 100] } }""", "at least 1")]
    [InlineData("""{ "testRun": { "durationLimitsMs": [0.5] } }""", "at least 1")]
    [InlineData("""{ "testRun": { "durationLimitsMs": [200, 100] } }""", "ascending order")]
    [InlineData("""{ "testRun": { "durationLimitsMs": [100, 100] } }""", "ascending order")]
    [InlineData("""{ "exclude": "Legacy" }""", "exclude must be a JSON array")]
    [InlineData("""{ "exclude": [""] }""", "non-empty strings")]
    [InlineData("""[]""", "config must be a JSON object")]
    [InlineData("""{ "rules": """, "not valid JSON")]
    public void Invalid_config_is_rejected_with_a_clear_message(string json, string expected)
    {
        var ex = Assert.Throws<ConfigException>(() => ScanConfig.Parse(json));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("**/Legacy/**", "Legacy/a.feature", true)]
    [InlineData("**/Legacy/**", "x/y/Legacy/z/a.feature", true)]
    [InlineData("**/Legacy/**", "legacy/a.feature", false)]
    [InlineData("**/Legacy/**", "LegacyOld/a.feature", false)]
    [InlineData("Legacy/*.feature", "Legacy/a.feature", true)]
    [InlineData("Legacy/*.feature", "Legacy/sub/a.feature", false)]
    [InlineData("**/*_wip.feature", "a/b/c_wip.feature", true)]
    [InlineData("**/*_wip.feature", "c_wip.feature", true)]
    [InlineData("a?.feature", "ab.feature", true)]
    [InlineData("a?.feature", "a/.feature", false)]
    [InlineData("Sub Folder/**", "Sub Folder/x.feature", true)]
    [InlineData("v1.0/**", "v1x0/a.feature", false)]
    public void Glob_matching(string pattern, string path, bool expected)
    {
        Assert.Equal(expected, new Glob(pattern).IsMatch(path));
    }

    [Fact]
    public void Excluded_files_are_not_scanned_or_counted()
    {
        var config = ScanConfig.Parse("""{ "exclude": ["cinema_*.feature", "**/gym_01.feature"] }""");

        var result = Scanner.Scan(TestPaths.Corpus, config);

        Assert.DoesNotContain(result.Files, f => f.Path.StartsWith("cinema_", StringComparison.Ordinal) || f.Path == "gym_01.feature");
        Assert.Equal(34 - 6, result.FilesFound);
    }

    [Fact]
    public void Severity_override_and_off()
    {
        var config = ScanConfig.Parse("""{ "rules": { "GS003": { "severity": "error" }, "GS004": { "severity": "off" } } }""");

        var analysis = Analyzer.Analyze(Scanner.Scan(TestPaths.Corpus), config);

        Assert.All(analysis.Violations.Where(v => v.Rule == "GS003"), v => Assert.Equal(Severity.Error, v.Severity));
        Assert.DoesNotContain(analysis.Violations, v => v.Rule == "GS004");
        Assert.True(analysis.Rules.Single(r => r.Id == "GS004").IsOff);
        Assert.Equal(1, analysis.Suppressions); // Turning a rule off is not a suppression; clinic_01's tag still is.
    }
}

public class SuppressionTests
{
    private static AnalysisResult Analyze()
    {
        var folder = Path.Combine(TestPaths.Fixtures, "suppression");
        var (file, errors) = FeatureFileParser.ParseFile(folder, "suppression.feature");
        Assert.Empty(errors);
        return Analyzer.Analyze(new ScanResult([file!], []));
    }

    [Fact]
    public void Feature_rule_scenario_and_multi_rule_tags_suppress_and_are_counted()
    {
        var analysis = Analyze();

        // GS001 (feature tag), GS003 + GS005 (one tag), GS004 (lower-case ID), GS003 (rule tag).
        Assert.Equal(5, analysis.Suppressions);
    }

    [Fact]
    public void Examples_tags_do_not_suppress()
    {
        var violation = Assert.Single(Analyze().Violations);

        Assert.Equal("GS003", violation.Rule);
        Assert.Equal("Examples tags have no effect", violation.Scenario);
    }

    [Fact]
    public void Clinic_sample_suppresses_its_GS003()
    {
        var analysis = Analyzer.Analyze(Scanner.Scan(TestPaths.Corpus));

        Assert.DoesNotContain(analysis.Violations, v => v.Path == "clinic_01.feature");
        Assert.Equal(1, analysis.Suppressions);
    }
}
