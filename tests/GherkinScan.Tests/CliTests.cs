using System.Text;

namespace GherkinScan.Tests;

internal static class CliRunner
{
    public static (int Exit, string Out, string Err) Run(params string[] args)
    {
        var stdout = new StringWriter { NewLine = "\n" };
        var stderr = new StringWriter { NewLine = "\n" };
        var exit = GherkinScan.Cli.Cli.Run(args, stdout, stderr);
        return (exit, stdout.ToString(), stderr.ToString());
    }

    public static string FixtureFile(string relative) =>
        File.ReadAllText(Path.Combine(TestPaths.Fixtures, relative.Replace('/', Path.DirectorySeparatorChar)));
}

public class CliTests
{
    private static (int Exit, string Out, string Err) Run(params string[] args) => CliRunner.Run(args);

    [Fact]
    public void Console_report_has_counts_and_uses_LF_only()
    {
        var (exit, output, _) = Run(TestPaths.Corpus);

        Assert.Equal(0, exit);
        Assert.Contains("Scenarios                132", output, StringComparison.Ordinal);
        Assert.Contains("Suppressed                 1", output, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', output);
    }

    [Fact]
    public void Console_output_is_deterministic()
    {
        Assert.Equal(Run(TestPaths.Corpus).Out, Run(TestPaths.Corpus).Out);
    }

    [Fact]
    public void Console_lists_at_most_max_listed_violations()
    {
        var output = Run(TestPaths.Corpus, "--max-listed", "5").Out;
        var listed = output.Split('\n').Count(l => l.StartsWith("  ", StringComparison.Ordinal) && l.Contains(".feature:", StringComparison.Ordinal));

        Assert.Equal(5, listed);
        Assert.Contains("... 183 more not shown", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Console_lists_everything_with_max_listed_0()
    {
        Assert.DoesNotContain("more not shown", Run(TestPaths.Corpus, "--max-listed", "0").Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Out_writes_UTF8_without_BOM_and_nothing_to_stdout()
    {
        using var temp = new TempFolder();
        var outFile = Path.Combine(temp.Path, "report with space.json");

        var (exit, output, _) = Run(TestPaths.Corpus, "--format", "json", "--out", outFile);

        Assert.Equal(0, exit);
        Assert.Empty(output);
        var bytes = File.ReadAllBytes(outFile);
        Assert.False(bytes.AsSpan().StartsWith((byte[])[0xEF, 0xBB, 0xBF]));
        Assert.Equal(Run(TestPaths.Corpus, "--format", "json").Out, Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Out_temp_writes_into_the_OS_temp_directory_and_prints_the_path()
    {
        var (exit, output, _) = Run(TestPaths.Corpus, "--format", "tasks", "--out-temp");

        var path = output.TrimEnd('\n');
        Assert.Equal(0, exit);
        Assert.Single(output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(path), StringComparison.Ordinal);
        Assert.EndsWith(".tasks.md", path, StringComparison.Ordinal);
        Assert.Equal(Run(TestPaths.Corpus, "--format", "tasks").Out, File.ReadAllText(path));
        Assert.Equal(path, Run(TestPaths.Corpus, "--format", "tasks", "--out-temp").Out.TrimEnd('\n'));
    }

    [Fact]
    public void Out_and_out_temp_together_exit_2()
    {
        Assert.Equal(2, Run(TestPaths.Corpus, "--out", "x.json", "--out-temp").Exit);
    }

    [Fact]
    public void Scanning_writes_nothing_into_the_target_folder()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", CliRunner.FixtureFile("rules/GS003_fail.feature"));
        var before = Directory.GetFileSystemEntries(temp.Path, "*", SearchOption.AllDirectories);

        Run(temp.Path, "--format", "json", "--timings");
        Run(temp.Path, "--format", "tasks", "--out-temp");

        Assert.Equal(before, Directory.GetFileSystemEntries(temp.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void List_rules_shows_effective_severity_and_fix()
    {
        using var temp = new TempFolder();
        var config = temp.Write("cfg.json", """{ "rules": { "GS003": { "severity": "off" } } }""");

        var (exit, output, _) = Run("--list-rules", "--config", config);

        Assert.Equal(0, exit);
        Assert.Contains("GS001  error    Scenario has no Then.", output, StringComparison.Ordinal);
        Assert.Contains("GS003  off      ", output, StringComparison.Ordinal);
        Assert.Contains("Fix: ", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_exits_0()
    {
        var (exit, output, _) = Run("--help");

        Assert.Equal(0, exit);
        Assert.Contains("--fail-on", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Config_is_found_in_the_scanned_folder()
    {
        using var temp = new TempFolder();
        temp.Write("a.feature", CliRunner.FixtureFile("rules/GS003_fail.feature"));
        temp.Write("gherkinscan.json", """{ "rules": { "GS003": { "severity": "off" } } }""");

        var output = Run(temp.Path, "--format", "json").Out;

        Assert.Contains("\"rule\": \"GS004\"", output, StringComparison.Ordinal);
        Assert.DoesNotContain("\"rule\": \"GS003\"", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Config_can_live_outside_the_scanned_folder()
    {
        using var target = new TempFolder();
        using var elsewhere = new TempFolder();
        target.Write("a.feature", CliRunner.FixtureFile("rules/GS003_fail.feature"));
        var config = elsewhere.Write("my config.json", """{ "rules": { "GS003": { "severity": "off" } } }""");

        var output = Run(target.Path, "--format", "json", "--config", config).Out;

        Assert.DoesNotContain("\"rule\": \"GS003\"", output, StringComparison.Ordinal);
    }
}

public class ExitCodeTests
{
    private static int Exit(params string[] args) => CliRunner.Run(args).Exit;

    private static TempFolder FolderWith(params string[] fixtures)
    {
        var temp = new TempFolder();
        foreach (var fixture in fixtures)
        {
            temp.Write(Path.GetFileName(fixture), CliRunner.FixtureFile(fixture));
        }

        return temp;
    }

    [Fact]
    public void Exit_0_when_threshold_is_none()
    {
        Assert.Equal(0, Exit(TestPaths.Corpus));
    }

    [Theory]
    [InlineData("error")]
    [InlineData("warning")]
    [InlineData("info")]
    public void Exit_1_when_violations_reach_the_threshold(string failOn)
    {
        Assert.Equal(1, Exit(TestPaths.Corpus, "--fail-on", failOn));
    }

    [Fact]
    public void Exit_0_when_violations_are_below_the_threshold()
    {
        using var temp = FolderWith("rules/GS003_fail.feature");

        Assert.Equal(0, Exit(temp.Path, "--fail-on", "error"));
        Assert.Equal(1, Exit(temp.Path, "--fail-on", "warning"));
    }

    [Fact]
    public void Info_threshold_counts_info_violations()
    {
        using var temp = FolderWith("rules/GS003_fail.feature");
        // GS003_fail also has a When after Then (GS004); turn that off so only GS003 remains, as info.
        temp.Write("gherkinscan.json", """{ "rules": { "GS003": { "severity": "info" }, "GS004": { "severity": "off" } } }""");

        Assert.Equal(0, Exit(temp.Path, "--fail-on", "warning"));
        Assert.Equal(1, Exit(temp.Path, "--fail-on", "info"));
    }

    [Fact]
    public void Suppressed_violations_do_not_breach()
    {
        using var temp = FolderWith("suppression/suppression.feature");
        temp.Write("gherkinscan.json", """{ "rules": { "GS003": { "severity": "off" } } }""");

        Assert.Equal(0, Exit(temp.Path, "--fail-on", "info"));
    }

    [Fact]
    public void Exit_2_for_missing_folder()
    {
        Assert.Equal(2, Exit(Path.Combine(TestPaths.Samples, "does-not-exist")));
    }

    [Fact]
    public void Exit_2_for_missing_path_argument()
    {
        Assert.Equal(2, Exit());
    }

    [Theory]
    [InlineData("--format", "xml")]
    [InlineData("--fail-on", "fatal")]
    [InlineData("--max-listed", "-1")]
    [InlineData("--no-such-option")]
    public void Exit_2_for_bad_arguments(params string[] extra)
    {
        var (exit, _, err) = CliRunner.Run([TestPaths.Corpus, .. extra]);

        Assert.Equal(2, exit);
        Assert.NotEmpty(err);
    }

    [Fact]
    public void Exit_2_for_no_feature_files()
    {
        using var temp = new TempFolder();
        temp.Write("readme.txt", "nothing here");

        Assert.Equal(2, Exit(temp.Path));
    }

    [Fact]
    public void Exit_2_when_config_excludes_every_file()
    {
        using var temp = FolderWith("rules/GS003_fail.feature");
        temp.Write("gherkinscan.json", """{ "exclude": ["**/*.feature"] }""");

        var (exit, _, err) = CliRunner.Run(temp.Path);

        Assert.Equal(2, exit);
        Assert.Contains("after config exclusions", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Exit_2_for_bad_config()
    {
        using var temp = FolderWith("rules/GS003_fail.feature");
        temp.Write("gherkinscan.json", """{ "rules": { "GS999": {} } }""");

        var (exit, _, err) = CliRunner.Run(temp.Path);

        Assert.Equal(2, exit);
        Assert.Contains("Unknown rule \"GS999\"", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Exit_2_for_missing_config_file()
    {
        Assert.Equal(2, Exit(TestPaths.Corpus, "--config", Path.Combine(TestPaths.Samples, "nope.json")));
    }

    [Fact]
    public void Exit_3_for_parse_errors()
    {
        Assert.Equal(3, Exit(TestPaths.Edge));
    }

    [Fact]
    public void Exit_3_wins_over_exit_1()
    {
        using var temp = FolderWith("rules/GS003_fail.feature");
        temp.Write("broken.feature", File.ReadAllText(Path.Combine(TestPaths.Edge, "broken.feature")));

        Assert.Equal(3, Exit(temp.Path, "--fail-on", "warning"));
    }

    [Fact]
    public void Exit_3_when_every_file_fails_to_parse()
    {
        using var temp = new TempFolder();
        temp.Write("broken.feature", File.ReadAllText(Path.Combine(TestPaths.Edge, "broken.feature")));

        Assert.Equal(3, Exit(temp.Path));
    }
}
