namespace GherkinScan.Core.Rules;

public static class Analyzer
{
    public static IReadOnlyList<IScenarioRule> ScenarioRules { get; } =
    [
        new MissingThenRule(),
        new MissingWhenRule(),
        new MultipleWhenRule(),
        new StepOrderRule(),
        new TooManyStepsRule(),
    ];

    /// <summary>Runs every rule. Results are ordered by path, line, then rule ID (ordinal).</summary>
    public static IReadOnlyList<Violation> Analyze(ScanResult result, RuleOptions? options = null)
    {
        options ??= RuleOptions.Default;
        var violations = new List<Violation>();

        foreach (var file in result.Files)
        {
            foreach (var scenario in file.Scenarios)
            {
                foreach (var rule in ScenarioRules)
                {
                    if (rule.Check(scenario, options) is { } hit)
                    {
                        violations.Add(new Violation(rule.Id, rule.DefaultSeverity, file.Path, hit.Line, scenario.Name, hit.Message));
                    }
                }
            }
        }

        return violations
            .OrderBy(v => v.Path, StringComparer.Ordinal)
            .ThenBy(v => v.Line)
            .ThenBy(v => v.Rule, StringComparer.Ordinal)
            .ToList();
    }
}
