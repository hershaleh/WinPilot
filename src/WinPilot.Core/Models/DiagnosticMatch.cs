namespace WinPilot.Core.Models;

/// <summary>
/// Ranked match between a user's description and a known diagnostic pattern.
/// </summary>
public sealed record DiagnosticMatch(
    DiagnosticKnowledgeEntry Entry,
    int Score,
    IReadOnlyList<string> MatchedTerms,
    string MatchExplanation);