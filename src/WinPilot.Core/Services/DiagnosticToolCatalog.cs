using System.Text.Json;
using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>Loads and validates the curated local Windows diagnostic-tool catalog.</summary>
public static class DiagnosticToolCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly string[] AllowedExternalDomains = ["microsoft.com", "intel.com", "asus.com", "amd.com", "nvidia.com", "dell.com", "hp.com", "lenovo.com"];
    private static readonly HashSet<string> OpenTargets = new(StringComparer.OrdinalIgnoreCase)
    {
        "eventvwr.msc", "perfmon /rel", "perfmon.exe", "resmon.exe", "devmgmt.msc",
        "services.msc", "taskschd.msc", "wf.msc", "ms-settings:windowsdefender",
        "ms-settings:troubleshoot", "ms-settings:windowsupdate", "msinfo32.exe", "dxdiag.exe", "mdsched.exe", "ms-settings:activation", "ms-settings:bluetooth", "ms-settings:sound", "ms-settings:printers", "ms-settings:privacy-webcam", "ms-settings:search", "ms-settings:storagesense", "ms-settings:devices"
    };

    public static DiagnosticToolCatalogSnapshot Load(string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "Data", "diagnostics-tools.json");
        return Parse(File.ReadAllText(path));
    }

    public static IReadOnlyList<DiagnosticToolDefinition> GetRecommendedTools(IEnumerable<DiagnosticToolDefinition> tools, IEnumerable<string> scenarioIds)
    {
        var ids = scenarioIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return tools.Where(tool => tool.ScenarioIds.Any(ids.Contains)).ToArray();
    }

    public static DiagnosticToolCatalogSnapshot Parse(string json)
    {
        var snapshot = JsonSerializer.Deserialize<DiagnosticToolCatalogSnapshot>(json, JsonOptions)
            ?? throw new InvalidDataException("מאגר כלי האבחון ריק או לא תקין.");
        if (snapshot.SchemaVersion != 1 || string.IsNullOrWhiteSpace(snapshot.CatalogVersion) ||
            snapshot.Tools is null || snapshot.Tools.Count == 0 || snapshot.Tools.Count > 100)
            throw new InvalidDataException("מבנה מאגר כלי האבחון אינו נתמך.");
        if (snapshot.Tools.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new InvalidDataException("נמצאו מזהים כפולים במאגר כלי האבחון.");

        foreach (var tool in snapshot.Tools)
        {
            if (string.IsNullOrWhiteSpace(tool.Id) || string.IsNullOrWhiteSpace(tool.Name) ||
                string.IsNullOrWhiteSpace(tool.Category) || string.IsNullOrWhiteSpace(tool.Description) ||
                string.IsNullOrWhiteSpace(tool.Target) || tool.ScenarioIds is null)
                throw new InvalidDataException("רשומת כלי אבחון מכילה שדות חסרים.");

            switch (tool.LaunchKind)
            {
                case "Open" when !OpenTargets.Contains(tool.Target):
                    throw new InvalidDataException($"יעד פתיחה לא מאושר: {tool.Id}");
                case "CopyCommand" when tool.Target.Length > 500:
                    throw new InvalidDataException($"פקודה ארוכה מדי: {tool.Id}");
                case "External" when !Uri.TryCreate(tool.Target, UriKind.Absolute, out var uri) ||
                    uri.Scheme != Uri.UriSchemeHttps ||
                    !AllowedExternalDomains.Any(domain => uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                      uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)):
                    throw new InvalidDataException($"קישור חיצוני לא מאושר: {tool.Id}");
                case "Open":
                case "CopyCommand":
                case "External":
                    break;
                default:
                    throw new InvalidDataException($"סוג הפעלה לא מוכר: {tool.Id}");
            }
        }
        return snapshot;
    }
}
