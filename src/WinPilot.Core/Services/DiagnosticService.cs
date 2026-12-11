using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Matches a user description against a supplied, versioned knowledge snapshot.
/// </summary>
public sealed class DiagnosticService
{
    private readonly DiagnosticTextMatcher _matcher = new();

    public IReadOnlyList<DiagnosticMatch> AnalyzeDescription(
        string description,
        IEnumerable<DiagnosticKnowledgeEntry> entries,
        int maximumResults = 5) =>
        _matcher.Match(description, entries, maximumResults);
}
