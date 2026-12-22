using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using GherkinScan.Cli;

namespace GherkinScan.Tests;

/// <summary>Updates against a fake release server and a fake install in a temp folder.</summary>
public sealed class UpdaterTests : IDisposable
{
    private const string Url = "https://releases.test/releases";
    private readonly TempFolder _temp = new();
    private readonly Dictionary<string, byte[]> _served = [];
    private string _latest = "0.2.0";
    private Exception? _networkError;

    public UpdaterTests()
    {
        _temp.Write("install/gherkin-scan", "old program");
        _temp.Write("install/gherkin-scan.exe", "old program");
        _temp.Write("install/" + Updater.MarkerFile, "");
        _temp.Write("home/.claude/skills/gherkin-review/SKILL.md", "old skill");
        _temp.Write("home/.claude/skills/gherkin-review/removed.md", "old extra");
    }

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData("win-x64")]
    [InlineData("osx-arm64")]
    public void Update_replaces_the_tool_and_both_skills(string platform)
    {
        Publish(platform);

        var (exit, output, error) = Run("--update", Env(platform));

        Assert.Equal("", error);
        Assert.Equal(0, exit);
        Assert.Contains("Done: gherkin-scan 0.2.0", output, StringComparison.Ordinal);
        Assert.Equal("new program", Installed(platform));
        Assert.Equal("new skill", Skill(".claude"));
        Assert.Equal("new skill", Skill(".copilot"));
        Assert.False(File.Exists(PathOf("home/.claude/skills/gherkin-review/removed.md")));
        Assert.False(Directory.Exists(PathOf("install/.update")));
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.3.0")]
    public void Update_does_nothing_when_installed_is_the_same_or_newer(string installed)
    {
        var (exit, output, _) = Run("--update", Env() with { InstalledVersion = installed });

        Assert.Equal(0, exit);
        Assert.Contains("up to date", output, StringComparison.Ordinal);
        AssertUnchanged();
    }

    [Fact]
    public void Versions_are_compared_as_numbers()
    {
        _latest = "0.10.0";

        Assert.Contains("--update", Run("--check-update", Env() with { InstalledVersion = "0.9.0" }).Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Bad_checksum_changes_nothing()
    {
        Publish("osx-arm64");
        _served["/releases/download/v0.2.0/gherkin-scan-0.2.0-osx-arm64.tar.gz"][^1] ^= 1;

        AssertFails("checksum", Env());
    }

    [Fact]
    public void Missing_checksum_entry_changes_nothing()
    {
        Publish("osx-arm64");
        _served["/releases/download/v0.2.0/SHA256SUMS.txt"] = [];

        AssertFails("no entry", Env());
    }

    [Theory]
    [InlineData("--update")]
    [InlineData("--check-update")]
    public void No_network_is_reported(string option)
    {
        _networkError = new HttpRequestException("no such host");

        AssertFails("Cannot reach", Env(), option);
    }

    [Fact]
    public void No_release_yet_is_reported()
    {
        _latest = "";

        AssertFails("No release found", Env(), "--check-update");
    }

    [Fact]
    public void New_version_that_does_not_run_changes_nothing()
    {
        Publish("osx-arm64");

        AssertFails("does not run", Env() with { ReadVersion = _ => null });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Interrupted_replacement_is_rolled_back(int failingMove)
    {
        Publish("osx-arm64");
        var moves = 0;

        AssertFails("disk trouble", Env() with
        {
            MoveFile = (from, to) =>
            {
                if (++moves == failingMove)
                {
                    throw new IOException("disk trouble");
                }

                File.Move(from, to);
            },
        });
        Assert.False(Directory.Exists(PathOf("home/.copilot/skills/gherkin-review")));
    }

    [Theory]
    [InlineData("0.1.0-local.20261222000000", "/tools/.store/gherkin-scan/x/", "git pull")]
    [InlineData("0.1.0", "/tools/.store/gherkin-scan/x/", ".nupkg")]
    [InlineData("0.1.0", "/somewhere/", "run the installer")]
    public void Other_installs_are_told_how_to_update(string version, string appFolder, string advice)
    {
        File.Delete(PathOf("install/" + Updater.MarkerFile));
        var env = Env() with { InstalledVersion = version, AppFolder = appFolder };

        Assert.Contains(advice, Run("--check-update", env).Out, StringComparison.Ordinal);
        AssertFails(advice, env);
    }

    [Fact]
    public void Platform_without_an_archive_is_reported() => AssertFails("this platform", Env() with { Platform = null });

    [Fact]
    public void Plain_http_is_refused() => AssertFails("https", Env() with { ReleasesUrl = "http://releases.test/releases" });

    [Theory]
    [InlineData("--update", "--check-update")]
    [InlineData("--update", "some-folder")]
    [InlineData("--check-update", "some-folder")]
    public void Update_options_stand_alone(params string[] args) => Assert.Equal(2, CliRunner.Run(args).Exit);

    [Fact]
    public void Scanning_never_uses_the_network()
    {
        var env = Env() with { CreateHandler = () => throw new InvalidOperationException("network used") };

        Assert.Equal(0, GherkinScan.Cli.Cli.Run([TestPaths.Corpus], TextWriter.Null, TextWriter.Null, env));
    }

    private string PathOf(string relative) => Path.Combine(_temp.Path, relative.Replace('/', Path.DirectorySeparatorChar));

    private static string FileName(string platform) => platform == "win-x64" ? "gherkin-scan.exe" : "gherkin-scan";

    private string Installed(string platform) => File.ReadAllText(PathOf("install/" + FileName(platform)));

    private string Skill(string product) => File.ReadAllText(PathOf($"home/{product}/skills/gherkin-review/SKILL.md"));

    private UpdateEnvironment Env(string platform = "osx-arm64") => new()
    {
        ReleasesUrl = Url,
        CreateHandler = () => new FakeServer(this),
        InstalledVersion = "0.1.0",
        ExecutablePath = PathOf("install/" + FileName(platform)),
        AppFolder = PathOf("install"),
        HomeFolder = PathOf("home"),
        Platform = platform,
        ReadVersion = path => File.ReadAllText(path) == "new program" ? "0.2.0" : null,
    };

    private static (int Exit, string Out, string Err) Run(string option, UpdateEnvironment env)
    {
        var stdout = new StringWriter { NewLine = "\n" };
        var stderr = new StringWriter { NewLine = "\n" };
        return (GherkinScan.Cli.Cli.Run([option], stdout, stderr, env), stdout.ToString(), stderr.ToString());
    }

    private void AssertFails(string message, UpdateEnvironment env, string option = "--update")
    {
        var (exit, _, error) = Run(option, env);

        Assert.Equal(4, exit);
        Assert.Contains(message, error, StringComparison.Ordinal);
        AssertUnchanged();
    }

    private void AssertUnchanged()
    {
        Assert.Equal("old program", Installed("osx-arm64"));
        Assert.Equal("old skill", Skill(".claude"));
        Assert.Equal("old extra", File.ReadAllText(PathOf("home/.claude/skills/gherkin-review/removed.md")));
        Assert.False(Directory.Exists(PathOf("install/.update")));
    }

    private void Publish(string platform)
    {
        var name = $"gherkin-scan-0.2.0-{platform}";
        var files = new[] { ($"{name}/{FileName(platform)}", "new program"), ($"{name}/skill/gherkin-review/SKILL.md", "new skill") };
        using var stream = new MemoryStream();
        if (platform == "win-x64")
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
            foreach (var (path, text) in files)
            {
                using var entry = zip.CreateEntry(path).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        }
        else
        {
            using var gzip = new GZipStream(stream, CompressionMode.Compress, leaveOpen: true);
            using var tar = new TarWriter(gzip);
            foreach (var (path, text) in files)
            {
                tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, path) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(text)) });
            }
        }

        var archive = stream.ToArray();
        var archiveName = name + (platform == "win-x64" ? ".zip" : ".tar.gz");
        _served[$"/releases/download/v0.2.0/{archiveName}"] = archive;
        _served["/releases/download/v0.2.0/SHA256SUMS.txt"] =
            Encoding.UTF8.GetBytes($"{Convert.ToHexStringLower(SHA256.HashData(archive))}  {archiveName}\n");
    }

    private sealed class FakeServer(UpdaterTests test) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (test._networkError is not null)
            {
                throw test._networkError;
            }

            var path = request.RequestUri!.AbsolutePath;
            if (path == "/releases/latest")
            {
                // As after GitHub's redirect.
                var landed = test._latest.Length == 0 ? Url : $"{Url}/tag/v{test._latest}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = new(HttpMethod.Get, landed) });
            }

            return Task.FromResult(test._served.TryGetValue(path, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
