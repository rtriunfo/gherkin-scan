using System.Diagnostics;
using GherkinScan.Core.Configuration;

namespace GherkinScan.Core;

public static class Scanner
{
    /// <summary>
    /// Finds and parses every feature file under <paramref name="root"/> that the config does not exclude.
    /// Results are in ordinal path order.
    /// </summary>
    public static ScanResult Scan(string root, ScanConfig? config = null)
    {
        config ??= ScanConfig.Default;

        var clock = Stopwatch.StartNew();
        var paths = FeatureFileFinder.Find(root).Where(p => !config.IsExcluded(p)).ToList();
        var findTime = clock.Elapsed;

        clock.Restart();
        var files = new List<FeatureFile>();
        var errors = new List<ParseError>();
        foreach (var path in paths)
        {
            var (file, fileErrors) = FeatureFileParser.ParseFile(root, path);
            if (file is not null)
            {
                files.Add(file);
            }

            errors.AddRange(fileErrors);
        }

        return new ScanResult(files, errors, new ScanTimings(findTime, clock.Elapsed));
    }
}
