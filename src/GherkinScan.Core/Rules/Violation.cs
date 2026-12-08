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
    int? RelatedLine = null)
{
    /// <summary>
    /// Stable ID: <c>T-&lt;rule&gt;-&lt;first 8 hex of SHA-256 of path&gt;-&lt;line&gt;</c>.
    /// The same for LF and CRLF files, and across machines.
    /// </summary>
    public string Id { get; } = MakeId(Rule, Path, Line);

    private static string MakeId(string rule, string path, int line)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path));
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"T-{rule}-{Convert.ToHexStringLower(hash.AsSpan(0, 4))}-{line}");
    }
}

public static class SeverityNames
{
    public static string ToName(this Severity severity) => severity switch
    {
        Severity.Error => "error",
        Severity.Warning => "warning",
        _ => "info",
    };
}
