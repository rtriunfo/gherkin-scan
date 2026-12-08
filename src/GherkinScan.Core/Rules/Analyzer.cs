using System.Diagnostics;
using GherkinScan.Core.Configuration;

namespace GherkinScan.Core.Rules;

/// <summary>A rule as configured for this run.</summary>
public sealed record EffectiveRule(string Id, Severity DefaultSeverity, Severity? Severity, string Description, string Fix)
{
    public bool IsOff => Severity is null;
}

public sealed record AnalysisResult(
    IReadOnlyList<Violation> Violations,
    int Suppressions,
    IReadOnlyList<EffectiveRule> Rules,
    TimeSpan Elapsed);

public static class Analyzer
{
    public const string SuppressionTagPrefix = "@scan-ignore:";

    public static IReadOnlyList<IScenarioRule> ScenarioRules { get; } =
    [
        new MissingThenRule(),
        new MissingWhenRule(),
        new MultipleWhenRule(),
        new StepOrderRule(),
        new TooManyStepsRule(),
    ];

    public static IReadOnlyList<EffectiveRule> EffectiveRules(ScanConfig config) =>
        ScenarioRules.Select(rule =>
        {
            var settings = config.For(rule.Id);
            Severity? severity = settings.Off ? null : settings.Severity ?? rule.DefaultSeverity;
            return new EffectiveRule(rule.Id, rule.DefaultSeverity, severity, rule.Description, rule.Fix);
        }).ToList();

    /// <summary>
    /// Runs every enabled rule, applies configured severities and <c>@scan-ignore:</c> tags.
    /// Violations are ordered by path, line, then rule ID (ordinal).
    /// </summary>
    public static AnalysisResult Analyze(ScanResult result, ScanConfig? config = null)
    {
        config ??= ScanConfig.Default;
        var clock = Stopwatch.StartNew();
        var rules = EffectiveRules(config);
        var options = config.ToRuleOptions();
        var violations = new List<Violation>();
        var suppressions = 0;

        foreach (var file in result.Files)
        {
            foreach (var scenario in file.Scenarios)
            {
                var suppressed = SuppressedRules(scenario);
                for (var i = 0; i < ScenarioRules.Count; i++)
                {
                    var effective = rules[i];
                    if (effective.Severity is not { } severity || ScenarioRules[i].Check(scenario, options) is not { } hit)
                    {
                        continue;
                    }

                    if (suppressed.Contains(effective.Id))
                    {
                        suppressions++;
                        continue;
                    }

                    violations.Add(new Violation(effective.Id, severity, file.Path, hit.Line, scenario.Name, hit.Message));
                }
            }
        }

        var ordered = violations
            .OrderBy(v => v.Path, StringComparer.Ordinal)
            .ThenBy(v => v.Line)
            .ThenBy(v => v.Rule, StringComparer.Ordinal)
            .ToList();

        return new AnalysisResult(ordered, suppressions, rules, clock.Elapsed);
    }

    /// <summary>
    /// Rule IDs named by <c>@scan-ignore:GS003</c> or <c>@scan-ignore:GS003,GS005</c> on the feature, rule or scenario.
    /// Tags on Examples blocks have no effect.
    /// </summary>
    public static HashSet<string> SuppressedRules(ScenarioInfo scenario)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in scenario.Tags)
        {
            if (tag.StartsWith(SuppressionTagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var id in tag[SuppressionTagPrefix.Length..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }
}
