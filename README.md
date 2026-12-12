# WinPilot

**WinPilot** is a local-first Windows control, discovery, and automation center.

The goal is to bring visible Windows settings, hidden capabilities, system tools, reusable actions, shortcuts, and multi-step automations into one application. The Hebrew right-to-left interface follows the visual language of Windows 11 Settings, including navigation, cards, controls, and dialogs.

## Current status

**Early development**

The repository currently contains:
- A .NET 10 WPF solution and a separate core library.
- A Windows Settings-inspired light interface with Hebrew RTL navigation and shared control styling.
- A read-only Windows discovery scanner with full and deep scan modes.
- System inventory for OS, CPU, RAM, graphics, storage, power plan, processes, services, network, firewall, Defender, TPM, Secure Boot, BitLocker, startup entries, scheduled tasks, optional features, and Plug and Play devices.
- Deep inspection of selected Registry and policy locations, installed desktop applications, and Windows capabilities.
- A searchable hidden-capability catalog covering Settings URIs, Shell namespace folders, Control Panel and MMC tools, accessibility shortcuts, PowerShell commands, and experimental feature tooling.
- Safe direct opening for Settings and Shell namespace links; command entries are copied for manual review rather than executed automatically.
- Search and category filters for hidden capabilities, plus searchable scan results and local JSON export.
- Discovery-based, read-only action suggestions and a preflight readiness layer that distinguishes ready navigation actions from planned, unavailable, unsupported, and administrator-restricted actions.
- A Hebrew diagnostics page with deterministic text matching against a versioned diagnostic knowledge catalog hosted in this repository. The curated catalog currently contains 46 scenario families with Hebrew/English symptoms, keywords, investigation checks, evidence notes, and source references. The app downloads this catalog when diagnosing by default and can save/use a local copy offline.
- A separate searchable Windows diagnostic-tool catalog with 64 entries: built-in Windows consoles and troubleshooters, read-only PowerShell/command-line checks, Sysinternals utilities, Windows Performance Toolkit, Microsoft TSS, Windows Release Health, and OEM support/diagnostics for Intel, ASUS, AMD, NVIDIA, Dell, HP, and Lenovo. All 46 scenario families map to at least one tool. Direct launches use an allowlist, commands are copied rather than executed, and external resources open only approved HTTPS vendor/Microsoft pages.
- A curated source registry with 25 official, vendor, and community sources in [sources.json](data/diagnostics/sources.json). Community reports are treated as hypotheses, not verified fixes. The registry is curated, not an automatic crawler or a claim that every public knowledge base has been imported. Research and source-quality rules are documented in [Diagnostic Research](docs/DIAGNOSTIC_RESEARCH.md).
- Optional-AI architecture direction: the current diagnostic flow does not require a model, make network calls, execute diagnostic checks, or apply repairs. It only matches descriptions to knowledge patterns; evidence collection and repair workflows are future milestones.

The scanner has not yet been validated on a local Windows machine. Some Windows sources depend on edition, installed modules, privileges, and firmware mode. The current preflight layer checks action metadata and detects whether WinPilot is already running elevated; it does not execute system-changing actions or request elevation. The full action engine, automation builder, WPA package format, and standalone export remain planned work.

## Requirements

- Windows 11 (initial target; some discovery sources also work on Windows 10)
- .NET 10 SDK
- Visual Studio 2022 with the .NET desktop development workload, or the .NET CLI

## Build

From the repository root:

```powershell
dotnet restore .\WinPilot.sln
dotnet build .\WinPilot.sln -c Release
dotnet run --project .\src\WinPilot.App\WinPilot.App.csproj
```

Run the core safety and diagnostic matching regression checks:

```powershell
dotnet run --project .\tools\WinPilot.Core.Tests\WinPilot.Core.Tests.csproj --configuration Release
```

## Project layout

- `src/WinPilot.App` — WPF application, navigation, and Windows Settings-inspired presentation.
- `src/WinPilot.Core/Models` — discovery findings, action definitions, and hidden-capability metadata.
- `src/WinPilot.Core/Services/DiscoveryService.cs` — read-only Windows discovery using PowerShell and built-in inventory sources.
- `data/diagnostics/catalog.json` — versioned central diagnostic knowledge catalog hosted on GitHub.
- `src/WinPilot.Core/Services/DiagnosticKnowledgeRepository.cs` — online catalog download, validation, and optional local offline cache.
- `src/WinPilot.Core/Services/DiagnosticProbeService.cs` — allowlisted, read-only diagnostic evidence collection for 22 issue families.
- `src/WinPilot.Core/Models/DiagnosticEvidence.cs` — structured evidence records and reports.
- `src/WinPilot.Core/Services/DiagnosticTextMatcher.cs` — lightweight Hebrew/English keyword and alias matching without AI.
- `src/WinPilot.Core/Models/HiddenCapability.cs` — initial hidden-capability catalog.
- `docs/ARCHITECTURE.md` — architecture and execution-safety principles.\n- `docs/DIAGNOSTIC_RESEARCH.md` — reviewed Microsoft and open-source diagnostic tools, source strategy, and knowledge-quality rules.

## Discovery and safety

- Discovery is read-only and must not change system state.
- Deep scan reads only selected Registry and policy locations; it does not recursively dump the entire Registry.
- The scanner avoids collecting environment variable values and does not read personal files or browser data.
- Windows editions and sessions expose different commands and capabilities; an unavailable source is not proof that a capability does not exist.
- Hidden-capability catalog entries are not automatically assumed to work on every machine.
- Commands are shown or copied for review; they are not silently executed.
- Direct opening is currently limited to known Settings URIs and Shell namespace links from the built-in catalog.
- Privileged or destructive actions must show what they will change and request confirmation.
- Elevation should be requested only for the specific operation that needs it.
- Results should be verified, not inferred only from a process exit code.
- An action must not be described as reversible unless a tested rollback exists.
- Imported action packages must never run automatically.

## License

License has not yet been selected.
