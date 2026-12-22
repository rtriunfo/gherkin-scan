using System.Collections.Frozen;
using System.Text;

namespace GherkinScan.Core.TestRun;

public sealed record MatchedResult(string Path, ScenarioInfo Scenario, TestResult Result);

/// <param name="Ambiguous">Results that fit more than one scenario. They are counted, never guessed.</param>
/// <param name="Unmatched">Results that fit no scanned scenario, for example ordinary unit tests.</param>
public sealed record MatchResult(IReadOnlyList<MatchedResult> Matched, int Unmatched, int Ambiguous);

/// <summary>
/// Links test results to scenarios. Reqnroll and SpecFlow generate a class named after the feature title plus "Feature"
/// and a method named after the scenario title, for MSTest, NUnit and xUnit alike. Names are compared by their letters
/// and digits only, ignoring case and accents.
/// </summary>
public static class ScenarioMatcher
{
    private const string ClassSuffix = "Feature";

    /// <summary>
    /// The accented letters Reqnroll 3.3 replaces when it generates names; it keeps all others. A fixed table is needed
    /// anyway, because Unicode normalisation does nothing on some systems in invariant globalisation mode.
    /// </summary>
    private static readonly FrozenDictionary<char, string> Replacements = new (string Plain, string Accented)[]
    {
        ("A", "ÀÁÂÃÄÅĂĄ"),
        ("a", "àáâãäåăą"),
        ("AE", "Æ"),
        ("ae", "æ"),
        ("B", "ß"),
        ("C", "ÇĆČ"),
        ("c", "çćč"),
        ("D", "ÐĎĐ"),
        ("d", "ďđ"),
        ("E", "ÈÉÊËĘĚ"),
        ("e", "èéêëęě"),
        ("I", "ÌÍÎÏ"),
        ("i", "ìíîï"),
        ("L", "ĹĽŁ"),
        ("l", "ĺľł"),
        ("N", "ÑŃŇ"),
        ("n", "ñńň"),
        ("O", "ÒÓÔÕÖØŐ"),
        ("o", "òóôõöøő"),
        ("R", "ŔŘ"),
        ("r", "ŕř"),
        ("S", "ŚŞŠ"),
        ("s", "śşš"),
        ("T", "ŢŤ"),
        ("t", "ţť"),
        ("U", "ÙÚÛÜŮŰ"),
        ("u", "ùúûüůű"),
        ("Y", "Ý"),
        ("y", "ýÿ"),
        ("Z", "ŹŻŽ"),
        ("z", "źżž"),
    }.SelectMany(r => r.Accented.Select(ch => KeyValuePair.Create(ch, r.Plain))).ToFrozenDictionary();

    public static MatchResult Match(ScanResult scan, IReadOnlyList<TestResult> results)
    {
        var scenarios = scan.Files
            .SelectMany(f => f.Scenarios.Select(s => (File: f, Scenario: s)))
            .ToLookup(x => (Key(x.File.FeatureName ?? ""), Key(x.Scenario.Name)));

        var matched = new List<MatchedResult>();
        var unmatched = 0;
        var ambiguous = 0;
        foreach (var result in results)
        {
            var (featureNamespace, feature) = SplitClass(result.ClassName);
            var candidates = feature.Length == 0
                ? []
                : ScenarioKeys(result)
                    .Where(k => k.Length > 0)
                    .Select(k => scenarios[(feature, k)].ToList())
                    .FirstOrDefault(c => c.Count > 0) ?? [];

            if (candidates.Count > 1)
            {
                candidates = NarrowByFolder(candidates, featureNamespace);
            }

            switch (candidates.Count)
            {
                case 0:
                    unmatched++;
                    break;
                case 1:
                    matched.Add(new MatchedResult(candidates[0].File.Path, candidates[0].Scenario, result));
                    break;
                default:
                    ambiguous++;
                    break;
            }
        }

        return new MatchResult(matched, unmatched, ambiguous);
    }

    /// <summary>Letters and digits in lower case, with accents replaced as Reqnroll does, so titles and generated identifiers compare equal.</summary>
    public static string Key(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (Replacements.TryGetValue(ch, out var plain))
            {
                sb.Append(plain.ToLowerInvariant());
            }
            else if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString();
    }

    /// <summary>NUnit adds an outline's arguments to the method name, and the others add them to the display name.</summary>
    private static IEnumerable<string> ScenarioKeys(TestResult result) =>
    [
        Key(BeforeArguments(result.MethodName)),
        Key(result.DisplayName),
        Key(BeforeArguments(result.DisplayName)),
    ];

    private static string BeforeArguments(string name)
    {
        var open = name.IndexOf('(', StringComparison.Ordinal);
        return open < 0 ? name : name[..open];
    }

    private static (IReadOnlyList<string> Namespace, string Feature) SplitClass(string className)
    {
        // Some writers add the assembly: "Namespace.Class, Assembly, Version=...".
        var parts = className.Split(',')[0].Trim().Split('.', '+');
        return parts[^1].EndsWith(ClassSuffix, StringComparison.Ordinal)
            ? (parts[..^1].Select(Key).ToList(), Key(parts[^1][..^ClassSuffix.Length]))
            : ([], "");
    }

    /// <summary>
    /// The generated namespace ends with the feature file's folders. When titles repeat, keep the file whose whole folder
    /// path fits, preferring the longest; anything less certain stays ambiguous.
    /// </summary>
    private static List<(FeatureFile File, ScenarioInfo Scenario)> NarrowByFolder(
        List<(FeatureFile File, ScenarioInfo Scenario)> candidates,
        IReadOnlyList<string> featureNamespace)
    {
        var fits = candidates
            .Select(c => (Candidate: c, Folders: Folders(c.File.Path)))
            .Where(c => c.Folders.Count > 0
                && c.Folders.Count <= featureNamespace.Count
                && c.Folders.SequenceEqual(featureNamespace.Skip(featureNamespace.Count - c.Folders.Count), StringComparer.Ordinal))
            .ToList();
        if (fits.Count == 0)
        {
            return candidates;
        }

        var longest = fits.Max(c => c.Folders.Count);
        return fits.Where(c => c.Folders.Count == longest).Select(c => c.Candidate).ToList();
    }

    /// <summary>Folder names, split at dots too, because a project folder such as "Shop.Specs" gives two namespace parts.</summary>
    private static List<string> Folders(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? [] : path[..slash].Split('/', '.').Select(Key).ToList();
    }
}
