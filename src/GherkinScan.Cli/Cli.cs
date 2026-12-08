using System.CommandLine;
using System.Text;
using GherkinScan.Core;
using GherkinScan.Core.Reporting;
using GherkinScan.Core.Rules;

namespace GherkinScan.Cli;

public static class ExitCodes
{
    public const int Ok = 0;
    public const int ThresholdBreached = 1;
    public const int BadInput = 2;
    public const int ParseErrors = 3;
}

public static class Cli
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var pathArgument = new Argument<string>("path")
        {
            Description = "Folder to scan for .feature files (searched recursively).",
        };

        var formatOption = new Option<string>("--format")
        {
            Description = "Output format.",
            DefaultValueFactory = _ => "console",
        };
        formatOption.AcceptOnlyFromAmong("console");

        var outOption = new Option<string?>("--out")
        {
            Description = "Write the report to this file instead of stdout.",
        };

        var root = new RootCommand("Reports statistics and rule violations for Gherkin feature files.")
        {
            pathArgument,
            formatOption,
            outOption,
        };

        root.SetAction(parseResult => Scan(
            parseResult.GetValue(pathArgument)!,
            parseResult.GetValue(outOption),
            stdout,
            stderr));

        var parsed = root.Parse(args);
        if (parsed.Errors.Count > 0)
        {
            foreach (var error in parsed.Errors)
            {
                stderr.WriteLine(error.Message);
            }

            return ExitCodes.BadInput;
        }

        return parsed.Invoke(new InvocationConfiguration { Output = stdout, Error = stderr });
    }

    private static int Scan(string path, string? outFile, TextWriter stdout, TextWriter stderr)
    {
        if (!Directory.Exists(path))
        {
            stderr.WriteLine($"Folder not found: {path}");
            return ExitCodes.BadInput;
        }

        var result = Scanner.Scan(path);
        if (result.FilesFound == 0)
        {
            stderr.WriteLine($"No .feature files found under: {path}");
            return ExitCodes.BadInput;
        }

        var violations = Analyzer.Analyze(result);
        var report = ConsoleReport.Render(result, violations);
        if (outFile is null)
        {
            stdout.Write(report);
        }
        else
        {
            try
            {
                File.WriteAllText(outFile, report, Utf8NoBom);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                stderr.WriteLine($"Cannot write {outFile}: {ex.Message}");
                return ExitCodes.BadInput;
            }
        }

        return result.ParseErrors.Count > 0 ? ExitCodes.ParseErrors : ExitCodes.Ok;
    }

    /// <summary>Stdout as UTF-8 without BOM and with LF line endings, on every OS.</summary>
    public static TextWriter CreateStandardWriter(Stream stream) =>
        new StreamWriter(stream, Utf8NoBom) { NewLine = "\n", AutoFlush = true };
}
