using System.Globalization;
using System.Text.RegularExpressions;

namespace GherkinScan.Core.Rules;

/// <summary>A scenario's place in the scan, used by rules that compare scenarios across files.</summary>
public sealed record ScenarioRef(string Path, ScenarioInfo Scenario);

public sealed record DuplicatePair(ScenarioRef First, ScenarioRef Second, double Similarity);

/// <param name="Pairs">At most maxPairs pairs, the first in (path, line, related path, related line) order.</param>
/// <param name="Omitted">Pairs found beyond maxPairs and not reported.</param>
/// <param name="Suppressed">Pairs where either scenario carries @scan-ignore:GS008.</param>
public sealed record DuplicateResult(IReadOnlyList<DuplicatePair> Pairs, int Omitted, int Suppressed);

/// <summary>
/// GS008: near-duplicate scenarios across all files. Background steps are excluded. Step text is lower-cased and
/// quoted values, numbers and &lt;placeholders&gt; become one token; the resulting step sets are compared with
/// Jaccard similarity. Each pair is reported once, on the scenario that sorts first by (path, line).
/// </summary>
public static partial class DuplicateRule
{
    public const string Id = "GS008";
    public const Severity DefaultSeverity = Severity.Info;
    public const string Description = "Near-duplicate scenarios.";
    public const string Fix = "Merge the scenarios into one (a Scenario Outline if only data differs), or make the behaviour each one tests distinct.";

    private const string Token = "<value>";

    [GeneratedRegex("\"[^\"]*\"|'[^']*'|<[^<>]+>|\\d+(?:[.,]\\d+)*", RegexOptions.CultureInvariant)]
    private static partial Regex Values();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    public static string Normalise(string stepText) =>
        Spaces().Replace(Values().Replace(stepText.ToLowerInvariant(), Token), " ").Trim();

    public const int DefaultMaxPairs = 1000;

    /// <summary>Every pair at or above the threshold, uncapped. For tests and small inputs.</summary>
    public static IReadOnlyList<DuplicatePair> FindPairs(IReadOnlyList<ScenarioRef> scenarios, double threshold) =>
        Find(scenarios, threshold, int.MaxValue, _ => false).Pairs;

    /// <summary>
    /// Finds pairs with similarity at or above <paramref name="threshold"/>. Exact, but avoids comparing every pair:
    /// a size filter plus prefix filtering (two sets reaching the threshold must share one of their rarest tokens).
    /// Keeps only the first <paramref name="maxPairs"/> unsuppressed pairs in sort order, so memory stays bounded
    /// even when many scenarios are identical.
    /// </summary>
    public static DuplicateResult Find(
        IReadOnlyList<ScenarioRef> input,
        double threshold,
        int maxPairs,
        Func<ScenarioRef, bool> isSuppressed)
    {
        // Sort by (path, line) so a pair's position in the output is (lower index, higher index).
        var scenarios = input
            .OrderBy(s => s.Path, StringComparer.Ordinal)
            .ThenBy(s => s.Scenario.Line)
            .ToList();
        var suppressed = scenarios.Select(isSuppressed).ToArray();
        long count = scenarios.Count;

        // Normalised step sets, as integer token IDs.
        var tokenIds = new Dictionary<string, int>(StringComparer.Ordinal);
        var sets = new int[scenarios.Count][];
        for (var i = 0; i < scenarios.Count; i++)
        {
            sets[i] = scenarios[i].Scenario.Steps
                .Select(s => Normalise(s.Text))
                .Distinct(StringComparer.Ordinal)
                .Select(t => tokenIds.TryGetValue(t, out var id) ? id : tokenIds[t] = tokenIds.Count)
                .ToArray();
        }

        // Order each set's tokens rarest first (ties by ID), so prefixes are short and selective.
        var frequency = new int[tokenIds.Count];
        foreach (var set in sets)
        {
            foreach (var token in set)
            {
                frequency[token]++;
            }
        }

        foreach (var set in sets)
        {
            Array.Sort(set, (a, b) => frequency[a] != frequency[b] ? frequency[a].CompareTo(frequency[b]) : a.CompareTo(b));
        }

        // Visit smaller sets first; each probes the index built from sets no larger than itself.
        var order = Enumerable.Range(0, sets.Length)
            .Where(i => sets[i].Length > 0)
            .OrderBy(i => sets[i].Length)
            .ThenBy(i => i)
            .ToArray();
        var index = new Dictionary<int, List<int>>();
        var seen = new HashSet<int>();

        // Max-heap (by negated key) of the smallest keys seen so far; key = lower index * count + higher index.
        var kept = new PriorityQueue<(long Key, double Similarity), long>();
        var found = 0;
        var suppressedPairs = 0;

        foreach (var i in order)
        {
            var set = sets[i];
            var minOtherSize = (int)Math.Ceiling(threshold * set.Length - 1e-9);
            var prefix = set.Length - minOtherSize + 1;
            seen.Clear();

            for (var p = 0; p < prefix && p < set.Length; p++)
            {
                if (!index.TryGetValue(set[p], out var postings))
                {
                    continue;
                }

                foreach (var j in postings)
                {
                    if (sets[j].Length < minOtherSize || !seen.Add(j))
                    {
                        continue;
                    }

                    var similarity = Jaccard(set, sets[j]);
                    if (similarity < threshold - 1e-12)
                    {
                        continue;
                    }

                    if (suppressed[i] || suppressed[j])
                    {
                        suppressedPairs++;
                        continue;
                    }

                    found++;
                    var key = Math.Min(i, j) * count + Math.Max(i, j);
                    if (kept.Count < maxPairs)
                    {
                        kept.Enqueue((key, similarity), -key);
                    }
                    else if (maxPairs > 0 && key < kept.Peek().Key)
                    {
                        kept.DequeueEnqueue((key, similarity), -key);
                    }
                }
            }

            for (var p = 0; p < prefix && p < set.Length; p++)
            {
                if (!index.TryGetValue(set[p], out var postings))
                {
                    index[set[p]] = postings = [];
                }

                postings.Add(i);
            }
        }

        var pairs = kept.UnorderedItems
            .Select(item => item.Element)
            .OrderBy(e => e.Key)
            .Select(e => new DuplicatePair(scenarios[(int)(e.Key / count)], scenarios[(int)(e.Key % count)], e.Similarity))
            .ToList();

        return new DuplicateResult(pairs, found - pairs.Count, suppressedPairs);
    }

    public static string Message(DuplicatePair pair) => string.Create(
        CultureInfo.InvariantCulture,
        $"Near-duplicate of \"{pair.Second.Scenario.Name}\" ({pair.Second.Path}:{pair.Second.Scenario.Line}), similarity {pair.Similarity:0.00}.");

    private static double Jaccard(int[] a, int[] b)
    {
        var smaller = a.Length <= b.Length ? a : b;
        var larger = new HashSet<int>(a.Length <= b.Length ? b : a);
        var shared = smaller.Count(larger.Contains);
        return (double)shared / (a.Length + b.Length - shared);
    }
}
