namespace GherkinScan.Core;

/// <summary>Keyword type after <c>And</c>, <c>But</c> and <c>*</c> have inherited from the previous step.</summary>
public enum StepKind
{
    Unknown,
    Given,
    When,
    Then,
}

public sealed record StepInfo(
    int Line,
    string Keyword,
    StepKind Kind,
    string Text,
    string? DocString,
    IReadOnlyList<IReadOnlyList<string>> Table);

public sealed record ScenarioInfo(
    string Name,
    int Line,
    bool IsOutline,
    string? RuleName,
    IReadOnlyList<string> Tags,
    IReadOnlyList<StepInfo> BackgroundSteps,
    IReadOnlyList<StepInfo> Steps,
    int ExampleRows);

/// <summary>A successfully parsed feature file. <see cref="Path"/> is relative to the scan root, with forward slashes.</summary>
public sealed record FeatureFile(
    string Path,
    string Language,
    string? FeatureName,
    int RuleCount,
    int WrittenSteps,
    IReadOnlyList<ScenarioInfo> Scenarios);

/// <summary>Line is 0 when the problem applies to the whole file (for example, invalid UTF-8).</summary>
public sealed record ParseError(string Path, int Line, string Message);

public sealed record ScanResult(
    IReadOnlyList<FeatureFile> Files,
    IReadOnlyList<ParseError> ParseErrors)
{
    public int FilesFound => Files.Count + ParseErrors.Select(e => e.Path).Distinct(StringComparer.Ordinal).Count();
}
