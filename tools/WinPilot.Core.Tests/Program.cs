using System.Text.Json;
using WinPilot.Core.Models;
using WinPilot.Core.Services;

var preflight = new ActionPreflightService();
var advisor = new FindingActionAdvisor();
var passed = 0;

void Check(string name, bool condition)
{
    if (!condition)
        throw new InvalidOperationException($"FAILED: {name}");
    passed++;
    Console.WriteLine($"PASS: {name}");
}

var safeSettings = new ActionDefinition(
    "test.display", "Display", "Open display settings", "Display",
    ActionRisk.ReadOnly, ActionAvailability.Available, "ms-settings:display");

var safeResult = preflight.Evaluate(safeSettings, isAdministrator: false);
Check("approved read-only Settings URI is ready", safeResult.Readiness == ActionReadiness.Ready && safeResult.CanProceed);

var unapprovedUri = safeSettings with { SettingsUri = "ms-settings:unknown-page" };
var unapprovedResult = preflight.Evaluate(unapprovedUri, isAdministrator: false);
Check("unapproved Settings URI is blocked", unapprovedResult.Readiness == ActionReadiness.NotImplemented && !unapprovedResult.CanProceed);

var unknown = safeSettings with { Availability = ActionAvailability.Unknown };
var unknownResult = preflight.Evaluate(unknown, isAdministrator: false);
Check("unknown availability fails closed", unknownResult.Readiness == ActionReadiness.Unknown && !unknownResult.CanProceed);

var planned = safeSettings with { Availability = ActionAvailability.NotImplemented };
var plannedResult = preflight.Evaluate(planned, isAdministrator: false);
Check("not implemented action is blocked", plannedResult.Readiness == ActionReadiness.NotImplemented && !plannedResult.CanProceed);

var adminOnly = safeSettings with { Availability = ActionAvailability.RequiresAdministrator };
var adminResult = preflight.Evaluate(adminOnly, isAdministrator: false);
Check("administrator requirement is reported before target validation",
    adminResult.Readiness == ActionReadiness.AdministratorRequired && adminResult.RequiresAdministrator && !adminResult.CanProceed);

var risky = safeSettings with { Risk = ActionRisk.High };
var riskyResult = preflight.Evaluate(risky, isAdministrator: false);
Check("high-risk action requires confirmation", riskyResult.Readiness == ActionReadiness.ConfirmationRequired && riskyResult.RequiresConfirmation && !riskyResult.CanProceed);

var findings = new[]
{
    new DiscoveryFinding("שירותים", "Spooler", "Running", "Get-Service", "High"),
    new DiscoveryFinding("רשת", "DNS", "1.1.1.1", "Get-DnsClientServerAddress", "High")
};
var suggestions = advisor.GetSuggestions(findings);
Check("advisor suggests service and network inspection",
    suggestions.Any(x => x.Id == "inspect.services") && suggestions.Any(x => x.Id == "inspect.network"));
Check("advisor returns unique suggestion IDs",
    suggestions.Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == suggestions.Count);

Check("empty discovery produces no suggestions", advisor.GetSuggestions([]).Count == 0);

var diagnostics = new DiagnosticService();
var apkMatches = diagnostics.AnalyzeDescription("קובצי APK מוצגים בלי אייקונים וסייר הקבצים נתקע", DiagnosticKnowledgeCatalog.All);
Check("Hebrew APK icon and Explorer hang description finds relevant diagnostic patterns",
    apkMatches.Any(x => x.Entry.Id == "explorer.apk-icons") &&
    apkMatches.Any(x => x.Entry.Id == "explorer.hangs"));
Check("diagnostic matches include investigation steps",
    apkMatches.FirstOrDefault(x => x.Entry.Id == "explorer.apk-icons")?.Entry.SuggestedChecks.Count >= 3);
Check("unrelated description does not produce random diagnoses",
    diagnostics.AnalyzeDescription("אני רוצה להכין ארוחת ערב", DiagnosticKnowledgeCatalog.All).Count == 0);
Check("blank diagnostic description returns no matches",
    diagnostics.AnalyzeDescription("   ", DiagnosticKnowledgeCatalog.All).Count == 0);

var probeService = new DiagnosticProbeService();
foreach (var id in new[]
{
    "explorer.apk-icons", "explorer.hangs", "system.memory-pressure", "storage.low-space",
    "network.dns-resolution", "app.crashes", "windows.update-failures", "windows.system-file-corruption",
    "device.bluetooth", "device.audio", "device.printer", "device.camera", "system.blue-screen",
    "system.startup-slow", "system.device-errors", "system.search", "system.shutdown",
    "security.defender", "system.activation", "network.wifi", "system.app-compatibility", "network.firewall"
})
    Check($"diagnostic probe is registered: {id}", probeService.Supports(id));
Check("unknown diagnostic probe is rejected", !probeService.Supports("unknown.diagnostic"));

var faultingModule = ShellExtensionCorrelation.ExtractFaultingModule(
    "Faulting application name: explorer.exe, Faulting module name: sample.dll, Exception code: 0xc0000005");
Check("faulting module is extracted from Windows event text", faultingModule == "sample.dll");
Check("missing faulting module returns null", ShellExtensionCorrelation.ExtractFaultingModule("No module information") is null);

var owner = ShellExtensionCorrelation.FindOwningProduct(
    @"C:\Program Files\Example App\shell.dll",
    new[] { (DisplayName: "Example App", InstallLocation: (string?)@"C:\Program Files\Example App") });
Check("DLL path is attributed only when inside an install directory", owner == "Example App");
var falseOwner = ShellExtensionCorrelation.FindOwningProduct(
    @"C:\Program Files\Example App2\shell.dll",
    new[] { (DisplayName: "Example App", InstallLocation: (string?)@"C:\Program Files\Example App") });
Check("directory prefix collision does not falsely attribute a DLL", falseOwner is null);
var ambiguousOwner = ShellExtensionCorrelation.FindOwningProduct(
    @"C:\Apps\Shared\shell.dll",
    new[]
    {
        (DisplayName: "Product A", InstallLocation: (string?)@"C:\Apps"),
        (DisplayName: "Product B", InstallLocation: (string?)@"C:\Apps\Shared")
    });
Check("ambiguous product ownership is not guessed", ambiguousOwner is null);

var toolCatalog = DiagnosticToolCatalog.Parse(File.ReadAllText(Path.Combine("data", "diagnostics", "tools.json")));
Check("diagnostic tool catalog loads with broad coverage", toolCatalog.Tools.Count >= 60);
Check("diagnostic tool IDs are unique", toolCatalog.Tools.Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == toolCatalog.Tools.Count);
Check("all catalog tools have a scenario mapping", toolCatalog.Tools.All(x => x.ScenarioIds.Count > 0));
var knownScenarioIds = JsonDocument.Parse(File.ReadAllText(Path.Combine("data", "diagnostics", "catalog.json"))).RootElement.GetProperty("entries").EnumerateArray().Select(x => x.GetProperty("id").GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
var mappedScenarioIds = toolCatalog.Tools.SelectMany(x => x.ScenarioIds).ToHashSet(StringComparer.OrdinalIgnoreCase);
Check("every known diagnostic scenario has at least one mapped tool", knownScenarioIds.All(mappedScenarioIds.Contains));
Check("diagnostic tool recommendation maps Explorer hang to Process Monitor and Event Viewer",
    DiagnosticToolCatalog.GetRecommendedTools(toolCatalog.Tools, new[] { "explorer.hangs" }).Any(x => x.Id == "event-viewer") &&
    DiagnosticToolCatalog.GetRecommendedTools(toolCatalog.Tools, new[] { "explorer.hangs" }).Any(x => x.Id == "sysinternals-process-monitor"));
Check("dangerous or arbitrary executable launch targets are rejected", ThrowsInvalidCatalog(toolCatalog, "notepad.exe"));
Check("external links outside the approved vendor and Microsoft domains are rejected", ThrowsInvalidExternalCatalog(toolCatalog, "https://evil.example/download.exe"));
var sourceCatalog = JsonDocument.Parse(File.ReadAllText(Path.Combine("data", "diagnostics", "sources.json"))).RootElement.GetProperty("sources").EnumerateArray().ToArray();
Check("curated diagnostic source registry includes official, vendor, and community sources", sourceCatalog.Length >= 20 && sourceCatalog.Any(x => x.GetProperty("trustTier").GetString() == "Official") && sourceCatalog.Any(x => x.GetProperty("trustTier").GetString() == "Vendor") && sourceCatalog.Any(x => x.GetProperty("trustTier").GetString() == "Community"));
Check("diagnostic source registry uses unique IDs and HTTPS URLs", sourceCatalog.Select(x => x.GetProperty("id").GetString()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == sourceCatalog.Length && sourceCatalog.All(x => Uri.TryCreate(x.GetProperty("url").GetString(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps));

static bool ThrowsInvalidExternalCatalog(DiagnosticToolCatalogSnapshot original, string target)
{
    var json = JsonSerializer.Serialize(original with
    {
        Tools = original.Tools.Select(tool => tool.LaunchKind == "External" ? tool with { Target = target } : tool).ToArray()
    });
    try { DiagnosticToolCatalog.Parse(json); return false; }
    catch (InvalidDataException) { return true; }
}

static bool ThrowsInvalidCatalog(DiagnosticToolCatalogSnapshot original, string target)
{
    var json = System.Text.Json.JsonSerializer.Serialize(original with
    {
        Tools = original.Tools.Select((tool, index) => index == 0 ? tool with { Target = target } : tool).ToArray()
    });
    try { DiagnosticToolCatalog.Parse(json); return false; }
    catch (InvalidDataException) { return true; }
}

Console.WriteLine($"All {passed} preflight/advisor/diagnostic checks passed.");
