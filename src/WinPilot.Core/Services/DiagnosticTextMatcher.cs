using System.Text.RegularExpressions;
using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Lightweight deterministic matcher for Hebrew and English descriptions.
/// It uses normalized terms and curated aliases; no model or network is required.
/// </summary>
public sealed class DiagnosticTextMatcher
{
    private static readonly Dictionary<string, string[]> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["קופא"] = ["נתקע", "תקיעה", "לא מגיב"],
        ["קופאת"] = ["נתקעת", "תקיעה", "לא מגיבה"],
        ["אייקונים"] = ["אייקון", "סמלים", "סמל", "icon"],
        ["סייר"] = ["סייר הקבצים", "explorer"],
        ["איטי"] = ["איטיות", "לאט", "slow", "lag"],
        ["נתקעות"] = ["נתקע", "תקיעה", "קופא", "hang"],
        ["apk"] = ["android package", "חבילת אנדרואיד"]
    };

    public IReadOnlyList<DiagnosticMatch> Match(
        string description,
        IEnumerable<DiagnosticKnowledgeEntry>? entries = null,
        int maximumResults = 5)
    {
        if (string.IsNullOrWhiteSpace(description) || maximumResults <= 0)
            return [];

        var queryTerms = Tokenize(description);
        if (queryTerms.Count == 0)
            return [];

        var source = entries ?? DiagnosticKnowledgeCatalog.All;
        var matches = new List<DiagnosticMatch>();

        foreach (var entry in source)
        {
            var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var score = 0;

            foreach (var keyword in entry.Keywords.Concat(entry.Symptoms).Concat([entry.Title, entry.Category]))
            {
                var keywordTokens = Tokenize(keyword);
                foreach (var token in keywordTokens)
                {
                    if (queryTerms.Contains(token) || queryTerms.Any(q => Aliases.TryGetValue(q, out var aliases) && aliases.Contains(token, StringComparer.OrdinalIgnoreCase)))
                    {
                        if (matched.Add(token))
                            score += token.Length <= 3 ? 2 : 4;
                    }
                }
            }

            if (score <= 0)
                continue;

            var distinctQueryHits = queryTerms.Count(q =>
                matched.Contains(q) || (Aliases.TryGetValue(q, out var aliases) && aliases.Any(matched.Contains)));
            score += distinctQueryHits * 3;

            if (queryTerms.Any(q => q.Equals("apk", StringComparison.OrdinalIgnoreCase)) &&
                entry.Id == "explorer.apk-icons")
                score += 12;

            var terms = matched.OrderBy(x => x).ToArray();
            var explanation = $"נמצאו {terms.Length} התאמות בין התיאור למונחי התקלה במאגר. נדרשת בדיקת המחשב לאימות.";
            matches.Add(new DiagnosticMatch(entry, score, terms, explanation));
        }

        return matches
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Title, StringComparer.CurrentCulture)
            .Take(maximumResults)
            .ToArray();
    }

    private static HashSet<string> Tokenize(string value)
    {
        var normalized = value.ToLowerInvariant().Replace("׳", "'").Replace("״", "\"")
            .Replace("קבצי", "קובצי").Replace("קבצים", "קובץ");

        return Regex.Split(normalized, @"[^\p{L}\p{N}:+.-]+")
            .Where(token => token.Length >= 2)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}