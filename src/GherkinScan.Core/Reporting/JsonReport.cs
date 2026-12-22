using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Core.Reporting;

/// <summary>
/// JSON report (schema version 1). Field order is fixed and all lists are sorted, so identical input gives
/// byte-identical output. The optional <c>timings</c> block is the only part that varies between runs.
/// </summary>
public static class JsonReport
{
    public const int SchemaVersion = 1;

    public static string ToolVersion { get; } =
        typeof(JsonReport).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static string Render(ReportData data)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            Write(w, data);
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void WriteTestRun(Utf8JsonWriter w, TestRunStats run)
    {
        w.WriteStartObject("testRun");

        w.WriteStartObject("results");
        w.WriteNumber("total", run.Results);
        w.WriteNumber("matched", run.Matched);
        w.WriteNumber("unmatched", run.Unmatched);
        w.WriteNumber("ambiguous", run.Ambiguous);
        w.WriteEndObject();

        w.WriteStartObject("scenarios");
        w.WriteNumber("run", run.ScenariosRun);
        w.WriteNumber("passed", run.Passed);
        w.WriteNumber("failed", run.Failed);
        w.WriteNumber("skipped", run.Skipped);
        w.WriteNumber("withoutResult", run.WithoutResult);
        w.WriteEndObject();

        w.WriteStartObject("durationMs");
        w.WriteNumber("tests", run.TestsRun);
        w.WriteNumber("total", run.TotalMs);
        w.WriteNumber("mean", run.MeanMs);
        w.WriteNumber("min", run.MinMs);
        w.WriteNumber("median", run.MedianMs);
        w.WriteNumber("p90", run.P90Ms);
        w.WriteNumber("p95", run.P95Ms);
        w.WriteNumber("p99", run.P99Ms);
        w.WriteNumber("max", run.MaxMs);
        w.WriteStartObject("histogram");
        foreach (var bucket in run.Histogram)
        {
            w.WriteNumber(bucket.Label, bucket.Count);
        }

        w.WriteEndObject();
        w.WriteEndObject();

        Group("withViolations", run.WithViolations);
        Group("withoutViolations", run.WithoutViolations);

        w.WriteStartArray("slowestScenarios");
        foreach (var s in run.SlowestScenarios)
        {
            w.WriteStartObject();
            w.WriteString("path", s.Path);
            w.WriteNumber("line", s.Line);
            w.WriteString("scenario", s.Scenario);
            w.WriteString("outcome", TestRunText.Outcome(s.Outcome));
            w.WriteNumber("runs", s.Runs);
            w.WriteNumber("totalMs", s.TotalMs);
            w.WriteNumber("slowestRunMs", s.SlowestRunMs);
            w.WriteNumber("steps", s.Steps);
            w.WriteNumber("violations", s.Violations);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("slowestFiles");
        foreach (var f in run.SlowestFiles)
        {
            w.WriteStartObject();
            w.WriteString("path", f.Path);
            w.WriteNumber("scenarios", f.Scenarios);
            w.WriteNumber("failed", f.Failed);
            w.WriteNumber("totalMs", f.TotalMs);
            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteEndObject();

        void Group(string name, TimingGroup group)
        {
            w.WriteStartObject(name);
            w.WriteNumber("scenarios", group.Scenarios);
            if (group.MedianMs is { } median)
            {
                w.WriteNumber("medianMs", median);
            }
            else
            {
                w.WriteNull("medianMs");
            }

            w.WriteEndObject();
        }
    }

    private static void Write(Utf8JsonWriter w, ReportData d)
    {
        w.WriteStartObject();
        w.WriteNumber("schemaVersion", SchemaVersion);
        w.WriteString("toolVersion", ToolVersion);

        w.WriteStartObject("summary");
        w.WriteNumber("files", d.Counts.Files);
        w.WriteNumber("scenarios", d.Counts.Scenarios);
        w.WriteNumber("violations", d.Violations.Count);
        w.WriteNumber("violationsPer100Scenarios", d.ViolationsPer100Scenarios);
        w.WriteNumber("scenariosWithViolations", d.ScenariosWithViolations);
        w.WriteNumber("scenariosWithViolationsPercent", d.ScenariosWithViolationsPercent);
        w.WriteNumber("suppressions", d.Suppressions);
        w.WriteNumber("parseErrors", d.ParseErrors.Count);
        w.WriteNumber("duplicatePairsOmitted", d.DuplicatePairsOmitted);
        w.WriteEndObject();

        w.WriteStartObject("stats");
        w.WriteStartObject("counts");
        w.WriteNumber("files", d.Counts.Files);
        w.WriteNumber("features", d.Counts.Features);
        w.WriteNumber("rules", d.Counts.Rules);
        w.WriteNumber("scenarios", d.Counts.Scenarios);
        w.WriteNumber("scenarioOutlines", d.Counts.ScenarioOutlines);
        w.WriteNumber("exampleRows", d.Counts.ExampleRows);
        w.WriteNumber("steps", d.Counts.Steps);
        w.WriteEndObject();

        var steps = d.StepsPerScenario;
        w.WriteStartObject("stepsPerScenario");
        w.WriteNumber("mean", steps.Mean);
        w.WriteNumber("median", steps.Median);
        w.WriteNumber("p95", steps.P95);
        w.WriteNumber("max", steps.Max);
        w.WriteStartObject("histogram");
        foreach (var bucket in steps.Histogram)
        {
            w.WriteNumber(bucket.Label, bucket.Count);
        }

        w.WriteEndObject();
        w.WriteEndObject();

        w.WriteStartArray("tags");
        foreach (var tag in d.Tags)
        {
            w.WriteStartObject();
            w.WriteString("tag", tag.Tag);
            w.WriteNumber("scenarios", tag.Scenarios);
            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteNumber("untaggedScenarios", d.UntaggedScenarios);
        w.WriteStartArray("byRule");
        foreach (var rule in d.ByRule)
        {
            w.WriteStartObject();
            w.WriteString("rule", rule.Rule);
            w.WriteNumber("count", rule.Count);
            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteStartObject("bySeverity");
        w.WriteNumber("error", d.Errors);
        w.WriteNumber("warning", d.Warnings);
        w.WriteNumber("info", d.Info);
        w.WriteEndObject();
        w.WriteEndObject();

        w.WriteStartArray("rules");
        foreach (var rule in d.Rules)
        {
            w.WriteStartObject();
            w.WriteString("id", rule.Id);
            w.WriteString("severity", rule.Severity?.ToName() ?? "off");
            w.WriteString("defaultSeverity", rule.DefaultSeverity.ToName());
            w.WriteString("description", rule.Description);
            w.WriteString("fix", rule.Fix);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("files");
        foreach (var file in d.Files)
        {
            w.WriteStartObject();
            w.WriteString("path", file.Path);
            w.WriteBoolean("parsed", file.Parsed);
            w.WriteNumber("scenarios", file.Scenarios);
            w.WriteNumber("errors", file.Errors);
            w.WriteNumber("warnings", file.Warnings);
            w.WriteNumber("info", file.Info);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("worstFiles");
        foreach (var file in d.WorstFiles)
        {
            w.WriteStartObject();
            w.WriteString("path", file.Path);
            w.WriteNumber("errors", file.Errors);
            w.WriteNumber("warnings", file.Warnings);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("violations");
        foreach (var v in d.Violations)
        {
            w.WriteStartObject();
            w.WriteString("id", v.Id);
            w.WriteString("rule", v.Rule);
            w.WriteString("severity", v.Severity.ToName());
            w.WriteString("path", v.Path);
            w.WriteNumber("line", v.Line);
            w.WriteString("scenario", v.Scenario);
            w.WriteString("message", v.Message);
            if (v.RelatedPath is null)
            {
                w.WriteNull("relatedPath");
            }
            else
            {
                w.WriteString("relatedPath", v.RelatedPath);
            }

            if (v.RelatedLine is { } relatedLine)
            {
                w.WriteNumber("relatedLine", relatedLine);
            }
            else
            {
                w.WriteNull("relatedLine");
            }

            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("parseErrors");
        foreach (var e in d.ParseErrors)
        {
            w.WriteStartObject();
            w.WriteString("path", e.Path);
            w.WriteNumber("line", e.Line);
            w.WriteString("message", e.Message);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        if (d.TestRun is { } run)
        {
            WriteTestRun(w, run);
        }

        if (d.Timings is { } t)
        {
            w.WriteStartObject("timings");
            w.WriteNumber("findMs", t.FindMs);
            w.WriteNumber("parseMs", t.ParseMs);
            w.WriteNumber("rulesMs", t.RulesMs);
            w.WriteNumber("totalMs", t.TotalMs);
            w.WriteString("os", t.Os);
            w.WriteString("runtime", t.Runtime);
            w.WriteString("architecture", t.Architecture);
            w.WriteNumber("processors", t.Processors);
            w.WriteEndObject();
        }

        w.WriteEndObject();
    }
}
