using System.Net.Http;
using System.Text.Json;
using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Downloads the versioned diagnostic knowledge catalog from the public GitHub repository.
/// Offline use is explicit: users must download the catalog first.
/// </summary>
public sealed class DiagnosticKnowledgeRepository
{
    public const string CatalogUrl = "https://raw.githubusercontent.com/hershaleh/WinPilot/main/data/diagnostics/catalog.json";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly string _cachePath;

    public DiagnosticKnowledgeRepository(string? cachePath = null)
    {
        _cachePath = cachePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinPilot", "Knowledge", "diagnostics-catalog.json");
    }

    public string CachePath => _cachePath;

    public async Task<DiagnosticCatalogSnapshot> DownloadLatestAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(CatalogUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var snapshot = Deserialize(json);
        Directory.CreateDirectory(Path.GetDirectoryName(_cachePath)!);
        await File.WriteAllTextAsync(_cachePath, json, cancellationToken);
        return snapshot with { IsOfflineCopy = false };
    }

    public async Task<DiagnosticCatalogSnapshot> LoadOfflineAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_cachePath))
            throw new FileNotFoundException("לא נמצא מאגר אבחון מקומי. יש להוריד אותו תחילה כאשר יש חיבור לאינטרנט.", _cachePath);

        var json = await File.ReadAllTextAsync(_cachePath, cancellationToken);
        return Deserialize(json) with { IsOfflineCopy = true };
    }

    public async Task<DiagnosticCatalogSnapshot> DownloadOfflineCopyAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await DownloadLatestAsync(cancellationToken);
        return snapshot with { IsOfflineCopy = true };
    }

    private static DiagnosticCatalogSnapshot Deserialize(string json)
    {
        var snapshot = JsonSerializer.Deserialize<DiagnosticCatalogSnapshot>(json, JsonOptions)
            ?? throw new InvalidDataException("קובץ מאגר האבחון ריק או לא תקין.");

        if (snapshot.SchemaVersion != 1 || snapshot.Entries is null || snapshot.Entries.Count == 0)
            throw new InvalidDataException("גרסת מבנה המאגר אינה נתמכת או שאין בו רשומות.");

        var duplicateIds = snapshot.Entries
            .Where(x => !string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Count() > 1);
        if (duplicateIds || snapshot.Entries.Any(x => string.IsNullOrWhiteSpace(x.Id) ||
                string.IsNullOrWhiteSpace(x.Title) || x.Keywords is null || x.SuggestedChecks is null))
            throw new InvalidDataException("מאגר האבחון מכיל רשומות חסרות או מזהים כפולים.");

        return snapshot;
    }
}
