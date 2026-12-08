using System.Text.Json;
using GherkinScan.Core;

namespace GherkinScan.Tests;

/// <summary>Tests may read ratings.json; the CLI and skill never do.</summary>
public class CorpusCountTests
{
    [Fact]
    public void Scenario_count_per_file_matches_ratings()
    {
        using var ratings = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.Samples, "ratings.json")));
        var expected = ratings.RootElement.GetProperty("files").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetProperty("scenarios").GetInt32(), StringComparer.Ordinal);

        var result = Scanner.Scan(TestPaths.Corpus);

        Assert.Empty(result.ParseErrors);
        var actual = result.Files.ToDictionary(f => f.Path, f => f.Scenarios.Count, StringComparer.Ordinal);
        Assert.Equal(expected.OrderBy(p => p.Key, StringComparer.Ordinal), actual.OrderBy(p => p.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void Corpus_totals()
    {
        var counts = Statistics.Count(Scanner.Scan(TestPaths.Corpus));

        Assert.Equal(new Counts(Files: 34, Features: 34, Rules: 1, Scenarios: 132, ScenarioOutlines: 1, ExampleRows: 3, Steps: 512), counts);
    }

    [Fact]
    public void Edge_folder_reports_the_broken_file_and_counts_the_others()
    {
        var result = Scanner.Scan(TestPaths.Edge);

        Assert.Equal(["crlf_bom.feature", "french.feature"], result.Files.Select(f => f.Path));
        Assert.Equal("broken.feature", Assert.Single(result.ParseErrors).Path);
        Assert.Equal(3, result.FilesFound);
    }
}
