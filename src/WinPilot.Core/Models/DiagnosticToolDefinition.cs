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
    string Notes);

public sealed record DiagnosticToolCatalogSnapshot(
    int SchemaVersion,
    string CatalogVersion,
    DateTimeOffset UpdatedUtc,
    IReadOnlyList<DiagnosticToolDefinition> Tools,
    IReadOnlyList<string> Sources);
