using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GherkinScan.Core.Reporting;

namespace GherkinScan.Tests;

public partial class HtmlReportTests
{
    private static string Html(params string[] extra) =>
        CliRunner.Run([TestPaths.Corpus, "--format", "html", .. extra]).Out;

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex StyleBlock();

    [GeneratedRegex("<script>(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex ScriptBlock();

    [GeneratedRegex("gherkin-scan [^ .]+(?:\\.[^ .]+)*\\. Scenario text")]
    private static partial Regex ToolVersionLine();

    /// <summary>To accept an intended change, run with UPDATE_SNAPSHOTS=1 and review the diff.</summary>
    [Fact]
    public void Corpus_html_matches_snapshot()
    {
        var path = Path.Combine(TestPaths.RepoRoot, "tests", "GherkinScan.Tests", "Snapshots", "corpus.html");
        var actual = ToolVersionLine().Replace(Html(), "gherkin-scan *. Scenario text");

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            File.WriteAllText(path, actual, new UTF8Encoding(false));
        }

        Assert.True(File.Exists(path), "Snapshot corpus.html missing; run with UPDATE_SNAPSHOTS=1 to create it.");
        Assert.Equal(File.ReadAllText(path), actual);
    }

    [Fact]
    public void Output_is_deterministic_LF_only_and_a_complete_document()
    {
        var html = Html();

        Assert.Equal(html, Html());
        Assert.DoesNotContain('\r', html);
        Assert.StartsWith("<!doctype html>\n<html lang=\"en\">", html, StringComparison.Ordinal);
        Assert.EndsWith("</body>\n</html>\n", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Content_security_policy_hashes_match_the_embedded_style_and_script()
    {
        var html = Html();
        var style = StyleBlock().Match(html).Groups[1].Value;
        var script = ScriptBlock().Match(html).Groups[1].Value;

        Assert.Single(StyleBlock().Matches(html));
        Assert.Single(ScriptBlock().Matches(html));
        Assert.Contains($"style-src '{Sha256(style)}'", html, StringComparison.Ordinal);
        Assert.Contains($"script-src '{Sha256(script)}'", html, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Page_loads_nothing_from_outside()
    {
        var html = Html();

        Assert.DoesNotMatch("(?:src|href)\\s*=", html);
        Assert.DoesNotContain("http://", html, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", html, StringComparison.Ordinal);
        Assert.DoesNotContain("@import", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" style=\"", html, StringComparison.Ordinal); // Inline style attributes would be blocked by the CSP.
    }

    [Fact]
    public void Text_from_feature_files_is_escaped()
    {
        using var temp = new TempFolder();
        // A file name legal on Windows too, but still needing escaping.
        temp.Write("evil & 'quoted'.feature", """
            Feature: <script>alert(1)</script>
              @tag"onmouseover='x'
              Scenario: </title><script>alert("name")</script> & more
                Given a "<img src=x onerror=alert(2)>" value
                When the user clicks the button
                Then it <b>works</b>
            """);

        var html = CliRunner.Run(temp.Path, "--format", "html").Out;

        Assert.Single(ScriptBlock().Matches(html));
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("alert(\"name\")", html, StringComparison.Ordinal);
        Assert.Contains("&lt;/title&gt;&lt;script&gt;alert(&quot;name&quot;)&lt;/script&gt; &amp; more", html, StringComparison.Ordinal);
        Assert.Contains("evil &amp; &#39;quoted&#39;.feature", html, StringComparison.Ordinal);
        Assert.Contains("@tag&quot;onmouseover=&#39;x&#39;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_list_rules_and_severities_present_and_table_has_every_violation()
    {
        var html = Html();

        Assert.Contains("<div class=\"filters\" id=\"filters\" hidden>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"GS008\">GS008 (36)</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"error\">error (12)</option>", html, StringComparison.Ordinal);
        Assert.Contains("188 of 188 shown", html, StringComparison.Ordinal);
        Assert.Equal(188, Regex.Count(html, "<tr data-index="));
    }

    [Fact]
    public void Violations_table_is_capped_and_says_so()
    {
        using var temp = new TempFolder();
        var feature = new StringBuilder("Feature: Many\n");
        for (var i = 0; i < 501; i++)
        {
            feature.Append("  Scenario: S").Append(i).Append("\n    Given x\n");
        }

        temp.Write("many.feature", feature.ToString());
        var html = CliRunner.Run(temp.Path, "--format", "html", "--config", WriteNoDuplicates(temp)).Out;

        Assert.Equal(HtmlReport.MaxRows, Regex.Count(html, "<tr data-index="));
        Assert.Contains("Showing the first 1000 of 1002 violations", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Timings_panel_is_opt_in()
    {
        Assert.DoesNotContain("id=\"timings\"", Html(), StringComparison.Ordinal);
        Assert.Contains("id=\"timings\"", Html("--timings"), StringComparison.Ordinal);
    }

    [Fact]
    public void Out_temp_uses_the_html_extension()
    {
        var path = CliRunner.Run(TestPaths.Corpus, "--format", "html", "--out-temp").Out.TrimEnd('\n');

        Assert.EndsWith(".html", path, StringComparison.Ordinal);
        Assert.Equal(Html(), File.ReadAllText(path));
    }

    [Fact]
    public void Summary_groups_figures_with_singular_and_plural_wording()
    {
        var html = Html();

        Assert.Contains("<h3 class=\"group\">Suite size</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<h3 class=\"group\">Quality</h3>", html, StringComparison.Ordinal);
        Assert.Contains("34 features, 1 <code>Rule:</code> block, 1 scenario outline with 3 example rows, 131 untagged scenarios.", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"sub\">80 of 132</span>", html, StringComparison.Ordinal);
        Assert.Contains("12 errors</li>", html, StringComparison.Ordinal);
        Assert.Contains("1 suppressed · 0 parse errors · 0 near-duplicate pairs omitted", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"cards cards-1\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<div class=\"label\">Parse error", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_errors_get_a_card_and_an_empty_bar_says_no_violations()
    {
        using var temp = new TempFolder();
        temp.Write("clean.feature", """
            Feature: Loans
              Scenario: Borrowing a book
                Given a library member
                When they borrow a book
                Then the book is on their loan list
            """);
        temp.WriteBytes("broken.feature", File.ReadAllBytes(Path.Combine(TestPaths.Edge, "broken.feature")));

        var html = CliRunner.Run(temp.Path, "--format", "html").Out;

        Assert.Contains("<div class=\"cards cards-side\">", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"label\">Parse error</div>", html, StringComparison.Ordinal);
        Assert.Contains("<title>No violations</title>", html, StringComparison.Ordinal);
        Assert.Contains("0 suppressed · 0 near-duplicate pairs omitted", html, StringComparison.Ordinal);
        Assert.Contains("1 feature, 0 <code>Rule:</code> blocks, 0 scenario outlines with 0 example rows, 1 untagged scenario.", html, StringComparison.Ordinal);
    }

    private static string WriteNoDuplicates(TempFolder temp) =>
        temp.Write("config.json", """{ "rules": { "GS008": { "severity": "off" } } }""");

    private static string Sha256(string content) =>
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
}
