namespace WinPilot.Core.Models;

/// <summary>
/// A curated, offline diagnostic pattern. A match is a lead for investigation, not proof of a fault.
/// </summary>
public sealed record DiagnosticKnowledgeEntry(
    string Id,
    string Title,
    string Category,
    string Description,
    IReadOnlyList<string> Symptoms,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> SuggestedChecks,
    string EvidenceNote,
    string SourceStatus = "נדרש אימות מקור חיצוני")
{
    public IReadOnlyList<string> Sources { get; init; } = [];

    public string SourceSummary => Sources.Count == 0
        ? SourceStatus
        : "מקורות: " + string.Join(" · ", Sources);
}