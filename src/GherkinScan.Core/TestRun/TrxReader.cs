using System.Globalization;
using System.Xml;

namespace GherkinScan.Core.TestRun;

public enum TestOutcome
{
    Skipped,
    Passed,
    Failed,
}

/// <summary>One test result from a TRX file. An outline has one result per example row.</summary>
public sealed record TestResult(string ExecutionId, string ClassName, string MethodName, string DisplayName, TestOutcome Outcome, TimeSpan Duration);

/// <summary>The file cannot be read or is not a valid TRX file.</summary>
public sealed class TrxException(string message) : Exception(message);

/// <summary>
/// Reads test names, durations and outcomes from Visual Studio test result (TRX) files. The file is streamed, because
/// captured output can make it large, and DTDs and external entities are refused.
/// </summary>
public static class TrxReader
{
    private const string Namespace = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    /// <summary>Results from every file. A result that appears more than once (same execution ID) is counted once.</summary>
    public static IReadOnlyList<TestResult> ReadFiles(IEnumerable<string> paths)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<TestResult>();
        foreach (var path in paths)
        {
            try
            {
                using var stream = File.OpenRead(path);
                results.AddRange(Read(stream).Where(r => r.ExecutionId.Length == 0 || seen.Add(r.ExecutionId)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException or TrxException)
            {
                throw new TrxException($"Cannot read TRX file {path}: {ex.Message}");
            }
        }

        return results;
    }

    public static IReadOnlyList<TestResult> Read(Stream stream)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            CheckCharacters = false, // Captured console output may hold control characters.
        };

        using var reader = XmlReader.Create(stream, settings);
        reader.MoveToContent();
        if (reader.LocalName != "TestRun" || reader.NamespaceURI != Namespace)
        {
            throw new TrxException("The root element is not a TRX TestRun.");
        }

        var results = new List<RawResult>();
        var open = new Stack<RawResult>();
        var methods = new Dictionary<string, (string Class, string Method)>(StringComparer.OrdinalIgnoreCase);
        var unitTestId = "";

        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "UnitTestResult")
            {
                Close(open.Pop(), results);
            }
            else if (reader.NodeType == XmlNodeType.Element)
            {
                switch (reader.LocalName)
                {
                    case "UnitTestResult":
                        var result = new RawResult(
                            Attribute(reader, "executionId"),
                            Attribute(reader, "testId"),
                            Attribute(reader, "testName"),
                            Outcome(Attribute(reader, "outcome")),
                            Duration(Attribute(reader, "duration")));
                        if (open.TryPeek(out var parent))
                        {
                            parent.HasInnerResults = true;
                        }

                        if (reader.IsEmptyElement)
                        {
                            Close(result, results);
                        }
                        else
                        {
                            open.Push(result);
                        }

                        break;

                    case "UnitTest":
                        unitTestId = Attribute(reader, "id");
                        break;

                    case "TestMethod":
                        methods[unitTestId] = (Attribute(reader, "className"), Attribute(reader, "name"));
                        break;
                }
            }
        }

        return results.Select(r =>
        {
            var (className, method) = methods.GetValueOrDefault(r.TestId, ("", ""));
            return new TestResult(r.ExecutionId, className, method, r.Name, r.Outcome, r.Duration);
        }).ToList();
    }

    /// <summary>A data-driven parent repeats the time of its inner results, so only the inner ones are kept.</summary>
    private static void Close(RawResult result, List<RawResult> results)
    {
        if (!result.HasInnerResults)
        {
            results.Add(result);
        }
    }

    private static string Attribute(XmlReader reader, string name) => reader.GetAttribute(name) ?? "";

    private static TestOutcome Outcome(string value) => value switch
    {
        "Passed" or "PassedButRunAborted" or "Warning" or "Completed" => TestOutcome.Passed,
        "Failed" or "Error" or "Timeout" or "Aborted" => TestOutcome.Failed,
        _ => TestOutcome.Skipped, // NotExecuted, Inconclusive, Pending and similar
    };

    /// <summary>Skipped tests may have no duration.</summary>
    private static TimeSpan Duration(string value)
    {
        if (value.Length == 0)
        {
            return TimeSpan.Zero;
        }

        return TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var duration) && duration >= TimeSpan.Zero
            ? duration
            : throw new TrxException($"Invalid duration \"{value}\".");
    }

    private sealed class RawResult(string executionId, string testId, string name, TestOutcome outcome, TimeSpan duration)
    {
        public string ExecutionId { get; } = executionId;

        public string TestId { get; } = testId;

        public string Name { get; } = name;

        public TestOutcome Outcome { get; } = outcome;

        public TimeSpan Duration { get; } = duration;

        public bool HasInnerResults { get; set; }
    }
}
