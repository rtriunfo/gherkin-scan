using GherkinScan.Core;

namespace GherkinScan.Tests;

public class ParserTests
{
    private static FeatureFile Parse(string root, string path)
    {
        var (file, errors) = FeatureFileParser.ParseFile(root, path);
        Assert.Empty(errors);
        return Assert.IsType<FeatureFile>(file);
    }

    [Fact]
    public void And_and_star_inherit_kind_and_the_first_step_continues_from_the_Background()
    {
        var file = Parse(TestPaths.Fixtures, "structure.feature");
        var first = file.Scenarios[0];

        Assert.Equal([StepKind.Given], first.BackgroundSteps.Select(s => s.Kind));
        Assert.Equal(
            [StepKind.Given, StepKind.When, StepKind.When, StepKind.Then, StepKind.Then],
            first.Steps.Select(s => s.Kind));
    }

    [Fact]
    public void Rule_backgrounds_add_to_the_feature_background()
    {
        var file = Parse(TestPaths.Fixtures, "structure.feature");
        var outline = file.Scenarios[1];

        Assert.Equal("A business rule", outline.RuleName);
        Assert.Equal(["a shared starting point", "a rule-level precondition"], outline.BackgroundSteps.Select(s => s.Text));
        Assert.Equal(1, file.RuleCount);
        Assert.Equal(13, file.WrittenSteps);
    }

    [Fact]
    public void Tags_are_inherited_from_feature_and_rule_and_examples_tags_are_kept_separately()
    {
        var file = Parse(TestPaths.Fixtures, "structure.feature");

        Assert.Equal(["@feature-tag"], file.Scenarios[0].Tags);
        Assert.Equal(["@feature-tag", "@rule-tag", "@scenario-tag"], file.Scenarios[1].Tags);
        Assert.Equal(["@examples-tag"], file.Scenarios[1].ExamplesTags);
    }

    [Fact]
    public void Outlines_are_detected_with_or_without_examples()
    {
        var file = Parse(TestPaths.Fixtures, "structure.feature");

        Assert.False(file.Scenarios[0].IsOutline);
        Assert.True(file.Scenarios[1].IsOutline);
        Assert.Equal(2, file.Scenarios[1].ExampleRows);
        Assert.True(file.Scenarios[2].IsOutline);
        Assert.Equal(0, file.Scenarios[2].ExampleRows);
    }

    [Fact]
    public void Non_English_keywords_resolve_to_step_kinds()
    {
        var file = Parse(TestPaths.Edge, "french.feature");

        Assert.Equal("fr", file.Language);
        Assert.Equal([StepKind.Given, StepKind.When, StepKind.Then], file.Scenarios.Single().Steps.Select(s => s.Kind));
    }

    [Fact]
    public void Bank_sample_has_rule_background_and_outline()
    {
        var file = Parse(TestPaths.Corpus, "bank_01.feature");
        var outline = file.Scenarios.Single();

        Assert.Equal(1, file.RuleCount);
        Assert.True(outline.IsOutline);
        Assert.Equal(3, outline.ExampleRows);
        Assert.Equal(3, outline.Steps.Count);
        Assert.Single(outline.BackgroundSteps);
        Assert.Equal(8, outline.Line);
    }

    [Fact]
    public void Parse_error_reports_line_and_message_without_location_prefix()
    {
        var (file, errors) = FeatureFileParser.ParseFile(TestPaths.Edge, "broken.feature");

        Assert.Null(file);
        var error = Assert.Single(errors);
        Assert.Equal("broken.feature", error.Path);
        Assert.Equal(6, error.Line);
        Assert.Equal("inconsistent cell count within the table", error.Message);
    }

    [Fact]
    public void Invalid_UTF8_is_a_parse_error()
    {
        var (file, errors) = FeatureFileParser.ParseFile(TestPaths.Fixtures, "invalid_utf8.feature");

        Assert.Null(file);
        var error = Assert.Single(errors);
        Assert.Equal(0, error.Line);
        Assert.Contains("UTF-8", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_file_parses_with_no_feature()
    {
        var file = Parse(TestPaths.Fixtures, "empty.feature");

        Assert.Null(file.FeatureName);
        Assert.Empty(file.Scenarios);
    }
}
