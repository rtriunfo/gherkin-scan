using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GherkinScan.Tests;

public partial class JsonReportTests
{
    private static readonly string SnapshotPath =
        Path.Combine(TestPaths.RepoRoot, "tests", "GherkinScan.Tests", "Snapshots", "corpus.json");

    private static string Json(params string[] extra) =>
        CliRunner.Run([TestPaths.Corpus, "--format", "json", .. extra]).Out;

    [GeneratedRegex("\"toolVersion\": \"[^\"]*\"")]
    private static partial Regex ToolVersion();

    private static string NormaliseVersion(string json) => ToolVersion().Replace(json, "\"toolVersion\": \"*\"");

    /// <summary>
    /// Snapshot of the corpus report. To accept an intended change, run the tests with UPDATE_SNAPSHOTS=1
    /// and review the diff of Snapshots/corpus.json before committing.
    /// </summary>
    [Fact]
    public void Corpus_report_matches_snapshot()
    {
        var actual = NormaliseVersion(Json());

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SnapshotPath)!);
            File.WriteAllText(SnapshotPath, actual, new UTF8Encoding(false));
        }

        Assert.True(File.Exists(SnapshotPath), "Snapshot missing; run with UPDATE_SNAPSHOTS=1 to create it.");
        Assert.Equal(File.ReadAllText(SnapshotPath), actual);
    }

    [Fact]
    public void Output_is_byte_identical_between_runs_and_LF_only()
    {
        var first = Json();

        Assert.Equal(first, Json());
        Assert.DoesNotContain('\r', first);
        Assert.EndsWith("}\n", first, StringComparison.Ordinal);
    }

    [Fact]
    public void Summary_and_lists_have_the_expected_shape()
    {
        using var doc = JsonDocument.Parse(Json());
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        var summary = root.GetProperty("summary");
        Assert.Equal(34, summary.GetProperty("files").GetInt32());
        Assert.Equal(132, summary.GetProperty("scenarios").GetInt32());
        Assert.Equal(72, summary.GetProperty("violations").GetInt32());
        Assert.Equal(54.55, summary.GetProperty("violationsPer100Scenarios").GetDouble()); // 72 / 132 * 100
        Assert.Equal(1, summary.GetProperty("suppressions").GetInt32());

        Assert.Equal(34, root.GetProperty("files").GetArrayLength());
        Assert.Equal(10, root.GetProperty("worstFiles").GetArrayLength());
        Assert.Equal(5, root.GetProperty("rules").GetArrayLength());
        Assert.False(root.TryGetProperty("timings", out _));

        foreach (var v in root.GetProperty("violations").EnumerateArray())
        {
            var path = v.GetProperty("path").GetString()!;
            Assert.DoesNotContain('\\', path);
            Assert.Matches("^T-GS00[1-5]-[0-9a-f]{8}-[0-9]+$", v.GetProperty("id").GetString()!);
            Assert.Equal(JsonValueKind.Null, v.GetProperty("relatedPath").ValueKind);
        }
    }

    [Fact]
    public void Worst_files_are_ranked_by_errors_then_warnings_then_path()
    {
        using var doc = JsonDocument.Parse(Json());
        var worst = doc.RootElement.GetProperty("worstFiles").EnumerateArray()
            .Select(f => (Errors: f.GetProperty("errors").GetInt32(), Warnings: f.GetProperty("warnings").GetInt32(), Path: f.GetProperty("path").GetString()!))
            .ToList();

        var sorted = worst
            .OrderByDescending(f => f.Errors)
            .ThenByDescending(f => f.Warnings)
            .ThenBy(f => f.Path, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(sorted, worst);
        Assert.All(worst, f => Assert.True(f.Errors + f.Warnings > 0));
    }

    [Fact]
    public void Files_list_includes_clean_files_and_unparsed_files()
    {
        using var corpus = JsonDocument.Parse(Json());
        var clean = corpus.RootElement.GetProperty("files").EnumerateArray()
            .Where(f => f.GetProperty("errors").GetInt32() + f.GetProperty("warnings").GetInt32() + f.GetProperty("info").GetInt32() == 0)
            .Select(f => f.GetProperty("path").GetString())
            .ToList();
        Assert.Contains("bank_01.feature", clean);
        Assert.Contains("clinic_01.feature", clean);

        using var edge = JsonDocument.Parse(CliRunner.Run(TestPaths.Edge, "--format", "json").Out);
        var broken = edge.RootElement.GetProperty("files").EnumerateArray().Single(f => f.GetProperty("path").GetString() == "broken.feature");
        Assert.False(broken.GetProperty("parsed").GetBoolean());
        Assert.Equal(6, edge.RootElement.GetProperty("parseErrors")[0].GetProperty("line").GetInt32());
    }

    [Fact]
    public void Timings_are_opt_in_and_are_the_only_part_that_varies()
    {
        var withTimings = Json("--timings");
        using var doc = JsonDocument.Parse(withTimings);
        var timings = doc.RootElement.GetProperty("timings");

        Assert.True(timings.GetProperty("totalMs").GetDouble() > 0);
        Assert.True(timings.GetProperty("parseMs").GetDouble() >= 0);
        Assert.True(timings.GetProperty("processors").GetInt32() > 0);
        Assert.False(string.IsNullOrEmpty(timings.GetProperty("runtime").GetString()));

        // Removing the timings block gives exactly the deterministic output.
        var start = withTimings.IndexOf(",\n  \"timings\"", StringComparison.Ordinal);
        var withoutTimings = withTimings[..start] + "\n}\n";
        Assert.Equal(Json(), withoutTimings);
    }

    [Fact]
    public void Console_timings_are_opt_in()
    {
        Assert.DoesNotContain("Timings (ms)", CliRunner.Run(TestPaths.Corpus).Out, StringComparison.Ordinal);
        Assert.Contains("Timings (ms)", CliRunner.Run(TestPaths.Corpus, "--timings").Out, StringComparison.Ordinal);
    }
}
