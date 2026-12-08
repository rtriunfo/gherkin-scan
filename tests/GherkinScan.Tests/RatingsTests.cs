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
    private static readonly string[] ImplementedRules = ["GS001", "GS002", "GS003", "GS004", "GS005", "GS006", "GS007", "GS008"];


    [Fact]
    public void Rule_hits_per_file_match_ratings()
    {
        var expected = LoadExpected();
        var violations = Analyzer.Analyze(Scanner.Scan(TestPaths.Corpus)).Violations;
        var actual = violations
            .Where(v => ImplementedRules.Contains(v.Rule))
            .GroupBy(v => (v.Path, v.Rule))
            .ToDictionary(g => g.Key, g => g.Count());

        var differences = new StringBuilder();
        foreach (var (file, rules) in expected.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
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
        Assert.NotEmpty(actual);
    }

    [Fact]
    public void Duplicate_pairs_match_ratings_exactly()
    {
        using var ratings = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.Samples, "ratings.json")));
        var expected = ratings.RootElement.GetProperty("duplicatePairs").EnumerateArray()
            .Select(p => $"{p.GetProperty("file").GetString()} | {p.GetProperty("scenario").GetString()} -> " +
                         $"{p.GetProperty("relatedFile").GetString()} | {p.GetProperty("relatedScenario").GetString()}")
            .Order(StringComparer.Ordinal)
            .ToList();

        var scan = Scanner.Scan(TestPaths.Corpus);
        var names = scan.Files
            .SelectMany(f => f.Scenarios.Select(s => (Key: (f.Path, s.Line), s.Name)))
            .ToDictionary(x => x.Key, x => x.Name);
        var actual = Analyzer.Analyze(scan).Violations
            .Where(v => v.Rule == "GS008")
            .Select(v => $"{v.Path} | {v.Scenario} -> {v.RelatedPath} | {names[(v.RelatedPath!, v.RelatedLine!.Value)]}")
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(expected, actual);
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
