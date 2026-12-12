# Diagnostic research and source strategy

This document records the external diagnostic systems and technical references reviewed for WinPilot. It is a research index, not an endorsement of every third-party tool.

## Product decision

WinPilot should not attempt to reimplement every low-level diagnostic utility. It should own the workflow above them:

1. Understand a user's free-form symptom description.
2. Match it to versioned, source-backed scenarios.
3. Collect the smallest relevant set of local evidence.
4. Correlate evidence across Windows components and time.
5. Explain confidence, uncertainty, and alternative causes.
6. Offer a repair only when the exact action, impact, prerequisites, and rollback are understood and the user explicitly approves it.

The knowledge catalog is portable JSON. The application should download updates when online and retain a validated local copy for offline use. An unavailable network source must never prevent offline diagnosis.

## Microsoft diagnostic infrastructure

### Get Help and legacy troubleshooters

Microsoft is moving legacy inbox troubleshooters away from the Microsoft Support Diagnostic Tool (MSDT) and toward Get Help. WinPilot should not depend on MSDT as a permanent diagnostic backend. Where appropriate, it can open the supported Windows troubleshooting experience, but should retain its own source-backed knowledge and local evidence collection.

References:
- https://support.microsoft.com/en-us/windows/experience/deprecation-of-microsoft-support-diagnostic-tool-msdt-and-msdt-troubleshooters
- https://learn.microsoft.com/en-us/windows/whats-new/deprecated-features-resources

### TroubleShootingScript (TSS)

Microsoft's TSS toolset is a substantial PowerShell-based collection framework for support diagnostics. It can collect ETW traces, logs, performance data, and scenario-specific evidence. It is useful as an optional advanced hand-off for difficult cases, not as a default first-run action.

Constraints:
- Requires an elevated PowerShell session for supported collection workflows.
- Requires accepting its EULA.
- Some scenarios start traces and collect substantial logs.
- Captures may include hostnames, addresses, account or application metadata, and network activity.
- WinPilot must explain the scope, duration, output location, and privacy implications before offering a TSS collection.
- Never download and execute TSS silently.

References:
- https://learn.microsoft.com/en-us/troubleshoot/windows-client/windows-tss/introduction-to-troubleshootingscript-toolset-tss
- https://learn.microsoft.com/en-us/troubleshoot/windows-client/windows-tss/collect-data-analyze-troubleshoot-performance-scenarios
- https://learn.microsoft.com/en-us/troubleshoot/windows-client/windows-tss/collect-data-analyze-troubleshoot-windows-networking-scenarios

## Microsoft Sysinternals: optional specialist tools

Sysinternals provides focused tools that WinPilot can link to or optionally detect when installed. It should not bundle the entire suite or launch tools automatically.

| Tool | Useful diagnostic role | WinPilot integration idea |
|---|---|---|
| Process Explorer | Process tree, handles, loaded DLLs | Offer when process ownership or DLL loading is relevant |
| Autoruns | Startup entries, services, drivers, Shell extensions | Offer for startup or Explorer-extension investigations |
| Process Monitor | File, Registry, process and thread activity | Guided, time-bounded capture only; explain privacy and volume |
| TCPView | TCP/UDP endpoints and owning processes | Offer for connection ownership and local port conflicts |
| RAMMap | Detailed physical-memory usage | Optional advanced memory investigation |
| Sigcheck | File version, signature and hash information | Use as a supporting check for a suspicious binary |
| ProcDump | Process dump capture | Advanced, explicit opt-in only; dumps can contain secrets |

Official references:
- https://learn.microsoft.com/sysinternals/downloads/sysinternals-suite
- https://learn.microsoft.com/sysinternals/downloads/process-explorer
- https://learn.microsoft.com/sysinternals/downloads/autoruns
- https://learn.microsoft.com/sysinternals/downloads/procmon
- https://learn.microsoft.com/sysinternals/downloads/tcpview
- https://learn.microsoft.com/sysinternals/downloads/rammap
- https://learn.microsoft.com/sysinternals/downloads/sigcheck
- https://learn.microsoft.com/sysinternals/downloads/procdump

## Open-source projects reviewed

These projects are useful examples or possible optional references. They are not WinPilot dependencies and their claims/features should be revalidated before any integration.

- https://github.com/0x0bug/windows-diagnostics-toolkit — PowerShell-first read-only Windows report collection, structured snapshots and privacy-oriented report options. Useful as a model for modular evidence collection and redaction.
- https://github.com/unupunct/Windows-Diagnostic-Suite — .NET Windows diagnostic suite covering system inventory, performance, crashes, latency and storage. Useful for studying documented Windows API coverage and explicit opt-in remediation design.
- https://github.com/scardotdev/WindowsAdminToolkit — small read-only PowerShell diagnostic scripts with structured output. Early-stage; useful as a schema and script-organization reference.
- https://github.com/rizakorkusuz/windows-troubleshooting-scripts — read-only first-line support scripts for system, network, disk, event and printer evidence.

WinPilot should not copy code without reviewing the repository license, provenance, maintenance status, security posture, and compatibility. Third-party scripts must never be executed just because a catalog entry mentions them.

## Knowledge sources already used in the catalog

The current catalog includes official guidance for:
- Windows Update error codes and update repair workflow.
- Windows system-file and component-store health.
- DNS name resolution and TCP/IP connectivity.
- Windows stop errors, bugchecks, and memory dump locations.
- Disk and NTFS errors, including event IDs 55, 98, 129, 153, and 157.
- Windows performance data collection, including CPU, memory, disk, boot, and responsiveness.
- Bluetooth, audio, camera, printer, Defender, firewall, device and driver issues.
- Windows time service, Event Log, .NET runtime and other common platform dependencies.

The catalog currently has 46 scenario families. Only 22 have dedicated local evidence probes at this stage. The remaining scenarios are knowledge matches and guided investigation plans; the UI must not imply that a probe ran when it did not.

## Source and evidence quality rules

Every scenario should eventually include:
- Stable scenario ID and category.
- Hebrew and English titles, symptoms, aliases, and error codes.
- Likely causes separated from confirmed findings.
- Local checks and the exact evidence each check can produce.
- Source URLs, source organization, publication/update date when available, and last review date.
- Supported Windows versions/build ranges when known.
- Risk, administrator requirement, privacy impact, and estimated resource cost.
- Safe next step, optional repair plan, prerequisites, and tested rollback if one exists.

Evidence rules:
- A keyword match is a candidate, not a diagnosis.
- A single event or status value rarely proves root cause.
- Correlate timestamps and independent signals before raising confidence.
- Prefer official Microsoft documentation and vendor documentation for platform-specific behavior.
- Use community posts to discover hypotheses, not as sole proof of a repair.
- Keep source excerpts short; store WinPilot's own summary and a link rather than copying articles.
- Mark unavailable data as unknown, never as healthy or absent.
- Never collect credentials, browser history, private documents, or full network captures by default.

## Expansion plan

1. Expand knowledge coverage across the 18 Windows domains in the architecture plan.
2. Add focused scenarios around exact error codes, event IDs, bugcheck codes, device ProblemCodes, and update KB failures.
3. Add an ingestion/review format so new sources can be proposed without directly editing application code.
4. Add catalog validation for unique IDs, required fields, URL shape, supported versions, and source review dates.
5. Add probes only when the evidence source is understood, bounded, privacy-reviewed, and tested on real Windows versions.
6. Add optional specialist integrations (TSS/Sysinternals) behind explicit user consent.
