using System.Text;

namespace GherkinScan.Tests;

public class CliTests
{
    private static (int Exit, string Out, string Err) Run(params string[] args)
    {
        var stdout = new StringWriter { NewLine = "\n" };
        var stderr = new StringWriter { NewLine = "\n" };
        var exit = GherkinScan.Cli.Cli.Run(args, stdout, stderr);
        return (exit, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public void Clean_scan_exits_0_and_prints_counts_with_LF_only()
    {
        var (exit, output, _) = Run(TestPaths.Corpus);

        Assert.Equal(0, exit);
        Assert.Contains("Scenarios                132", output, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', output);
    }

    [Fact]
    public void Output_is_deterministic()
    {
        Assert.Equal(Run(TestPaths.Corpus).Out, Run(TestPaths.Corpus).Out);
    }

    [Fact]
    public void Parse_error_exits_3_and_still_reports_other_files()
    {
        var (exit, output, _) = Run(TestPaths.Edge);

        Assert.Equal(3, exit);
        Assert.Contains("broken.feature:6  inconsistent cell count within the table", output, StringComparison.Ordinal);
        Assert.Contains("Scenarios                  2", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_folder_exits_2()
    {
        var (exit, _, err) = Run(Path.Combine(TestPaths.Samples, "does-not-exist"));

        Assert.Equal(2, exit);
        Assert.Contains("Folder not found", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Folder_without_feature_files_exits_2()
    {
        using var temp = new TempFolder();
        temp.Write("readme.txt", "nothing here");

        Assert.Equal(2, Run(temp.Path).Exit);
    }

    [Theory]
    [InlineData("--format", "xml")]
    [InlineData("--no-such-option")]
    public void Bad_arguments_exit_2(params string[] extra)
    {
        var (exit, _, err) = Run([TestPaths.Corpus, .. extra]);

        Assert.Equal(2, exit);
        Assert.NotEmpty(err);
    }

    [Fact]
    public void Missing_path_argument_exits_2()
    {
        Assert.Equal(2, Run().Exit);
    }

    [Fact]
    public void Out_writes_UTF8_without_BOM_and_nothing_to_stdout()
    {
        using var temp = new TempFolder();
        var outFile = Path.Combine(temp.Path, "report with space.txt");

        var (exit, output, _) = Run(TestPaths.Corpus, "--out", outFile);

        Assert.Equal(0, exit);
        Assert.Empty(output);
        var bytes = File.ReadAllBytes(outFile);
        Assert.False(bytes.AsSpan().StartsWith((byte[])[0xEF, 0xBB, 0xBF]));
        Assert.Equal(Run(TestPaths.Corpus).Out, Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Help_exits_0()
    {
        var (exit, output, _) = Run("--help");

        Assert.Equal(0, exit);
        Assert.Contains("--format", output, StringComparison.Ordinal);
    }
}
