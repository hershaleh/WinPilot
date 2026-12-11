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

Console.WriteLine($"All {passed} preflight/advisor/diagnostic checks passed.");
