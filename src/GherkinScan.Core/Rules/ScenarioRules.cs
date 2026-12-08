using System.Globalization;

namespace GherkinScan.Core.Rules;

public sealed record RuleOptions(
    int MaxSteps = 8,
    IReadOnlyList<string>? UiWords = null,
    double DuplicateThreshold = 0.85,
    int MaxDuplicatePairs = DuplicateRule.DefaultMaxPairs)
{
    public static IReadOnlyList<string> DefaultUiWords { get; } =
        ["click", "clicks", "clicked", "clicking", "button", "buttons", "textbox", "dropdown"];

    public static RuleOptions Default { get; } = new();

    public IReadOnlyList<string> EffectiveUiWords => UiWords ?? DefaultUiWords;
}

/// <summary>A rule that looks at one scenario at a time and reports at most one violation for it.</summary>
public interface IScenarioRule
{
    string Id { get; }

    Severity DefaultSeverity { get; }

    string Description { get; }

    string Fix { get; }

    /// <summary>Returns the line and message of the violation, or null when the scenario passes.</summary>
    (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options);
}

internal static class StepQueries
{
    /// <summary>Background steps followed by the scenario's own steps, as GS001 to GS004 require.</summary>
    public static IEnumerable<StepInfo> AllSteps(this ScenarioInfo scenario) =>
        scenario.BackgroundSteps.Concat(scenario.Steps);

    /// <summary>GS006 and GS007 look for English words, so they skip files in other languages.</summary>
    public static bool IsEnglish(this ScenarioInfo scenario) =>
        scenario.Language == "en" || scenario.Language.StartsWith("en-", StringComparison.Ordinal);
}

public sealed class MissingThenRule : IScenarioRule
{
    public string Id => "GS001";

    public Severity DefaultSeverity => Severity.Error;

    public string Description => "Scenario has no Then.";

    public string Fix => "Add a Then step that states the observable business outcome.";

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options) =>
        scenario.AllSteps().Any(s => s.Kind == StepKind.Then)
            ? null
            : (scenario.Line, "Scenario has no Then step, so it checks no outcome.");
}

public sealed class MissingWhenRule : IScenarioRule
{
    public string Id => "GS002";

    public Severity DefaultSeverity => Severity.Error;

    public string Description => "Scenario has no When.";

    public string Fix => "Add a single When step for the action or event under test.";

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options) =>
        scenario.AllSteps().Any(s => s.Kind == StepKind.When)
            ? null
            : (scenario.Line, "Scenario has no When step, so the behaviour under test is unclear.");
}

public sealed class MultipleWhenRule : IScenarioRule
{
    public string Id => "GS003";

    public Severity DefaultSeverity => Severity.Warning;

    public string Description => "More than one When action (including And/But after When).";

    public string Fix => "Keep one action per scenario: move earlier actions into Given as state, or split the scenario.";

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options)
    {
        var whens = scenario.AllSteps().Where(s => s.Kind == StepKind.When).ToList();
        return whens.Count > 1
            ? (whens[1].Line, string.Create(CultureInfo.InvariantCulture, $"Scenario has {whens.Count} When actions; expected one."))
            : null;
    }
}

public sealed class StepOrderRule : IScenarioRule
{
    public string Id => "GS004";

    public Severity DefaultSeverity => Severity.Warning;

    public string Description => "Given or When appears after Then.";

    public string Fix => "Order steps Given, When, Then; split the scenario if it tests several behaviours.";

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options)
    {
        var seenThen = false;
        foreach (var step in scenario.AllSteps())
        {
            if (step.Kind == StepKind.Then)
            {
                seenThen = true;
            }
            else if (seenThen && step.Kind is StepKind.Given or StepKind.When)
            {
                var kind = step.Kind == StepKind.Given ? "Given" : "When";
                return (step.Line, $"{kind} step appears after Then.");
            }
        }

        return null;
    }
}

public sealed class TooManyStepsRule : IScenarioRule
{
    public string Id => "GS005";

    public Severity DefaultSeverity => Severity.Warning;

    public string Description => "More than 8 steps, excluding Background.";

    public string Fix => "Shorten the scenario: hide setup detail behind declarative Given steps or split it.";

    public (int Line, string Message)? Check(ScenarioInfo scenario, RuleOptions options) =>
        scenario.Steps.Count > options.MaxSteps
            ? (scenario.Line, string.Create(
                CultureInfo.InvariantCulture,
                $"Scenario has {scenario.Steps.Count} steps; the limit is {options.MaxSteps}."))
            : null;
}
