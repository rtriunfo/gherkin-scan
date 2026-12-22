using System.Globalization;
using Reqnroll;

namespace ReqnrollDemo;

/// <summary>
/// Stand-ins for real step definitions. Every step passes; tags decide how a scenario behaves:
/// <c>@delay:250</c> waits 250 ms, and <c>@demo-fails</c> fails on purpose.
/// </summary>
[Binding]
public sealed class DemoSteps(ScenarioContext scenario)
{
    private const string DelayPrefix = "delay:";

    [BeforeScenario]
    public async Task Wait()
    {
        foreach (var tag in scenario.ScenarioInfo.CombinedTags.Where(t => t.StartsWith(DelayPrefix, StringComparison.Ordinal)))
        {
            await Task.Delay(int.Parse(tag.AsSpan(DelayPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture));
        }
    }

    [StepDefinition(".*")]
    public void AnyStep()
    {
        if (scenario.ScenarioInfo.CombinedTags.Contains("demo-fails")
            && scenario.StepContext.StepInfo.StepDefinitionType == Reqnroll.Bindings.StepDefinitionType.Then)
        {
            throw new InvalidOperationException("This demo scenario fails on purpose.");
        }
    }
}
