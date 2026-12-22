using System.Text.Json;
using GherkinScan.Core.Rules;

namespace GherkinScan.Core.Configuration;

public sealed class ConfigException(string message) : Exception(message);

/// <summary>Per-rule settings. A null value means "use the default".</summary>
public sealed record RuleConfig(
    bool Off = false,
    Severity? Severity = null,
    int? MaxSteps = null,
    IReadOnlyList<string>? Words = null,
    IReadOnlyList<string>? ExtraWords = null,
    double? Threshold = null,
    int? MaxPairs = null);

/// <param name="DurationLimitsMs">Limits between the ranges of the test durations histogram; null means the default.</param>
public sealed record ScanConfig(
    IReadOnlyList<Glob> Exclude,
    IReadOnlyDictionary<string, RuleConfig> Rules,
    IReadOnlyList<int>? DurationLimitsMs = null)
{
    public const int MaxDurationLimits = 20;

    public const string DefaultFileName = "gherkinscan.json";

    public static ScanConfig Default { get; } = new([], new Dictionary<string, RuleConfig>());

    public static IReadOnlyList<string> KnownRuleIds { get; } =
        ["GS001", "GS002", "GS003", "GS004", "GS005", "GS006", "GS007", "GS008"];

    private static readonly Dictionary<string, string[]> RuleKeys = new(StringComparer.Ordinal)
    {
        ["GS005"] = ["maxSteps"],
        ["GS006"] = ["words", "extraWords"],
        ["GS008"] = ["threshold", "maxPairs"],
    };

    public RuleConfig For(string ruleId) => Rules.GetValueOrDefault(ruleId) ?? new RuleConfig();

    public bool IsExcluded(string relativePath) => Exclude.Any(g => g.IsMatch(relativePath));

    public RuleOptions ToRuleOptions()
    {
        var ui = For("GS006");
        var words = (ui.Words ?? RuleOptions.DefaultUiWords).Concat(ui.ExtraWords ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new RuleOptions(
            MaxSteps: For("GS005").MaxSteps ?? RuleOptions.Default.MaxSteps,
            UiWords: words,
            DuplicateThreshold: For("GS008").Threshold ?? RuleOptions.Default.DuplicateThreshold,
            MaxDuplicatePairs: For("GS008").MaxPairs ?? RuleOptions.Default.MaxDuplicatePairs);
    }

    public static ScanConfig Load(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"Cannot read config {path}: {ex.Message}");
        }

        return Parse(text);
    }

    public static ScanConfig Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
        }
        catch (JsonException ex)
        {
            throw new ConfigException($"Config is not valid JSON: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            Expect(root, JsonValueKind.Object, "config");

            var exclude = new List<Glob>();
            var rules = new Dictionary<string, RuleConfig>(StringComparer.Ordinal);
            IReadOnlyList<int>? durationLimits = null;

            foreach (var property in root.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "exclude":
                        exclude.AddRange(StringArray(property.Value, "exclude").Select(p => new Glob(p)));
                        break;
                    case "rules":
                        Expect(property.Value, JsonValueKind.Object, "rules");
                        foreach (var rule in property.Value.EnumerateObject())
                        {
                            rules[rule.Name] = ParseRule(rule.Name, rule.Value);
                        }

                        break;
                    case "testRun":
                        durationLimits = ParseTestRun(property.Value);
                        break;
                    default:
                        throw new ConfigException($"Unknown config key \"{property.Name}\". Expected \"exclude\", \"rules\" or \"testRun\".");
                }
            }

            return new ScanConfig(exclude, rules, durationLimits);
        }
    }

    private static List<int>? ParseTestRun(JsonElement value)
    {
        Expect(value, JsonValueKind.Object, "testRun");
        List<int>? limits = null;
        foreach (var property in value.EnumerateObject())
        {
            if (property.Name != "durationLimitsMs")
            {
                throw new ConfigException($"Unknown setting \"{property.Name}\" for testRun. Allowed: durationLimitsMs.");
            }

            const string Where = "testRun.durationLimitsMs";
            Expect(property.Value, JsonValueKind.Array, Where);
            limits = property.Value.EnumerateArray().Select(v => PositiveInt(v, $"Each value in {Where}")).ToList();
            if (limits.Count is 0 or > MaxDurationLimits)
            {
                throw new ConfigException($"{Where} must have 1 to {MaxDurationLimits} values.");
            }

            if (limits.Zip(limits.Skip(1)).Any(pair => pair.First >= pair.Second))
            {
                throw new ConfigException($"{Where} must be in ascending order without repeats.");
            }
        }

        return limits;
    }

    private static RuleConfig ParseRule(string id, JsonElement value)
    {
        if (!KnownRuleIds.Contains(id, StringComparer.Ordinal))
        {
            throw new ConfigException($"Unknown rule \"{id}\" in config. Known rules: {string.Join(", ", KnownRuleIds)}.");
        }

        Expect(value, JsonValueKind.Object, $"rules.{id}");
        var config = new RuleConfig();
        var allowed = RuleKeys.GetValueOrDefault(id) ?? [];

        foreach (var property in value.EnumerateObject())
        {
            var where = $"rules.{id}.{property.Name}";
            config = property.Name switch
            {
                "severity" => ParseSeverity(config, property.Value, where),
                "maxSteps" when allowed.Contains("maxSteps") => config with { MaxSteps = PositiveInt(property.Value, where) },
                "words" when allowed.Contains("words") => config with { Words = StringArray(property.Value, where) },
                "extraWords" when allowed.Contains("extraWords") => config with { ExtraWords = StringArray(property.Value, where) },
                "threshold" when allowed.Contains("threshold") => config with { Threshold = Threshold(property.Value, where) },
                "maxPairs" when allowed.Contains("maxPairs") => config with { MaxPairs = PositiveInt(property.Value, where) },
                _ => throw new ConfigException(
                    $"Unknown setting \"{property.Name}\" for {id}. Allowed: {string.Join(", ", new[] { "severity" }.Concat(allowed))}."),
            };
        }

        return config;
    }

    private static RuleConfig ParseSeverity(RuleConfig config, JsonElement value, string where)
    {
        Expect(value, JsonValueKind.String, where);
        return value.GetString() switch
        {
            "off" => config with { Off = true, Severity = null },
            "info" => config with { Off = false, Severity = GherkinScan.Core.Rules.Severity.Info },
            "warning" => config with { Off = false, Severity = GherkinScan.Core.Rules.Severity.Warning },
            "error" => config with { Off = false, Severity = GherkinScan.Core.Rules.Severity.Error },
            var other => throw new ConfigException($"{where} must be \"error\", \"warning\", \"info\" or \"off\", not \"{other}\"."),
        };
    }

    private static int PositiveInt(JsonElement value, string where)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) || number < 1)
        {
            throw new ConfigException($"{where} must be a whole number of at least 1.");
        }

        return number;
    }

    private static double Threshold(JsonElement value, string where)
    {
        if (value.ValueKind != JsonValueKind.Number || value.GetDouble() is <= 0 or > 1)
        {
            throw new ConfigException($"{where} must be a number greater than 0 and at most 1.");
        }

        return value.GetDouble();
    }

    private static List<string> StringArray(JsonElement value, string where)
    {
        Expect(value, JsonValueKind.Array, where);
        var result = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
            {
                throw new ConfigException($"{where} must contain only non-empty strings.");
            }

            result.Add(item.GetString()!);
        }

        return result;
    }

    private static void Expect(JsonElement value, JsonValueKind kind, string where)
    {
        if (value.ValueKind != kind)
        {
            throw new ConfigException($"{where} must be a JSON {kind.ToString().ToLowerInvariant()}.");
        }
    }
}
