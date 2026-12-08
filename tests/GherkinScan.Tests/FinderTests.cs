using GherkinScan.Core;

namespace GherkinScan.Tests;

public class FinderTests
{
    private const string Minimal = "Feature: F\n  Scenario: S\n    Given g\n    When w\n    Then t\n";

    [Fact]
    public void Finds_recursively_skips_build_and_tool_folders_and_sorts_ordinally()
    {
        using var temp = new TempFolder();
        temp.Write("b.feature", Minimal);
        temp.Write("A.feature", Minimal);
        temp.Write("Sub Folder/With Space.feature", Minimal);
        temp.Write("deep/er/x.FEATURE", Minimal);
        temp.Write("bin/Debug/skipped.feature", Minimal);
        temp.Write("obj/skipped.feature", Minimal);
        temp.Write("Bin/skipped.feature", Minimal);
        temp.Write(".git/skipped.feature", Minimal);
        temp.Write("node_modules/pkg/skipped.feature", Minimal);
        temp.Write("notes.txt", "not a feature");

        var found = FeatureFileFinder.Find(temp.Path);

        Assert.Equal(["A.feature", "Sub Folder/With Space.feature", "b.feature", "deep/er/x.FEATURE"], found);
    }

    [Fact]
    public void Does_not_follow_symbolic_links()
    {
        using var temp = new TempFolder();
        using var outside = new TempFolder();
        outside.Write("linked.feature", Minimal);
        temp.Write("real.feature", Minimal);

        try
        {
            Directory.CreateSymbolicLink(Path.Combine(temp.Path, "link"), outside.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not permitted on this machine.");
        }

        Assert.Equal(["real.feature"], FeatureFileFinder.Find(temp.Path));
    }

    [Fact]
    public void Corpus_paths_use_forward_slashes()
    {
        var found = FeatureFileFinder.Find(TestPaths.Samples);

        Assert.All(found, p => Assert.DoesNotContain('\\', p));
        Assert.Contains("corpus/bank_01.feature", found);
        Assert.Contains("edge/crlf_bom.feature", found);
    }
}
