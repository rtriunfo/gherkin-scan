using System.Text;
using System.Text.Json;
using GherkinScan.Core;
using GherkinScan.Core.Rules;

namespace GherkinScan.Tests;

/// <summary>
/// Compares rule hits on samples/corpus with samples/ratings.json. If this fails, report the difference
/// and ask; never edit ratings.json to make it pass. Tests may read ratings.json; the CLI and skill never do.
/// </summary>
public class RatingsTests
{
    /// <summary>Rules implemented so far. Widen as milestones add rules.</summary>
    private static readonly string[] ImplementedRules = ["GS001", "GS002", "GS003", "GS004", "GS005"];

    /// <summary>Files whose expectations depend on features not built yet, with the reason. Empty by milestone 3.</summary>
    private static readonly Dictionary<string, string> Deferred = new(StringComparer.Ordinal)
    {
        ["clinic_01.feature"] = "expects GS003 to be suppressed by @scan-ignore:GS003 (suppressions arrive in milestone 3)",
    };

    [Fact]
    public void Rule_hits_per_file_match_ratings()
    {
        var expected = LoadExpected();
        var violations = Analyzer.Analyze(Scanner.Scan(TestPaths.Corpus));
        var actual = violations
            .Where(v => ImplementedRules.Contains(v.Rule))
            .GroupBy(v => (v.Path, v.Rule))
            .ToDictionary(g => g.Key, g => g.Count());

        var differences = new StringBuilder();
        foreach (var (file, rules) in expected.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (Deferred.ContainsKey(file))
            {
                continue;
            }

            foreach (var rule in ImplementedRules)
            {
                var want = rules.GetValueOrDefault(rule);
                var got = actual.GetValueOrDefault((file, rule));
                if (want != got)
                {
                    differences.Append($"{file} {rule}: expected {want}, got {got}\n");
                }
            }
        }

        Assert.True(differences.Length == 0, "Rule hits differ from ratings.json:\n" + differences);
    }

    private static Dictionary<string, Dictionary<string, int>> LoadExpected()
    {
        using var ratings = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.Samples, "ratings.json")));
        return ratings.RootElement.GetProperty("files").EnumerateObject().ToDictionary(
            f => f.Name,
            f => f.Value.GetProperty("expected").EnumerateObject().ToDictionary(r => r.Name, r => r.Value.GetInt32(), StringComparer.Ordinal),
            StringComparer.Ordinal);
    }
}
