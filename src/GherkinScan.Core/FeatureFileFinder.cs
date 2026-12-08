namespace GherkinScan.Core;

/// <summary>Finds <c>.feature</c> files under a root folder.</summary>
public static class FeatureFileFinder
{
    private static readonly HashSet<string> SkippedDirectories =
        new(["bin", "obj", ".git", "node_modules"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns paths relative to <paramref name="root"/>, with forward slashes, in ordinal order.
    /// Skips bin, obj, .git and node_modules, and does not follow symbolic links.
    /// </summary>
    public static IReadOnlyList<string> Find(string root)
    {
        var rootInfo = new DirectoryInfo(Path.GetFullPath(root));
        var found = new List<string>();
        var pending = new Stack<DirectoryInfo>();
        pending.Push(rootInfo);

        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            foreach (var entry in dir.EnumerateFileSystemInfos())
            {
                if (entry.LinkTarget is not null)
                {
                    continue;
                }

                if (entry is DirectoryInfo sub)
                {
                    if (!SkippedDirectories.Contains(sub.Name))
                    {
                        pending.Push(sub);
                    }
                }
                else if (entry.Extension.Equals(".feature", StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(ToRelative(rootInfo.FullName, entry.FullName));
                }
            }
        }

        found.Sort(StringComparer.Ordinal);
        return found;
    }

    public static string ToRelative(string root, string fullPath) =>
        Path.GetRelativePath(root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
}
