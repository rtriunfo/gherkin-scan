namespace GherkinScan.Core.Rules;

/// <summary>Ordered by importance, so a higher value is more severe.</summary>
public enum Severity
{
    Info,
    Warning,
    Error,
}

public sealed record Violation(
    string Rule,
    Severity Severity,
    string Path,
    int Line,
    string Scenario,
    string Message,
    string? RelatedPath = null,
    int? RelatedLine = null);

public static class SeverityNames
{
    public static string ToName(this Severity severity) => severity switch
    {
        Severity.Error => "error",
        Severity.Warning => "warning",
        _ => "info",
    };
}
