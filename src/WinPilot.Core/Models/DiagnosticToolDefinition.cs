namespace WinPilot.Core.Models;

/// <summary>Curated Windows and Microsoft diagnostic tool entry. Launching a UI is not the same as collecting its results.</summary>
public sealed record DiagnosticToolDefinition(
    string Id,
    string Name,
    string Category,
    string Description,
    string LaunchKind,
    string Target,
    string Risk,
    bool RequiresAdministrator,
    bool MayChangeSystem,
    IReadOnlyList<string> ScenarioIds,
    string Notes)
{
    public string ScenarioSummary => string.Join(" · ", ScenarioIds);
    public string SafetySummary => string.Join(" · ", new[]
    {
        RequiresAdministrator ? "דורש הרשאות מנהל" : null,
        MayChangeSystem ? "עשוי לשנות מערכת או לאסוף נתונים" : null
    }.Where(value => value is not null));
}

public sealed record DiagnosticToolCatalogSnapshot(
    int SchemaVersion,
    string CatalogVersion,
    DateTimeOffset UpdatedUtc,
    IReadOnlyList<DiagnosticToolDefinition> Tools,
    IReadOnlyList<string> Sources);
