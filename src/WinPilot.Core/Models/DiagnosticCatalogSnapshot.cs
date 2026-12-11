using WinPilot.Core.Models;

namespace WinPilot.Core.Models;

public sealed record DiagnosticCatalogSnapshot(
    int SchemaVersion,
    string CatalogVersion,
    DateTimeOffset UpdatedUtc,
    IReadOnlyList<DiagnosticKnowledgeEntry> Entries)
{
    public bool IsOfflineCopy { get; init; }
}
