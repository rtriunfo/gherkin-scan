using System.Text;
using GherkinScan.Core;
using GherkinScan.Core.Reporting;
using GherkinScan.Core.Rules;

namespace GherkinScan.Tests;

public class LineEndingTests
{
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    [Fact]
    public void Edge_sample_really_is_CRLF_with_BOM()
    {
        // Guards against git or an editor normalising the fixture.
        var bytes = File.ReadAllBytes(Path.Combine(TestPaths.Edge, "crlf_bom.feature"));

        Assert.True(bytes.AsSpan().StartsWith(Bom));
        Assert.Contains("\r\n", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void CRLF_with_BOM_parses_the_same_as_LF_without_BOM()
    {
        var original = File.ReadAllBytes(Path.Combine(TestPaths.Edge, "crlf_bom.feature"));
        var lf = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(original[3..]).Replace("\r\n", "\n", StringComparison.Ordinal));

        Assert.Equal(Describe(Parse(lf)), Describe(Parse(original)));
    }

    [Fact]
    public void Whole_corpus_gives_identical_report_after_converting_to_CRLF_with_BOM()
    {
        using var temp = new TempFolder();
        foreach (var path in FeatureFileFinder.Find(TestPaths.Corpus))
        {
            var text = File.ReadAllText(Path.Combine(TestPaths.Corpus, path)).Replace("\n", "\r\n", StringComparison.Ordinal);
            temp.WriteBytes(path, [.. Bom, .. Encoding.UTF8.GetBytes(text)]);
        }

        Assert.Equal(Report(TestPaths.Corpus), Report(temp.Path));
    }

    // Every format: counts, violations, lines, violation IDs and rebuilt scenario text.
    private static string Report(string root)
    {
        var scan = Scanner.Scan(root);
        var data = ReportData.Build(scan, Analyzer.Analyze(scan));
        return ConsoleReport.Render(data, maxListed: 0) + JsonReport.Render(data) + MarkdownReport.Render(data) + TasksReport.Render(data, scan) + HtmlReport.Render(data, scan);
    }

    private static FeatureFile Parse(byte[] bytes)
    {
        var (file, errors) = FeatureFileParser.ParseBytes("x.feature", bytes);
        Assert.Empty(errors);
        return file!;
    }

    // Records holding lists compare by reference, so compare a flattened description.
    private static string Describe(FeatureFile file) =>
        string.Join('\n', file.Scenarios.SelectMany(s =>
            new[] { $"{s.Line} {s.Name} {s.IsOutline} {string.Join(',', s.Tags)}" }
                .Concat(s.BackgroundSteps.Concat(s.Steps).Select(st => $"  {st.Line} {st.Kind} {st.Keyword} {st.Text} {st.DocString}"))));
}
