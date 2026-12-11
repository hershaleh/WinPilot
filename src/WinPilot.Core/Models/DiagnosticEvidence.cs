namespace WinPilot.Core.Models;

/// <summary>Read-only evidence collected for a diagnostic investigation.</summary>
public sealed record DiagnosticEvidence(
    string Title,
    string Status,
    string Details,
    string Source,
    string Confidence);

public sealed record DiagnosticEvidenceReport(
    string DiagnosticId,
    DateTimeOffset CollectedAt,
    IReadOnlyList<DiagnosticEvidence> Evidence)
{
    public bool HasEvidence => Evidence.Count > 0;
}
