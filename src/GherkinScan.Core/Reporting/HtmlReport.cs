using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GherkinScan.Core.Rules;
using GherkinScan.Core.TestRun;

namespace GherkinScan.Core.Reporting;

/// <summary>
/// A single, self-contained HTML page: summary cards, SVG charts, a filterable and sortable violations table with
/// the scenario text, and reference tables. No external resources. Every value taken from the scanned files is
/// HTML-escaped, and a Content-Security-Policy allows only this page's own script and style (by hash), so injected
/// markup cannot run. Deterministic: same input, same bytes.
/// </summary>
public static class HtmlReport
{
    public const int MaxRows = 1000;
    public const int MaxTableFiles = 50;
    private const int ChartWidth = 640;
    private const int LabelWidth = 200;
    private const int BarArea = 380;
    private const int RowHeight = 24;
    private const int MaxLabel = 32;

    private const string Css = """
        :root { color-scheme: light dark; --bg: #ffffff; --fg: #1f2328; --muted: #59636e; --line: #d1d9e0; --card: #f6f8fa;
          --error: #cf222e; --warning: #bf8700; --info: #0969da; --bar: #8250df; --code: #f6f8fa; }
        @media (prefers-color-scheme: dark) { :root { --bg: #0d1117; --fg: #e6edf3; --muted: #9198a1; --line: #3d444d; --card: #151b23;
          --error: #f85149; --warning: #d29922; --info: #4493f8; --bar: #ab7df8; --code: #151b23; } }
        * { box-sizing: border-box; }
        body { margin: 0; background: var(--bg); color: var(--fg); font: 14px/1.5 system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; }
        header, main, footer { max-width: 1200px; margin: 0 auto; padding: 0 24px; }
        header { padding-top: 24px; }
        h1 { font-size: 24px; margin: 0 0 4px; }
        h2 { font-size: 18px; margin: 32px 0 12px; padding-bottom: 6px; border-bottom: 1px solid var(--line); }
        h3 { font-size: 15px; margin: 20px 0 8px; }
        .muted, footer { color: var(--muted); }
        footer { padding-top: 24px; padding-bottom: 32px; font-size: 12px; }
        h3.group { font-size: 12px; font-weight: 600; text-transform: uppercase; letter-spacing: 0.06em; color: var(--muted); margin: 20px 0 8px; }
        .cards { display: grid; gap: 12px; } .cards > * { min-width: 0; }
        .cards-3 { grid-template-columns: repeat(3, 1fr); } .cards-2 { grid-template-columns: repeat(2, 1fr); }
        .cards-1 { grid-template-columns: 1fr; } .cards-side { grid-template-columns: 3fr 1fr; }
        @media (max-width: 600px) { .cards-3, .cards-2, .cards-side { grid-template-columns: 1fr; } }
        .summary-top { display: grid; grid-template-columns: 3fr 2fr; gap: 0 12px; }
        @media (max-width: 900px) { .summary-top { grid-template-columns: 1fr; } }
        .card { background: var(--card); border: 1px solid var(--line); border-radius: 8px; padding: 8px 12px; }
        .card .value { font-size: 20px; font-weight: 600; line-height: 1.3; font-variant-numeric: tabular-nums; }
        .card .label { color: var(--muted); font-size: 12px; }
        .card .sub { color: var(--muted); font-size: 12px; font-weight: 400; margin-left: 6px; }
        .card.inline { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; }
        .card.inline .total { display: flex; align-items: baseline; gap: 6px; white-space: nowrap; }
        .caption { margin: 8px 0 0; font-size: 13px; }
        .status { margin: 16px 0 0; font-size: 12px; }
        svg.sevbar { display: block; flex: 1 1 200px; width: 120px; min-width: 120px; height: 12px; border-radius: 6px; }
        rect.empty { fill: var(--line); }
        .legend { display: flex; flex-wrap: wrap; gap: 4px 20px; margin: 0; padding: 0; list-style: none; font-size: 13px; font-variant-numeric: tabular-nums; }
        .swatch { display: inline-block; width: 10px; height: 10px; border-radius: 2px; margin-right: 6px; }
        .swatch.error { background: var(--error); } .swatch.warning { background: var(--warning); } .swatch.info { background: var(--info); }
        .card.error .value { color: var(--error); } .card.warning .value { color: var(--warning); } .card.info .value { color: var(--info); }
        .charts { display: grid; grid-template-columns: repeat(auto-fit, minmax(420px, 1fr)); gap: 24px; }
        svg.chart { width: 100%; height: auto; }
        svg text { fill: var(--fg); font-size: 12px; } svg text.value { fill: var(--muted); }
        rect.bar { fill: var(--bar); } rect.error { fill: var(--error); } rect.warning { fill: var(--warning); } rect.info { fill: var(--info); }
        table { border-collapse: collapse; width: 100%; font-size: 13px; }
        th, td { text-align: left; padding: 6px 8px; border-bottom: 1px solid var(--line); vertical-align: top; }
        th { background: var(--card); position: sticky; top: 0; }
        td.num, th.num { text-align: right; font-variant-numeric: tabular-nums; }
        th button { all: unset; cursor: pointer; font-weight: 600; }
        th button:focus-visible { outline: 2px solid var(--info); }
        th[aria-sort="ascending"] button::after { content: " \25B2"; } th[aria-sort="descending"] button::after { content: " \25BC"; }
        .sev { display: inline-block; padding: 0 6px; border-radius: 10px; font-size: 12px; border: 1px solid currentColor; }
        .sev-error { color: var(--error); } .sev-warning { color: var(--warning); } .sev-info { color: var(--info); }
        code, pre { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 12px; }
        pre { background: var(--code); border: 1px solid var(--line); border-radius: 6px; padding: 8px; overflow-x: auto; margin: 6px 0; }
        details summary { cursor: pointer; }
        .filters { display: flex; flex-wrap: wrap; gap: 12px; align-items: end; margin-bottom: 12px; }
        .filters label { display: flex; flex-direction: column; font-size: 12px; color: var(--muted); }
        .filters select, .filters input { font: inherit; color: var(--fg); background: var(--bg); border: 1px solid var(--line); border-radius: 6px; padding: 4px 8px; min-width: 160px; }
        .zero { color: var(--muted); }
        .note { background: var(--card); border-left: 3px solid var(--warning); padding: 8px 12px; }
        .tip { position: fixed; z-index: 10; max-width: 340px; padding: 6px 8px; border-radius: 6px; background: var(--fg); color: var(--bg);
          font-size: 12px; line-height: 1.4; pointer-events: none; box-shadow: 0 2px 8px rgba(0, 0, 0, 0.25); }
        """;

    private const string Script = """
        (function () {
          // Chart tooltips: native SVG <title> tooltips are slow or missing in some browsers, so show them at once.
          // Without script the <title> elements stay and the browser's own tooltips still work.
          var tip = document.createElement('div');
          tip.className = 'tip';
          tip.setAttribute('role', 'tooltip');
          tip.hidden = true;
          document.body.appendChild(tip);
          Array.prototype.forEach.call(document.querySelectorAll('svg title'), function (title) {
            title.parentNode.setAttribute('data-tip', title.textContent);
            title.parentNode.removeChild(title);
          });
          document.addEventListener('mousemove', function (e) {
            var el = e.target && e.target.closest ? e.target.closest('[data-tip]') : null;
            if (!el) { tip.hidden = true; return; }
            tip.textContent = el.getAttribute('data-tip');
            tip.hidden = false;
            var x = e.clientX + 12, y = e.clientY + 16;
            if (x + tip.offsetWidth > window.innerWidth - 8) { x = Math.max(8, e.clientX - tip.offsetWidth - 12); }
            if (y + tip.offsetHeight > window.innerHeight - 8) { y = e.clientY - tip.offsetHeight - 12; }
            tip.style.left = x + 'px';
            tip.style.top = y + 'px';
          });
          document.addEventListener('mouseleave', function () { tip.hidden = true; });
          window.addEventListener('scroll', function () { tip.hidden = true; }, { passive: true });
        })();

        (function () {
          var table = document.getElementById('v-table');
          if (!table) { return; }
          var body = table.tBodies[0];
          var rows = Array.prototype.slice.call(body.rows);
          var rule = document.getElementById('f-rule');
          var sev = document.getElementById('f-sev');
          var text = document.getElementById('f-text');
          var count = document.getElementById('f-count');
          document.getElementById('filters').hidden = false;

          function apply() {
            var r = rule.value, s = sev.value, t = text.value.trim().toLowerCase(), shown = 0;
            rows.forEach(function (row) {
              var ok = (!r || row.dataset.rule === r) && (!s || row.dataset.sev === s) &&
                (!t || row.textContent.toLowerCase().indexOf(t) >= 0);
              row.hidden = !ok;
              if (ok) { shown++; }
            });
            count.textContent = shown + ' of ' + rows.length + ' shown';
          }

          rule.addEventListener('change', apply);
          sev.addEventListener('change', apply);
          text.addEventListener('input', apply);

          var current = null, dir = 1;
          Array.prototype.forEach.call(table.querySelectorAll('th button[data-sort]'), function (button) {
            button.addEventListener('click', function () {
              var key = button.dataset.sort, numeric = button.dataset.type === 'number';
              dir = current === key ? -dir : 1;
              current = key;
              rows.sort(function (a, b) {
                var x = a.dataset[key], y = b.dataset[key];
                var c = numeric ? Number(x) - Number(y) : (x < y ? -1 : x > y ? 1 : 0);
                return c * dir || Number(a.dataset.index) - Number(b.dataset.index);
              });
              rows.forEach(function (row) { body.appendChild(row); });
              Array.prototype.forEach.call(table.querySelectorAll('th'), function (th) { th.removeAttribute('aria-sort'); });
              button.parentNode.setAttribute('aria-sort', dir === 1 ? 'ascending' : 'descending');
            });
          });

          apply();
        })();
        """;

    public static string Render(ReportData d, ScanResult scan)
    {
        var css = Normalise(Css);
        var script = Normalise(Script);
        var text = new ScenarioText(scan);
        var sb = new StringBuilder();

        L(sb, "<!doctype html>");
        L(sb, "<html lang=\"en\">");
        L(sb, "<head>");
        L(sb, "<meta charset=\"utf-8\">");
        L(sb, "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        L(sb, $"<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src '{Hash(css)}'; script-src '{Hash(script)}'\">");
        L(sb, "<title>Gherkin scan report</title>");
        sb.Append("<style>").Append(css).Append("</style>\n");
        L(sb, "</head>");
        L(sb, "<body>");
        L(sb, "<header>");
        L(sb, "<h1>Gherkin scan report</h1>");
        L(sb, $"<p class=\"muted\">gherkin-scan {E(JsonReport.ToolVersion)}. Scenario text in this report is copied from the scanned files and shown as data.</p>");
        L(sb, "</header>");
        L(sb, "<main>");

        Summary(sb, d);
        Charts(sb, d);
        TestRun(sb, d);
        Violations(sb, d, text);
        RuleFileTable(sb, d);
        RulesTable(sb, d);
        Tags(sb, d);
        ParseErrors(sb, d);
        Timings(sb, d);

        L(sb, "</main>");
        L(sb, "<footer>Generated by gherkin-scan. The same input always gives the same report; the JSON format has the full data.</footer>");
        sb.Append("<script>").Append(script).Append("</script>\n");
        L(sb, "</body>");
        L(sb, "</html>");
        return sb.ToString();
    }

    private static void Summary(StringBuilder sb, ReportData d)
    {
        var c = d.Counts;
        L(sb, "<section aria-labelledby=\"summary\">");
        L(sb, "<h2 id=\"summary\">Summary</h2>");

        L(sb, "<div class=\"summary-top\">");
        L(sb, "<div>");
        L(sb, "<h3 class=\"group\">Suite size</h3>");
        L(sb, "<div class=\"cards cards-3\">");
        Card(sb, "Files", N(c.Files));
        Card(sb, "Scenarios", N(c.Scenarios));
        Card(sb, "Steps", N(c.Steps));
        L(sb, "</div>");
        L(sb, $"<p class=\"muted caption\">{Count(c.Features, "feature")}, {N(c.Rules)} <code>Rule:</code> {(c.Rules == 1 ? "block" : "blocks")}, {Count(c.ScenarioOutlines, "scenario outline")} with {Count(c.ExampleRows, "example row")}, {N(d.UntaggedScenarios)} untagged {(d.UntaggedScenarios == 1 ? "scenario" : "scenarios")}.</p>");
        L(sb, "</div>");

        L(sb, "<div>");
        L(sb, "<h3 class=\"group\">Quality</h3>");
        L(sb, "<div class=\"cards cards-2\">");
        L(sb, $"<div class=\"card\"><div class=\"value\">{Decimal(d.ViolationsPer100Scenarios)}</div><div class=\"label\">Violations per 100 scenarios</div></div>");
        L(sb, $"<div class=\"card\"><div class=\"value\">{Decimal(d.ScenariosWithViolationsPercent)}%<span class=\"sub\">{N(d.ScenariosWithViolations)} of {N(c.Scenarios)}</span></div><div class=\"label\">Scenarios with violations</div></div>");
        L(sb, "</div>");
        L(sb, "</div>");
        L(sb, "</div>");

        var parseErrors = d.ParseErrors.Count;
        L(sb, "<h3 class=\"group\">Violations</h3>");
        L(sb, $"<div class=\"cards {(parseErrors > 0 ? "cards-side" : "cards-1")}\">");
        L(sb, "<div class=\"card inline\">");
        L(sb, $"<div class=\"total\"><span class=\"value\">{N(d.Violations.Count)}</span><span class=\"label\">{(d.Violations.Count == 1 ? "violation" : "violations")}</span></div>");
        SeverityBar(sb, d);
        L(sb, "<ul class=\"legend\">");
        L(sb, $"<li><span class=\"swatch error\"></span>{Count(d.Errors, "error")}</li>");
        L(sb, $"<li><span class=\"swatch warning\"></span>{Count(d.Warnings, "warning")}</li>");
        L(sb, $"<li><span class=\"swatch info\"></span>{N(d.Info)} info</li>");
        L(sb, "</ul>");
        L(sb, "</div>");
        if (parseErrors > 0)
        {
            Card(sb, parseErrors == 1 ? "Parse error" : "Parse errors", N(parseErrors), "error");
        }

        L(sb, "</div>");

        var status = new List<string> { $"{N(d.Suppressions)} suppressed" };
        if (parseErrors == 0)
        {
            status.Add("0 parse errors");
        }

        status.Add(Count(d.DuplicatePairsOmitted, "near-duplicate pair") + " omitted");
        L(sb, $"<p class=\"muted status\">{string.Join(" · ", status)}</p>");
        if (d.DuplicatePairsOmitted > 0)
        {
            L(sb, Inv($"<p class=\"note\">{d.DuplicatePairsOmitted} more near-duplicate pairs (GS008) were found but not reported; raise <code>maxPairs</code> in the config to see them.</p>"));
        }

        L(sb, "</section>");
    }

    /// <summary>One bar split into errors, warnings and info. Integer widths on a 1000-unit scale keep output identical everywhere.</summary>
    private static void SeverityBar(StringBuilder sb, ReportData d)
    {
        const int Scale = 1000;
        var total = d.Errors + d.Warnings + d.Info;
        L(sb, $"<svg class=\"sevbar\" viewBox=\"0 0 {Scale} 12\" preserveAspectRatio=\"none\" role=\"img\" aria-label=\"{Count(d.Errors, "error")}, {Count(d.Warnings, "warning")}, {N(d.Info)} info\">");
        if (total == 0)
        {
            L(sb, $"<rect x=\"0\" y=\"0\" width=\"{Scale}\" height=\"12\" class=\"empty\"><title>No violations</title></rect>");
        }
        else
        {
            var running = 0;
            foreach (var (value, cls, name) in new[] { (d.Errors, "error", Count(d.Errors, "error")), (d.Warnings, "warning", Count(d.Warnings, "warning")), (d.Info, "info", N(d.Info) + " info") })
            {
                var start = running * Scale / total;
                running += value;
                var width = running * Scale / total - start;
                if (value > 0)
                {
                    L(sb, $"<rect x=\"{N(start)}\" y=\"0\" width=\"{N(Math.Max(1, width))}\" height=\"12\" class=\"{cls}\"><title>{name}</title></rect>");
                }
            }
        }

        L(sb, "</svg>");
    }

    /// <summary>"1 error", "2 errors": the count with the noun made plural by adding s.</summary>
    internal static string Count(int value, string noun) => N(value) + " " + (value == 1 ? noun : noun + "s");

    private static string Decimal(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static void Charts(StringBuilder sb, ReportData d)
    {
        L(sb, "<section aria-labelledby=\"charts\">");
        L(sb, "<h2 id=\"charts\">Charts</h2>");
        L(sb, "<div class=\"charts\">");

        if (d.ByRule.Count > 0)
        {
            var rules = d.Rules.ToDictionary(r => r.Id, StringComparer.Ordinal);
            L(sb, "<div>");
            L(sb, "<h3>Violations by rule</h3>");
            BarChart(
                sb,
                "Violations by rule",
                d.ByRule.Select(r =>
                {
                    var rule = rules[r.Rule];
                    var severity = rule.Severity?.ToName() ?? "bar";
                    var tooltip = Inv($"{r.Rule} ({severity}): {rule.Description} {r.Count} {(r.Count == 1 ? "violation" : "violations")}.");
                    return new Bar(r.Rule, [(r.Count, severity)], tooltip);
                }).ToList(),
                legend: false);
            L(sb, "</div>");
        }

        if (d.WorstFiles.Count > 0)
        {
            L(sb, "<div>");
            L(sb, "<h3>Worst files (errors and warnings)</h3>");
            BarChart(sb, "Worst files by errors and warnings", d.WorstFiles.Select(f => new Bar(f.Path, [(f.Errors, "error"), (f.Warnings, "warning")])).ToList(), legend: true);
            L(sb, "</div>");
        }

        var steps = d.StepsPerScenario;
        L(sb, "<div>");
        L(sb, "<h3>Steps per scenario</h3>");
        L(sb, Inv($"<p class=\"muted\">Excluding Background: mean {steps.Mean:0.00}, median {steps.Median:0.##}, 95th percentile {steps.P95}, max {steps.Max}.</p>"));
        BarChart(sb, "Scenarios by step count", steps.Histogram.Select(b => new Bar(b.Label, [(b.Count, "bar")])).ToList(), legend: false);
        L(sb, "</div>");

        if (d.TestRun is { ScenariosRun: > 0 } run)
        {
            L(sb, "<div>");
            L(sb, "<h3>Test durations</h3>");
            L(sb, $"<p class=\"muted\">{Count(run.TestsRun, "test")}, counting each outline row: min {TestRunText.Duration(run.MinMs)}, median {TestRunText.Duration(run.MedianMs)}, P90 {TestRunText.Duration(run.P90Ms)}, P95 {TestRunText.Duration(run.P95Ms)}, P99 {TestRunText.Duration(run.P99Ms)}, max {TestRunText.Duration(run.MaxMs)}. Ranges can differ in width.</p>");
            BarChart(sb, "Tests by duration", run.Histogram.Select(b => new Bar(b.Label, [(b.Count, "bar")], $"{b.Label}: {Count(b.Count, "test")}")).ToList(), legend: false);
            L(sb, "</div>");
        }

        L(sb, "</div>");
        L(sb, "</section>");
    }

    /// <param name="Tooltip">Hover text for the label and bar; defaults to the label, and to the label and value for the bar.</param>
    private sealed record Bar(string Label, IReadOnlyList<(int Value, string Class)> Segments, string? Tooltip = null)
    {
        public int Total => Segments.Sum(s => s.Value);
    }

    /// <summary>Horizontal bars, stacked when a bar has several segments. Integer scaling keeps output identical everywhere.</summary>
    private static void BarChart(StringBuilder sb, string title, IReadOnlyList<Bar> bars, bool legend)
    {
        var top = legend ? RowHeight : 0;
        var height = top + bars.Count * RowHeight + 4;
        var max = Math.Max(1, bars.Max(b => b.Total));

        L(sb, Inv($"<svg class=\"chart\" viewBox=\"0 0 {ChartWidth} {height}\" role=\"img\" aria-label=\"{E(title)}\">"));
        if (legend)
        {
            L(sb, Inv($"<rect x=\"{LabelWidth + 10}\" y=\"4\" width=\"12\" height=\"12\" class=\"error\"/><text x=\"{LabelWidth + 28}\" y=\"14\">errors</text>"));
            L(sb, Inv($"<rect x=\"{LabelWidth + 90}\" y=\"4\" width=\"12\" height=\"12\" class=\"warning\"/><text x=\"{LabelWidth + 108}\" y=\"14\">warnings</text>"));
        }

        for (var i = 0; i < bars.Count; i++)
        {
            var bar = bars[i];
            var y = top + i * RowHeight + 4;
            L(sb, Inv($"<text x=\"{LabelWidth}\" y=\"{y + 13}\" text-anchor=\"end\"><title>{E(bar.Tooltip ?? bar.Label)}</title>{E(Shorten(bar.Label))}</text>"));

            var x = LabelWidth + 10;
            var running = 0;
            foreach (var (value, cls) in bar.Segments)
            {
                var start = running * BarArea / max;
                running += value;
                var width = running * BarArea / max - start;
                if (value > 0)
                {
                    width = Math.Max(1, width);
                    L(sb, Inv($"<rect x=\"{x + start}\" y=\"{y}\" width=\"{width}\" height=\"16\" rx=\"2\" class=\"{cls}\"><title>{E(bar.Tooltip ?? $"{bar.Label}: {value}")}</title></rect>"));
                }
            }

            var end = x + Math.Max(running * BarArea / max, running > 0 ? 1 : 0);
            L(sb, Inv($"<text x=\"{end + 6}\" y=\"{y + 13}\" class=\"value\">{bar.Total}</text>"));
        }

        L(sb, "</svg>");
    }

    private static void TestRun(StringBuilder sb, ReportData d)
    {
        if (d.TestRun is not { } run)
        {
            return;
        }

        L(sb, "<section aria-labelledby=\"test-run\">");
        L(sb, "<h2 id=\"test-run\">Test run</h2>");
        L(sb, $"<p>{E(TestRunText.Results(run))} {E(TestRunText.Scenarios(run, d.Counts.Scenarios))}</p>");
        if (run.ScenariosRun == 0)
        {
            L(sb, "</section>");
            return;
        }

        L(sb, "<div class=\"cards cards-3\">");
        Card(sb, "Total test time", TestRunText.Duration(run.TotalMs));
        Card(sb, "Median test", TestRunText.Duration(run.MedianMs));
        Card(sb, "95th percentile", TestRunText.Duration(run.P95Ms));
        L(sb, "</div>");
        L(sb, $"<p class=\"muted caption\">{Count(run.TestsRun, "test")}: mean {TestRunText.Duration(run.MeanMs)}, min {TestRunText.Duration(run.MinMs)}, P90 {TestRunText.Duration(run.P90Ms)}, P99 {TestRunText.Duration(run.P99Ms)}, max {TestRunText.Duration(run.MaxMs)}. {E(TestRunText.DurationNote)}</p>");
        L(sb, $"<p>{E(TestRunText.Comparison(run))} <span class=\"muted\">{E(TestRunText.ComparisonNote)}</span></p>");

        L(sb, "<h3>Slowest scenarios</h3>");
        L(sb, "<table>");
        L(sb, "<thead><tr><th>Scenario</th><th>Location</th><th>Outcome</th><th class=\"num\">Time</th><th class=\"num\">Runs</th><th class=\"num\">Slowest run</th><th class=\"num\">Steps</th><th class=\"num\">Violations</th></tr></thead>");
        L(sb, "<tbody>");
        foreach (var s in run.SlowestScenarios)
        {
            var outcome = s.Outcome == TestOutcome.Failed ? "<span class=\"sev sev-error\">failed</span>" : TestRunText.Outcome(s.Outcome);
            L(sb, $"<tr><td>{E(s.Scenario)}</td><td><code>{E(s.Path)}:{N(s.Line)}</code></td><td>{outcome}</td><td class=\"num\">{TestRunText.Duration(s.TotalMs)}</td><td class=\"num\">{N(s.Runs)}</td><td class=\"num\">{TestRunText.Duration(s.SlowestRunMs)}</td><td class=\"num\">{N(s.Steps)}</td><td class=\"num\">{N(s.Violations)}</td></tr>");
        }

        L(sb, "</tbody>");
        L(sb, "</table>");

        L(sb, "<h3>Slowest files</h3>");
        L(sb, "<table>");
        L(sb, "<thead><tr><th>File</th><th class=\"num\">Time</th><th class=\"num\">Scenarios run</th><th class=\"num\">Failed</th></tr></thead>");
        L(sb, "<tbody>");
        foreach (var f in run.SlowestFiles)
        {
            L(sb, $"<tr><td><code>{E(f.Path)}</code></td><td class=\"num\">{TestRunText.Duration(f.TotalMs)}</td><td class=\"num\">{N(f.Scenarios)}</td><td class=\"num\">{N(f.Failed)}</td></tr>");
        }

        L(sb, "</tbody>");
        L(sb, "</table>");
        L(sb, "</section>");
    }

    private static void Violations(StringBuilder sb, ReportData d, ScenarioText text)
    {
        L(sb, "<section aria-labelledby=\"violations\">");
        L(sb, "<h2 id=\"violations\">Violations</h2>");
        if (d.Violations.Count == 0)
        {
            L(sb, "<p>No violations.</p>");
            L(sb, "</section>");
            return;
        }

        var rules = d.Rules.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var shown = d.Violations.Take(MaxRows).ToList();

        // Hidden until the script runs, so a page without JavaScript shows no controls that do nothing.
        L(sb, "<div class=\"filters\" id=\"filters\" hidden>");
        L(sb, "<label>Rule<select id=\"f-rule\"><option value=\"\">All rules</option>");
        foreach (var rule in d.ByRule)
        {
            L(sb, Inv($"<option value=\"{E(rule.Rule)}\">{E(rule.Rule)} ({rule.Count})</option>"));
        }

        L(sb, "</select></label>");
        L(sb, "<label>Severity<select id=\"f-sev\"><option value=\"\">All severities</option>");
        foreach (var (name, count) in new[] { ("error", d.Errors), ("warning", d.Warnings), ("info", d.Info) }.Where(s => s.Item2 > 0))
        {
            L(sb, Inv($"<option value=\"{name}\">{name} ({count})</option>"));
        }

        L(sb, "</select></label>");
        L(sb, "<label>Search<input id=\"f-text\" type=\"search\" placeholder=\"File, scenario or message\"></label>");
        L(sb, Inv($"<span id=\"f-count\" class=\"muted\" aria-live=\"polite\">{shown.Count} of {shown.Count} shown</span>"));
        L(sb, "</div>");

        if (shown.Count < d.Violations.Count)
        {
            L(sb, Inv($"<p class=\"note\">Showing the first {shown.Count} of {d.Violations.Count} violations. The JSON report has them all.</p>"));
        }

        L(sb, "<table id=\"v-table\">");
        L(sb, "<thead><tr>"
            + "<th><button type=\"button\" data-sort=\"path\">File</button></th>"
            + "<th class=\"num\"><button type=\"button\" data-sort=\"line\" data-type=\"number\">Line</button></th>"
            + "<th><button type=\"button\" data-sort=\"rule\">Rule</button></th>"
            + "<th><button type=\"button\" data-sort=\"rank\" data-type=\"number\">Severity</button></th>"
            + "<th><button type=\"button\" data-sort=\"scenario\">Scenario</button></th>"
            + "<th>Problem (expand for fix and scenario)</th></tr></thead>");
        L(sb, "<tbody>");

        for (var i = 0; i < shown.Count; i++)
        {
            var v = shown[i];
            var severity = v.Severity.ToName();
            sb.Append(Inv($"<tr data-index=\"{i}\" data-path=\"{E(v.Path)}\" data-line=\"{v.Line}\" data-rule=\"{E(v.Rule)}\" data-sev=\"{severity}\" data-rank=\"{(int)v.Severity}\" data-scenario=\"{E(v.Scenario)}\">"));
            sb.Append(Inv($"<td><code>{E(v.Path)}</code></td><td class=\"num\">{v.Line}</td><td>{E(v.Rule)}</td>"));
            sb.Append(Inv($"<td><span class=\"sev sev-{severity}\">{severity}</span></td><td>{E(v.Scenario)}</td>"));
            sb.Append("<td><details><summary>").Append(E(v.Message)).Append("</summary>");
            sb.Append("<p><strong>Fix:</strong> ").Append(E(rules[v.Rule].Fix)).Append("</p>");
            if (v.RelatedPath is not null)
            {
                sb.Append(Inv($"<p>Other scenario: <code>{E(v.RelatedPath)}:{v.RelatedLine}</code></p>"));
            }

            if (text.For(v) is { } scenario)
            {
                sb.Append("<pre><code>").Append(E(ScenarioText.Gherkin(scenario))).Append("</code></pre>");
            }

            if (text.Related(v) is { } related)
            {
                sb.Append("<pre><code>").Append(E(ScenarioText.Gherkin(related))).Append("</code></pre>");
            }

            sb.Append("<p class=\"muted\">ID: <code>").Append(E(v.Id)).Append("</code></p>");
            sb.Append("</details></td></tr>\n");
        }

        L(sb, "</tbody>");
        L(sb, "</table>");
        L(sb, "</section>");
    }

    private static void RuleFileTable(StringBuilder sb, ReportData d)
    {
        var files = d.Files
            .Where(f => f.Errors + f.Warnings + f.Info > 0)
            .OrderByDescending(f => f.Errors)
            .ThenByDescending(f => f.Warnings)
            .ThenByDescending(f => f.Info)
            .ThenBy(f => f.Path, StringComparer.Ordinal)
            .ToList();
        if (files.Count == 0)
        {
            return;
        }

        var rules = d.ByRule.Select(r => r.Rule).ToList();
        var counts = d.Violations.GroupBy(v => (v.Path, v.Rule)).ToDictionary(g => g.Key, g => g.Count());

        L(sb, "<section aria-labelledby=\"by-file\">");
        L(sb, "<h2 id=\"by-file\">Violations by file and rule</h2>");
        L(sb, "<table>");
        L(sb, "<thead><tr><th>File</th>" + string.Concat(rules.Select(r => $"<th class=\"num\">{E(r)}</th>")) + "<th class=\"num\">Total</th></tr></thead>");
        L(sb, "<tbody>");
        foreach (var file in files.Take(MaxTableFiles))
        {
            var cells = rules.Select(r => counts.TryGetValue((file.Path, r), out var n)
                ? $"<td class=\"num\">{N(n)}</td>"
                : "<td class=\"num zero\">·</td>");
            L(sb, $"<tr><td><code>{E(file.Path)}</code></td>{string.Concat(cells)}<td class=\"num\">{N(file.Errors + file.Warnings + file.Info)}</td></tr>");
        }

        L(sb, "</tbody>");
        L(sb, "</table>");
        if (files.Count > MaxTableFiles)
        {
            L(sb, Inv($"<p class=\"muted\">{files.Count - MaxTableFiles} more files with violations are not shown; see the JSON report.</p>"));
        }

        L(sb, "</section>");
    }

    private static void RulesTable(StringBuilder sb, ReportData d)
    {
        var counts = d.ByRule.ToDictionary(r => r.Rule, r => r.Count, StringComparer.Ordinal);
        L(sb, "<section aria-labelledby=\"rules\">");
        L(sb, "<h2 id=\"rules\">Rules</h2>");
        L(sb, "<table>");
        L(sb, "<thead><tr><th>Rule</th><th>Severity</th><th class=\"num\">Violations</th><th>Description</th><th>Fix</th></tr></thead>");
        L(sb, "<tbody>");
        foreach (var rule in d.Rules)
        {
            var severity = rule.Severity?.ToName() ?? "off";
            var badge = rule.Severity is null ? "<span class=\"muted\">off</span>" : $"<span class=\"sev sev-{severity}\">{severity}</span>";
            L(sb, $"<tr><td>{E(rule.Id)}</td><td>{badge}</td><td class=\"num\">{N(counts.GetValueOrDefault(rule.Id))}</td><td>{E(rule.Description)}</td><td>{E(rule.Fix)}</td></tr>");
        }

        L(sb, "</tbody>");
        L(sb, "</table>");
        L(sb, "</section>");
    }

    private static void Tags(StringBuilder sb, ReportData d)
    {
        L(sb, "<section aria-labelledby=\"tags\">");
        L(sb, "<h2 id=\"tags\">Tags</h2>");
        L(sb, Inv($"<p class=\"muted\">{d.Tags.Count} distinct tags; {d.UntaggedScenarios} scenarios have no tags (inherited tags count).</p>"));
        if (d.Tags.Count > 0)
        {
            L(sb, "<table>");
            L(sb, "<thead><tr><th>Tag</th><th class=\"num\">Scenarios</th></tr></thead>");
            L(sb, "<tbody>");
            foreach (var tag in d.Tags)
            {
                L(sb, $"<tr><td><code>{E(tag.Tag)}</code></td><td class=\"num\">{N(tag.Scenarios)}</td></tr>");
            }

            L(sb, "</tbody>");
            L(sb, "</table>");
        }

        L(sb, "</section>");
    }

    private static void ParseErrors(StringBuilder sb, ReportData d)
    {
        if (d.ParseErrors.Count == 0)
        {
            return;
        }

        L(sb, "<section aria-labelledby=\"parse-errors\">");
        L(sb, "<h2 id=\"parse-errors\">Parse errors</h2>");
        L(sb, "<table>");
        L(sb, "<thead><tr><th>File</th><th class=\"num\">Line</th><th>Message</th></tr></thead>");
        L(sb, "<tbody>");
        foreach (var e in d.ParseErrors)
        {
            L(sb, $"<tr><td><code>{E(e.Path)}</code></td><td class=\"num\">{N(e.Line)}</td><td>{E(e.Message)}</td></tr>");
        }

        L(sb, "</tbody>");
        L(sb, "</table>");
        L(sb, "</section>");
    }

    private static void Timings(StringBuilder sb, ReportData d)
    {
        if (d.Timings is not { } t)
        {
            return;
        }

        L(sb, "<section aria-labelledby=\"timings\">");
        L(sb, "<h2 id=\"timings\">Timings</h2>");
        L(sb, Inv($"<p>Find {t.FindMs:0.0} ms, parse {t.ParseMs:0.0} ms, rules {t.RulesMs:0.0} ms, total {t.TotalMs:0.0} ms.</p>"));
        L(sb, Inv($"<p class=\"muted\">{E(t.Os)}, {E(t.Runtime)}, {E(t.Architecture)}, {t.Processors} processors.</p>"));
        L(sb, "</section>");
    }

    private static void Card(StringBuilder sb, string label, string value, string? cls = null) =>
        L(sb, $"<div class=\"card{(cls is null ? "" : " " + cls)}\"><div class=\"value\">{value}</div><div class=\"label\">{E(label)}</div></div>");

    /// <summary>Keeps the end of long labels (file names are more telling than folders).</summary>
    private static string Shorten(string label) =>
        label.Length <= MaxLabel ? label : "…" + label[^(MaxLabel - 1)..];

    /// <summary>Escapes text for HTML content and double- or single-quoted attributes.</summary>
    public static string E(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            sb.Append(ch switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\'' => "&#39;",
                _ => ch.ToString(),
            });
        }

        return sb.ToString();
    }

    private static string Hash(string content) =>
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void L(StringBuilder sb, string text) => sb.Append(text).Append('\n');
}
