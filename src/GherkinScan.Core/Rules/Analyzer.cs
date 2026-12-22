using System.Diagnostics;
using GherkinScan.Core.Configuration;

namespace GherkinScan.Core.Rules;

/// <summary>A rule as configured for this run.</summary>
public sealed record EffectiveRule(string Id, Severity DefaultSeverity, Severity? Severity, string Description, string Fix)
{
    public bool IsOff => Severity is null;
}

/// <param name="DuplicatePairsOmitted">GS008 pairs found beyond the configured maxPairs and not reported.</param>
/// <param name="ScenariosWithViolations">
/// Scenarios with at least one reported violation. A GS008 pair counts for both of its scenarios.
/// </param>
public sealed record AnalysisResult(
    IReadOnlyList<Violation> Violations,
    int Suppressions,
    IReadOnlyList<EffectiveRule> Rules,
    TimeSpan Elapsed,
    int DuplicatePairsOmitted = 0,
    int ScenariosWithViolations = 0);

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
        new UiLanguageRule(),
        new VagueOutcomeRule(),
    ];

    public static IReadOnlyList<EffectiveRule> EffectiveRules(ScanConfig config)
    {
        var descriptors = ScenarioRules
            .Select(r => (r.Id, r.DefaultSeverity, r.Description, r.Fix))
            .Append((DuplicateRule.Id, DuplicateRule.DefaultSeverity, DuplicateRule.Description, DuplicateRule.Fix));

        return descriptors.Select(rule =>
        {
            var settings = config.For(rule.Id);
            Severity? severity = settings.Off ? null : settings.Severity ?? rule.DefaultSeverity;
            return new EffectiveRule(rule.Id, rule.DefaultSeverity, severity, rule.Description, rule.Fix);
        }).ToList();
    }

    /// <summary>
    /// Runs every enabled rule, applies configured severities and <c>@scan-ignore:</c> tags.
    /// Violations are ordered by path, line, rule ID, then related path and line (ordinal).
    /// </summary>
    public static AnalysisResult Analyze(ScanResult result, ScanConfig? config = null)
    {
        config ??= ScanConfig.Default;
        var clock = Stopwatch.StartNew();
        var rules = EffectiveRules(config);
        var bySeverity = rules.ToDictionary(r => r.Id, r => r.Severity, StringComparer.Ordinal);
        var options = config.ToRuleOptions();
        var violations = new List<Violation>();
        var suppressions = 0;

        // Scenarios are identified by path and scenario line, since a violation's line may be a step's line.
        var flagged = new HashSet<(string Path, int Line)>();

        foreach (var file in result.Files)
        {
            foreach (var scenario in file.Scenarios)
            {
                var suppressed = SuppressedRules(scenario);
                foreach (var rule in ScenarioRules)
                {
                    if (bySeverity[rule.Id] is not { } severity || rule.Check(scenario, options) is not { } hit)
                    {
                        continue;
                    }

                    if (suppressed.Contains(rule.Id))
                    {
                        suppressions++;
                        continue;
                    }

                    violations.Add(new Violation(rule.Id, severity, file.Path, hit.Line, scenario.Name, hit.Message));
                    flagged.Add((file.Path, scenario.Line));
                }
            }
        }

        var omitted = 0;
        if (bySeverity[DuplicateRule.Id] is { } duplicateSeverity)
        {
            var all = result.Files.SelectMany(f => f.Scenarios.Select(s => new ScenarioRef(f.Path, s))).ToList();
            var duplicates = DuplicateRule.Find(
                all,
                options.DuplicateThreshold,
                options.MaxDuplicatePairs,
                s => SuppressedRules(s.Scenario).Contains(DuplicateRule.Id));
            suppressions += duplicates.Suppressed;
            omitted = duplicates.Omitted;

            foreach (var pair in duplicates.Pairs)
            {
                violations.Add(new Violation(
                    DuplicateRule.Id,
                    duplicateSeverity,
                    pair.First.Path,
                    pair.First.Scenario.Line,
                    pair.First.Scenario.Name,
                    DuplicateRule.Message(pair),
                    pair.Second.Path,
                    pair.Second.Scenario.Line));
                flagged.Add((pair.First.Path, pair.First.Scenario.Line));
                flagged.Add((pair.Second.Path, pair.Second.Scenario.Line));
            }
        }

        var ordered = violations
            .OrderBy(v => v.Path, StringComparer.Ordinal)
            .ThenBy(v => v.Line)
            .ThenBy(v => v.Rule, StringComparer.Ordinal)
            .ThenBy(v => v.RelatedPath, StringComparer.Ordinal)
            .ThenBy(v => v.RelatedLine)
            .ToList();

        return new AnalysisResult(ordered, suppressions, rules, clock.Elapsed, omitted, flagged.Count);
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
