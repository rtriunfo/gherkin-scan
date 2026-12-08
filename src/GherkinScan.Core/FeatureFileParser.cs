using System.Text;
using Gherkin;
using Gherkin.Ast;

namespace GherkinScan.Core;

/// <summary>Parses one feature file into the scanner's model, using the official Gherkin parser.</summary>
public static class FeatureFileParser
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static (FeatureFile? File, IReadOnlyList<ParseError> Errors) ParseFile(string root, string relativePath)
    {
        var fullPath = Path.Combine(Path.GetFullPath(root), relativePath.Replace('/', Path.DirectorySeparatorChar));
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, [new ParseError(relativePath, 0, $"Cannot read file: {ex.Message}")]);
        }

        return ParseBytes(relativePath, bytes);
    }

    public static (FeatureFile? File, IReadOnlyList<ParseError> Errors) ParseBytes(string relativePath, byte[] bytes)
    {
        string text;
        try
        {
            var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            text = StrictUtf8.GetString(bytes, start, bytes.Length - start);
        }
        catch (DecoderFallbackException)
        {
            return (null, [new ParseError(relativePath, 0, "File is not valid UTF-8.")]);
        }

        return ParseText(relativePath, text);
    }

    public static (FeatureFile? File, IReadOnlyList<ParseError> Errors) ParseText(string relativePath, string text)
    {
        GherkinDocument document;
        try
        {
            document = new Parser().Parse(new StringReader(text));
        }
        catch (CompositeParserException ex)
        {
            return (null, ex.Errors.Select(e => ToError(relativePath, e)).ToList());
        }
        catch (ParserException ex)
        {
            return (null, [ToError(relativePath, ex)]);
        }

        return (Build(relativePath, document), []);
    }

    private static ParseError ToError(string path, ParserException ex)
    {
        var line = ex.Location?.Line ?? 0;
        var message = ex.Message;

        // The parser prefixes messages with "(line:column): "; the line is reported separately.
        var close = message.StartsWith('(') ? message.IndexOf("): ", StringComparison.Ordinal) : -1;
        if (close > 0)
        {
            message = message[(close + 3)..];
        }

        return new ParseError(path, line, message);
    }

    private static FeatureFile Build(string path, GherkinDocument document)
    {
        var feature = document.Feature;
        if (feature is null)
        {
            return new FeatureFile(path, "en", null, 0, 0, []);
        }

        var scenarios = new List<ScenarioInfo>();
        var featureTags = TagNames(feature.Tags);
        var featureBackground = new List<Step>();
        var ruleCount = 0;
        var outlineKeywords = OutlineKeywords(feature.Language);
        var writtenSteps = 0;

        foreach (var child in feature.Children)
        {
            switch (child)
            {
                case Background background:
                    featureBackground.AddRange(background.Steps);
                    writtenSteps += background.Steps.Count();
                    break;

                case Scenario scenario:
                    writtenSteps += scenario.Steps.Count();
                    scenarios.Add(BuildScenario(scenario, null, featureTags, featureBackground, outlineKeywords, feature.Language));
                    break;

                case Rule rule:
                    ruleCount++;
                    var ruleTags = featureTags.Concat(TagNames(rule.Tags)).ToList();
                    var ruleBackground = new List<Step>(featureBackground);
                    foreach (var ruleChild in rule.Children)
                    {
                        switch (ruleChild)
                        {
                            case Background background:
                                ruleBackground.AddRange(background.Steps);
                                writtenSteps += background.Steps.Count();
                                break;

                            case Scenario scenario:
                                writtenSteps += scenario.Steps.Count();
                                scenarios.Add(BuildScenario(scenario, rule.Name, ruleTags, ruleBackground, outlineKeywords, feature.Language));
                                break;
                        }
                    }

                    break;
            }
        }

        return new FeatureFile(path, feature.Language, feature.Name, ruleCount, writtenSteps, scenarios);
    }

    private static ScenarioInfo BuildScenario(
        Scenario scenario,
        string? ruleName,
        IReadOnlyList<string> inheritedTags,
        IReadOnlyList<Step> background,
        IReadOnlySet<string> outlineKeywords,
        string language)
    {
        var examples = scenario.Examples.ToList();
        // "Scenario Outline" without an Examples block is still an outline; the keyword is localised.
        var isOutline = examples.Count > 0 || outlineKeywords.Contains(scenario.Keyword.Trim());

        var tags = inheritedTags
            .Concat(TagNames(scenario.Tags))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var examplesTags = examples
            .SelectMany(e => TagNames(e.Tags))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // And/But/* inherit from the previous step; the first scenario step continues from the Background.
        var previous = StepKind.Unknown;
        var backgroundSteps = ResolveKinds(background, ref previous);
        var steps = ResolveKinds(scenario.Steps, ref previous);

        var exampleRows = examples.Sum(e => e.TableBody?.Count() ?? 0);

        return new ScenarioInfo(
            scenario.Name,
            scenario.Location.Line,
            isOutline,
            ruleName,
            tags,
            examplesTags,
            backgroundSteps,
            steps,
            exampleRows,
            language);
    }

    private static List<StepInfo> ResolveKinds(IEnumerable<Step> steps, ref StepKind previous)
    {
        var result = new List<StepInfo>();
        foreach (var step in steps)
        {
            var kind = step.KeywordType switch
            {
                StepKeywordType.Context => StepKind.Given,
                StepKeywordType.Action => StepKind.When,
                StepKeywordType.Outcome => StepKind.Then,
                _ => previous,
            };
            previous = kind;

            var docString = step.DocString?.Content;
            IReadOnlyList<IReadOnlyList<string>> table = step.DataTable is { } dt
                ? dt.Rows.Select(r => (IReadOnlyList<string>)r.Cells.Select(c => c.Value).ToList()).ToList()
                : [];

            result.Add(new StepInfo(step.Location.Line, step.Keyword.Trim(), kind, step.Text, docString, table));
        }

        return result;
    }

    private static HashSet<string> OutlineKeywords(string language)
    {
        var dialect = new GherkinDialectProvider().GetDialect(language, null);
        return dialect.ScenarioOutlineKeywords.Select(k => k.Trim()).ToHashSet(StringComparer.Ordinal);
    }

    private static List<string> TagNames(IEnumerable<Tag>? tags) =>
        tags?.Select(t => t.Name).ToList() ?? [];
}
