using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using GherkinScan.Core.Reporting;

namespace GherkinScan.Cli;

/// <summary>What the updater needs from the outside world. Tests replace it.</summary>
public sealed record UpdateEnvironment
{
    public const string DefaultReleasesUrl = "https://github.com/rtriunfo/gherkin-scan/releases";

    /// <summary>Points the updater at another server with the same layout. Used by packaging/smoke_test.py.</summary>
    public const string ReleasesUrlVariable = "GHERKIN_SCAN_RELEASES_URL";

    public required string ReleasesUrl { get; init; }

    public required Func<HttpMessageHandler> CreateHandler { get; init; }

    public required string InstalledVersion { get; init; }

    /// <summary>The running executable, with links resolved.</summary>
    public required string ExecutablePath { get; init; }

    /// <summary>The folder of the application's own files. For a dotnet tool this is not the executable's folder.</summary>
    public required string AppFolder { get; init; }

    public required string HomeFolder { get; init; }

    /// <summary>The platform part of the archive name, or null if there is no archive for this machine.</summary>
    public required string? Platform { get; init; }

    /// <summary>Runs an executable with --version and returns what it prints, or null if it does not run.</summary>
    public required Func<string, string?> ReadVersion { get; init; }

    public Action<string, string> MoveFile { get; init; } = File.Move;

    public static UpdateEnvironment Current()
    {
        var executable = Environment.ProcessPath ?? "";
        if (executable.Length > 0)
        {
            executable = File.ResolveLinkTarget(executable, returnFinalTarget: true)?.FullName ?? executable;
        }

        return new UpdateEnvironment
        {
            ReleasesUrl = Environment.GetEnvironmentVariable(ReleasesUrlVariable) is { Length: > 0 } url ? url : DefaultReleasesUrl,
            CreateHandler = () => new SocketsHttpHandler
            {
                ConnectTimeout = TimeSpan.FromSeconds(20),
                // Company proxies often need the signed-in user's credentials.
                DefaultProxyCredentials = CredentialCache.DefaultCredentials,
            },
            InstalledVersion = JsonReport.ToolVersion,
            ExecutablePath = executable,
            AppFolder = AppContext.BaseDirectory,
            HomeFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Platform = CurrentPlatform(),
            ReadVersion = RunVersion,
        };
    }

    private static string? CurrentPlatform() => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 when OperatingSystem.IsWindows() => "win-x64",
        Architecture.Arm64 when OperatingSystem.IsMacOS() => "osx-arm64",
        _ => null,
    };

    private static string? RunVersion(string executable)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(executable, "--version")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            var output = process!.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

/// <summary>
/// --check-update and --update. The only code in the tool that uses the network, and only when asked.
/// Replaces installs made from a release archive; other installs are told how to update.
/// </summary>
public sealed partial class Updater(UpdateEnvironment env, TextWriter stdout, TextWriter stderr)
{
    /// <summary>Written next to the executable by packaging/install.ps1 and install.sh.</summary>
    public const string MarkerFile = "installed-from-archive.txt";

    private const string Skill = "gherkin-review";
    private const string CloneAdvice = "This copy was installed from a cloned repository. To update it, run \"git pull\" there, then install.ps1 (Windows) or install.sh (macOS) again.";

    private sealed class UpdateException(string message) : Exception(message);

    public int Check() => Guard(() =>
    {
        using var client = CreateClient();
        var latest = LatestVersion(client);
        stdout.WriteLine($"Installed: {env.InstalledVersion}");
        stdout.WriteLine($"Latest:    {latest}");
        stdout.WriteLine(latest <= InstalledVersion() ? "gherkin-scan is up to date."
            : IsArchiveInstall() ? "Run \"gherkin-scan --update\" to update."
            : ManualAdvice());
    });

    public int Update() => Guard(() =>
    {
        if (!IsArchiveInstall())
        {
            throw new UpdateException(ManualAdvice());
        }

        if (env.Platform is null)
        {
            throw new UpdateException("There is no release archive for this platform.");
        }

        using var client = CreateClient();
        var latest = LatestVersion(client);
        if (latest <= InstalledVersion())
        {
            stdout.WriteLine($"gherkin-scan {env.InstalledVersion} is up to date.");
            return;
        }

        stdout.WriteLine($"Updating gherkin-scan {env.InstalledVersion} to {latest}");
        var staging = Path.Combine(InstallFolder(), ".update");
        DeleteFolder(staging);
        Directory.CreateDirectory(staging);
        try
        {
            var release = Download(client, latest, staging);
            Replace(release, staging);
            stdout.WriteLine($"Done: gherkin-scan {latest}");
        }
        finally
        {
            TryCleanUp(() => DeleteFolder(staging));
        }
    });

    private int Guard(Action action)
    {
        try
        {
            action();
            return ExitCodes.Ok;
        }
        catch (UpdateException ex)
        {
            stderr.WriteLine(ex.Message);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            stderr.WriteLine($"Cannot reach {env.ReleasesUrl}: {ex.Message}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            stderr.WriteLine($"Update failed: {ex.Message}");
        }

        return ExitCodes.UpdateFailed;
    }

    private string InstallFolder() => Path.GetDirectoryName(env.ExecutablePath) ?? "";

    private bool IsArchiveInstall() => File.Exists(Path.Combine(InstallFolder(), MarkerFile));

    private string ManualAdvice()
    {
        if (env.InstalledVersion.Contains("-local.", StringComparison.Ordinal))
        {
            return CloneAdvice;
        }

        var isTool = env.AppFolder.Split('/', '\\').Contains(".store", StringComparer.Ordinal);
        return isTool
            ? $"This copy was installed as a .NET tool from a package. To update it, download the new .nupkg from {env.ReleasesUrl} and install that."
            : $"This copy was not set up by the installer. Download the latest archive from {env.ReleasesUrl} and run the installer in it.";
    }

    /// <summary>The installed version without any "-local" suffix, so a build from source never looks older than its own release.</summary>
    private Version InstalledVersion() => Version.Parse(env.InstalledVersion.Split('-', '+')[0]);

    private HttpClient CreateClient()
    {
        // Downloads are checked only against checksums from the same place, so the connection has to be trusted.
        if (!Uri.TryCreate(env.ReleasesUrl, UriKind.Absolute, out var url)
            || !(url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback)))
        {
            throw new UpdateException($"{UpdateEnvironment.ReleasesUrlVariable} must be an https address.");
        }

        var client = new HttpClient(env.CreateHandler()) { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("gherkin-scan");
        return client;
    }

    /// <summary>".../releases/latest" redirects to ".../releases/tag/vX.Y.Z". Unlike the API, this has no low rate limit.</summary>
    private Version LatestVersion(HttpClient client)
    {
        using var response = client.GetAsync($"{env.ReleasesUrl}/latest").GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
        var match = TagUrl().Match(response.RequestMessage?.RequestUri?.AbsolutePath ?? "");
        return match.Success
            ? Version.Parse(match.Groups[1].Value)
            : throw new UpdateException($"No release found at {env.ReleasesUrl}.");
    }

    /// <summary>Downloads, verifies and unpacks a release, and returns the unpacked folder.</summary>
    private string Download(HttpClient client, Version version, string staging)
    {
        var name = $"gherkin-scan-{version}-{env.Platform}";
        var archiveName = name + (IsWindowsArchive() ? ".zip" : ".tar.gz");
        var from = $"{env.ReleasesUrl}/download/v{version}";

        var checksums = client.GetStringAsync($"{from}/SHA256SUMS.txt").GetAwaiter().GetResult();
        var expected = checksums.Split('\n')
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .FirstOrDefault(parts => parts.Length == 2 && parts[1] == archiveName)?[0]
            ?? throw new UpdateException($"SHA256SUMS.txt has no entry for {archiveName}.");

        var archive = client.GetByteArrayAsync($"{from}/{archiveName}").GetAwaiter().GetResult();
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(archive)), expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new UpdateException($"The checksum of {archiveName} does not match. Nothing was changed.");
        }

        using var stream = new MemoryStream(archive);
        if (IsWindowsArchive())
        {
            ZipFile.ExtractToDirectory(stream, staging);
        }
        else
        {
            using var unzipped = new GZipStream(stream, CompressionMode.Decompress);
            TarFile.ExtractToDirectory(unzipped, staging, overwriteFiles: false);
        }

        // Find out now, not after the swap, if a security policy blocks the new executable.
        var release = Path.Combine(staging, name);
        var reported = env.ReadVersion(Path.Combine(release, ExecutableName()));
        return reported == version.ToString()
            ? release
            : throw new UpdateException("The downloaded version does not run on this computer. Nothing was changed.");
    }

    private void Replace(string release, string staging)
    {
        var newSkill = Path.Combine(release, "skill", Skill);
        var undo = new Stack<Action>();
        try
        {
            foreach (var product in (string[])[".claude", ".copilot"])
            {
                var target = Path.Combine(env.HomeFolder, product, "skills", Skill);
                var backup = Path.Combine(staging, "backup" + product);
                var existed = Directory.Exists(target);
                if (existed)
                {
                    CopyFolder(target, backup);
                }

                undo.Push(() =>
                {
                    DeleteFolder(target);
                    if (existed)
                    {
                        CopyFolder(backup, target);
                    }
                });
                DeleteFolder(target);
                CopyFolder(newSkill, target);
            }

            // Last, because a single-file program loads its assemblies from its own path: little may run after this.
            // Windows cannot overwrite a running program, but it can rename it. The old file goes at the next update.
            var old = env.ExecutablePath + ".old";
            File.Delete(old);
            env.MoveFile(env.ExecutablePath, old);
            undo.Push(() => File.Move(old, env.ExecutablePath, overwrite: true));
            env.MoveFile(Path.Combine(release, ExecutableName()), env.ExecutablePath);
            undo.Clear();
            TryCleanUp(() => File.Delete(old));
        }
        finally
        {
            while (undo.TryPop(out var step))
            {
                TryCleanUp(step); // One failing step must not stop the others.
            }
        }
    }

    private bool IsWindowsArchive() => env.Platform!.StartsWith("win-", StringComparison.Ordinal);

    private string ExecutableName() => IsWindowsArchive() ? "gherkin-scan.exe" : "gherkin-scan";

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
        }

        foreach (var folder in Directory.GetDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    private static void DeleteFolder(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static void TryCleanUp(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leftovers are removed at the next update.
        }
    }

    [GeneratedRegex(@"/releases/tag/v(\d+\.\d+\.\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex TagUrl();
}
