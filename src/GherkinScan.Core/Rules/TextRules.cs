using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace GherkinScan.Core.Rules;

/// <summary>Whole-word, case-insensitive matching of a word list. Phrases such as "as expected" match as a unit.</summary>
internal static class WordMatcher
{
    private static readonly ConcurrentDictionary<string, Regex> Cache = new(StringComparer.Ordinal);

    public static string? FirstMatch(string text, IReadOnlyList<string> words)
    {
        var match = For(words).Match(text);
        return match.Success ? match.Value : null;
    }

    private static Regex For(IReadOnlyList<string> words)
    {
        var key = string.Join('\u0001', words);
        return Cache.GetOrAdd(key, _ =>
        {
            // Longest first, so "clicking" wins over "click" when both are listed.
            var alternatives = words
                .OrderByDescending(w => w.Length)
                .ThenBy(w => w, StringComparer.Ordinal)
                .Select(w => Regex.Escape(w.Trim()).Replace("\\ ", "\\s+", StringComparison.Ordinal));
            return new Regex(
                $@"(?<![\p{{L}}\p{{N}}_])(?:{string.Join('|', alternatives)})(?![\p{{L}}\p{{N}}_])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        });
    }
}

public sealed partial class UiLanguageRule : IScenarioRule
{
    public string Id => "GS006";

    public Severity DefaultSeverity => Severity.Warning;

    public string Description => "UI implementation language (click, button, textbox, dropdown, CSS/XPath selectors).";

    public string Fix => "Describe what the user achieves in business terms, not how they operate the screen.";

    /// <summary>A quoted CSS selector (starting # or .) or XPath (starting / or //).</summary>
    [GeneratedRegex("""["'](?<selector>(?:[#.][A-Za-z_][^"']*|//?[A-Za-z@*][^"']*))["']""", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedSelector();

    /// <summary>A table cell that is itself a selector.</summary>
    [GeneratedRegex("""^(?:[#.][A-Za-z_][\w-]*|//?[A-Za-z@*].*)$""", RegexOptions.CultureInvariant)]
    private static partial Regex SelectorCell();

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options)
    {
        if (!scenario.IsEnglish())
        {
            return null;
        }

        foreach (var step in scenario.Steps)
        {
            if (Find(step, options.EffectiveUiWords) is { } found)
            {
                return (step.Line, $"UI implementation detail in step: \"{found}\".");
            }
        }

        return null;
    }

    private static string? Find(StepInfo step, IReadOnlyList<string> words)
    {
        foreach (var text in new[] { step.Text, step.DocString }.OfType<string>())
        {
            if (WordMatcher.FirstMatch(text, words) is { } word)
            {
                return word;
            }

            if (QuotedSelector().Match(text) is { Success: true } selector)
            {
                return selector.Groups["selector"].Value;
            }
        }

        foreach (var cell in step.Table.SelectMany(row => row))
        {
            if (WordMatcher.FirstMatch(cell, words) is { } word)
            {
                return word;
            }

            if (SelectorCell().IsMatch(cell.Trim()))
            {
                return cell.Trim();
            }
        }

        return null;
    }
}

public sealed class VagueOutcomeRule : IScenarioRule
{
    public static IReadOnlyList<string> VagueWords { get; } = ["works", "correctly", "as expected", "successfully"];

    public string Id => "GS007";

    public Severity DefaultSeverity => Severity.Warning;

    public string Description => "Vague outcome in Then (\"works\", \"correctly\", \"as expected\", \"successfully\").";

    public string Fix => "State the specific, observable result: what value, message or state proves it worked.";

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options)
    {
        if (!scenario.IsEnglish())
        {
            return null;
        }

        foreach (var step in scenario.Steps.Where(s => s.Kind == StepKind.Then))
        {
            if (WordMatcher.FirstMatch(step.Text, VagueWords) is { } found)
            {
                return (step.Line, $"Vague outcome in Then: \"{found}\".");
            }
        }

        return null;
    }
}
