using System.CommandLine;
using System.Diagnostics;
using System.Text;
using GherkinScan.Core;
using GherkinScan.Core.Configuration;
using GherkinScan.Core.Reporting;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Cli;

public static class ExitCodes
{
    public const int Ok = 0;
    public const int ThresholdBreached = 1;
    public const int BadInput = 2;
    public const int ParseErrors = 3;
    public const int UpdateFailed = 4;
}

public static class Cli
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private sealed record Settings(
        string? Path,
        string Format,
        string? OutFile,
        string? ConfigFile,
        string FailOn,
        int MaxListed,
        bool Timings,
        bool ListRules,
        bool NoUnicode,
        int MaxTasks,
        bool OutTemp,
        string[] TrxFiles);

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr, UpdateEnvironment? updateEnvironment = null)
    {
        var pathArgument = new Argument<string?>("path")
        {
            Description = "Folder to scan for .feature files (searched recursively).",
            Arity = ArgumentArity.ZeroOrOne,
        };

        var formatOption = new Option<string>("--format")
        {
            Description = "Output format.",
            DefaultValueFactory = _ => "console",
        };
        formatOption.AcceptOnlyFromAmong("console", "json", "markdown", "tasks", "html");

        var outOption = new Option<string?>("--out")
        {
            Description = "Write the report to this file instead of stdout.",
        };

        var outTempOption = new Option<bool>("--out-temp")
        {
            Description = "Write the report to a file in the OS temp directory and print its path. For agents and scripts.",
        };

        var configOption = new Option<string?>("--config")
        {
            Description = $"Config file. Defaults to {ScanConfig.DefaultFileName} in <path>, if present.",
        };

        var failOnOption = new Option<string>("--fail-on")
        {
            Description = "Exit with code 1 when any violation is at or above this severity.",
            DefaultValueFactory = _ => "none",
        };
        failOnOption.AcceptOnlyFromAmong("none", "info", "warning", "error");

        var maxListedOption = new Option<int>("--max-listed")
        {
            Description = "Console only: how many violations to list individually (0 lists all).",
            DefaultValueFactory = _ => ConsoleReport.DefaultMaxListed,
        };
        maxListedOption.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int>() < 0)
            {
                result.AddError("--max-listed must be 0 or more.");
            }
        });

        var timingsOption = new Option<bool>("--timings")
        {
            Description = "Include elapsed times and machine details. Output then differs between runs.",
        };

        var trxOption = new Option<string[]>("--trx")
        {
            Description = "Test results (TRX) from a run of these features, to report how long scenarios take. Repeat for several files.",
        };

        var noUnicodeOption = new Option<bool>("--no-unicode")
        {
            Description = "Console only: draw bars with '#' instead of block characters.",
        };

        var maxTasksOption = new Option<int>("--max-tasks")
        {
            Description = "Tasks format only: keep the first n tasks in report order (0 keeps all).",
            DefaultValueFactory = _ => 0,
        };
        maxTasksOption.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int>() < 0)
            {
                result.AddError("--max-tasks must be 0 or more.");
            }
        });

        var listRulesOption = new Option<bool>("--list-rules")
        {
            Description = "List the rules, their severity (after --config) and fix text, then exit.",
        };

        var checkUpdateOption = new Option<bool>("--check-update")
        {
            Description = "Show the installed and latest versions, then exit. Uses the network.",
        };

        var updateOption = new Option<bool>("--update")
        {
            Description = "Update the tool and its skill to the latest release, then exit. Uses the network.",
        };

        var root = new RootCommand("Reports statistics and rule violations for Gherkin feature files.")
        {
            pathArgument,
            formatOption,
            outOption,
            outTempOption,
            configOption,
            failOnOption,
            maxListedOption,
            timingsOption,
            trxOption,
            noUnicodeOption,
            maxTasksOption,
            listRulesOption,
            checkUpdateOption,
            updateOption,
        };

        root.Validators.Add(result =>
        {
            var check = result.GetValue(checkUpdateOption);
            var update = result.GetValue(updateOption);
            if ((check || update) && (check == update || result.GetValue(pathArgument) is not null))
            {
                result.AddError("Use --update or --check-update on its own, without a folder.");
            }
        });

        root.SetAction(parseResult =>
        {
            var check = parseResult.GetValue(checkUpdateOption);
            if (check || parseResult.GetValue(updateOption))
            {
                var updater = new Updater(updateEnvironment ?? UpdateEnvironment.Current(), stdout, stderr);
                return check ? updater.Check() : updater.Update();
            }

            return Execute(
                new Settings(
                    parseResult.GetValue(pathArgument),
                    parseResult.GetValue(formatOption)!,
                    parseResult.GetValue(outOption),
                    parseResult.GetValue(configOption),
                    parseResult.GetValue(failOnOption)!,
                    parseResult.GetValue(maxListedOption),
                    parseResult.GetValue(timingsOption),
                    parseResult.GetValue(listRulesOption),
                    parseResult.GetValue(noUnicodeOption),
                    parseResult.GetValue(maxTasksOption),
                    parseResult.GetValue(outTempOption),
                    parseResult.GetValue(trxOption) ?? []),
                stdout,
                stderr);
        });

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

    private static int Execute(Settings settings, TextWriter stdout, TextWriter stderr)
    {
        var clock = Stopwatch.StartNew();

        if (settings.OutTemp && settings.OutFile is not null)
        {
            stderr.WriteLine("Use either --out or --out-temp, not both.");
            return ExitCodes.BadInput;
        }

        if (settings.ListRules)
        {
            if (!TryLoadConfig(settings.ConfigFile, null, stderr, out var listConfig))
            {
                return ExitCodes.BadInput;
            }

            return Emit(ConsoleReport.RenderRules(Analyzer.EffectiveRules(listConfig)), settings.OutFile, stdout, stderr);
        }

        if (settings.Path is null)
        {
            stderr.WriteLine("Required argument missing: <path>.");
            return ExitCodes.BadInput;
        }

        if (!Directory.Exists(settings.Path))
        {
            stderr.WriteLine($"Folder not found: {settings.Path}");
            return ExitCodes.BadInput;
        }

        if (!TryLoadConfig(settings.ConfigFile, settings.Path, stderr, out var config))
        {
            return ExitCodes.BadInput;
        }

        IReadOnlyList<TestResult>? testResults = null;
        if (settings.TrxFiles.Length > 0)
        {
            try
            {
                testResults = TrxReader.ReadFiles(settings.TrxFiles);
            }
            catch (TrxException ex)
            {
                stderr.WriteLine(ex.Message);
                return ExitCodes.BadInput;
            }
        }

        var scan = Scanner.Scan(settings.Path, config);
        if (scan.FilesFound == 0)
        {
            var excluded = config.Exclude.Count > 0 ? " (after config exclusions)" : "";
            stderr.WriteLine($"No .feature files found under: {settings.Path}{excluded}");
            return ExitCodes.BadInput;
        }

        var analysis = Analyzer.Analyze(scan, config);
        var timings = settings.Timings ? RunTimings.From(scan, analysis, clock.Elapsed) : null;
        var data = ReportData.Build(scan, analysis, timings, testResults, config.DurationLimitsMs);

        var report = settings.Format switch
        {
            "json" => JsonReport.Render(data),
            "markdown" => MarkdownReport.Render(data),
            "tasks" => TasksReport.Render(data, scan, settings.MaxTasks),
            "html" => HtmlReport.Render(data, scan),
            _ => ConsoleReport.Render(data, settings.MaxListed, unicode: !settings.NoUnicode),
        };

        var outFile = settings.OutTemp ? TempReportPath(settings.Path, settings.Format) : settings.OutFile;
        var written = Emit(report, outFile, stdout, stderr);
        if (written != ExitCodes.Ok)
        {
            return written;
        }

        if (settings.OutTemp)
        {
            stdout.WriteLine(outFile);
        }

        if (scan.ParseErrors.Count > 0)
        {
            return ExitCodes.ParseErrors;
        }

        return Breaches(analysis.Violations, settings.FailOn) ? ExitCodes.ThresholdBreached : ExitCodes.Ok;
    }

    /// <summary>
    /// A stable file in the OS temp directory for this target and format, so repeated runs overwrite it:
    /// &lt;temp&gt;/gherkin-scan/&lt;folder name&gt;-&lt;hash of full path&gt;.&lt;extension&gt;.
    /// </summary>
    public static string TempReportPath(string target, string format)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(full)).AsSpan(0, 4));
        var name = new string(Path.GetFileName(full).Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
        var extension = format switch
        {
            "json" => "json",
            "markdown" => "md",
            "tasks" => "tasks.md",
            "html" => "html",
            _ => "txt",
        };

        var folder = Path.Combine(Path.GetTempPath(), "gherkin-scan");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"{(name.Length == 0 ? "root" : name)}-{hash}.{extension}");
    }

    private static bool Breaches(IReadOnlyList<Violation> violations, string failOn)
    {
        Severity? threshold = failOn switch
        {
            "info" => Severity.Info,
            "warning" => Severity.Warning,
            "error" => Severity.Error,
            _ => null,
        };

        return threshold is { } t && violations.Any(v => v.Severity >= t);
    }

    /// <summary>Loads --config, or gherkinscan.json from the scanned folder when present, or the defaults.</summary>
    private static bool TryLoadConfig(string? configFile, string? scanRoot, TextWriter stderr, out ScanConfig config)
    {
        config = ScanConfig.Default;
        string? path = configFile;
        if (path is null && scanRoot is not null)
        {
            var candidate = Path.Combine(scanRoot, ScanConfig.DefaultFileName);
            path = File.Exists(candidate) ? candidate : null;
        }

        if (path is null)
        {
            return true;
        }

        if (!File.Exists(path))
        {
            stderr.WriteLine($"Config file not found: {path}");
            return false;
        }

        try
        {
            config = ScanConfig.Load(path);
            return true;
        }
        catch (ConfigException ex)
        {
            stderr.WriteLine($"Bad config {path}: {ex.Message}");
            return false;
        }
    }

    private static int Emit(string text, string? outFile, TextWriter stdout, TextWriter stderr)
    {
        if (outFile is null)
        {
            stdout.Write(text);
            return ExitCodes.Ok;
        }

        try
        {
            File.WriteAllText(outFile, text, Utf8NoBom);
            return ExitCodes.Ok;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine($"Cannot write {outFile}: {ex.Message}");
            return ExitCodes.BadInput;
        }
    }

    /// <summary>Stdout as UTF-8 without BOM and with LF line endings, on every OS.</summary>
    public static TextWriter CreateStandardWriter(Stream stream) =>
        new StreamWriter(stream, Utf8NoBom) { NewLine = "\n", AutoFlush = true };
}
