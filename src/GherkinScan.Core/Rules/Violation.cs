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
    /// Stable ID: <c>T-&lt;rule&gt;-&lt;path hash&gt;-&lt;line&gt;</c>, where the hash is the first 8 hex digits of
    /// SHA-256 of the path. Pair violations (GS008) append <c>-&lt;related path hash&gt;-&lt;related line&gt;</c>
    /// so each pair has its own ID. The same for LF and CRLF files, and across machines.
    /// </summary>
    public string Id { get; } = RelatedPath is null
        ? Inv($"T-{Rule}-{Hash(Path)}-{Line}")
        : Inv($"T-{Rule}-{Hash(Path)}-{Line}-{Hash(RelatedPath)}-{RelatedLine}");

    private static string Inv(FormattableString text) => text.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Hash(string path) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path)).AsSpan(0, 4));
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
