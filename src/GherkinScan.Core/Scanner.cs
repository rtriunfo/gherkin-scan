namespace GherkinScan.Core;

public static class Scanner
{
    /// <summary>Finds and parses every feature file under <paramref name="root"/>. Results are in ordinal path order.</summary>
    public static ScanResult Scan(string root)
    {
        var files = new List<FeatureFile>();
        var errors = new List<ParseError>();

        foreach (var path in FeatureFileFinder.Find(root))
        {
            var (file, fileErrors) = FeatureFileParser.ParseFile(root, path);
            if (file is not null)
            {
                files.Add(file);
            }

            errors.AddRange(fileErrors);
        }

        return new ScanResult(files, errors);
    }
}
