using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Coordinates offline matching against curated knowledge. It does not run checks or repairs yet.
/// </summary>
public sealed class DiagnosticService
{
    private readonly DiagnosticTextMatcher _matcher = new();

    public IReadOnlyList<DiagnosticMatch> AnalyzeDescription(string description, int maximumResults = 5) =>
        _matcher.Match(description, DiagnosticKnowledgeCatalog.All, maximumResults);
}