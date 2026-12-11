# WinPilot Architecture

## Product direction
WinPilot is a local-first Windows control and automation application. Its interaction design follows Windows 11 Settings: light surfaces, a persistent navigation pane, restrained accent color, clear typography, compact settings cards, consistent controls, and in-app dialogs. The interface is Hebrew and right-to-left.

The default experience is approachable; advanced capabilities are available through explicit deep-discovery and advanced workflows.

## Projects
- `WinPilot.App`: WPF desktop application and presentation layer.
- `WinPilot.Core`: models, catalogs, and Windows discovery services.

## Windows discovery
Discovery is a first-class subsystem, not a manually maintained list of settings.

### Full scan
The initial full scan gathers:
- OS, architecture, uptime, CPU, RAM, graphics and logical disk inventory through CIM/WMI.
- Active power plan through the read-only `powercfg /getactivescheme` query.
- Running processes and their CPU time / working-set memory.
- Windows services, including automatic services that are not running.
- Network adapters and DNS configuration.
- Firewall profiles, Microsoft Defender status, TPM, Secure Boot, and BitLocker status where available.
- Optional Windows features, startup entries, scheduled tasks, and present Plug and Play devices.
- Selected accessibility configuration values for the current user.

### Deep scan
Deep scan adds:
- Values from a fixed allowlist of Explorer, desktop, personalization, accessibility, policy, and startup Registry locations.
- One level of subkeys beneath those selected locations, with a per-location result cap.
- Installed desktop application metadata from standard uninstall registry locations.
- Windows capability inventory where the DISM PowerShell module is available.

The scanner does not recursively dump the whole Registry and does not collect environment variable values, browser data, credentials, or personal documents.

Every finding records its category, display name, observed value, source, confidence, and optional details. A scan must not change system state. Unsupported sources may be unavailable on a particular Windows edition or session; that must not be interpreted as proof that a capability does not exist.

## Hidden capabilities
The hidden-capability catalog is separate from the live machine scan. It includes:
- Windows Settings URIs.
- Shell namespace folders and special locations.
- Built-in Control Panel, MMC, and diagnostic tools.
- Accessibility keyboard shortcuts and configuration entry points.
- PowerShell and CMD discovery commands.
- Experimental feature tooling and Registry/policy locations.

Catalog entries are informational until applicability and safety checks exist. Only known Settings URIs and Shell namespace links may currently be opened directly. Other commands are copied for manual review, not automatically executed.

Future entries should include supported Windows versions, discovery source, documentation, risk, privilege requirements, execution method, verification, and rollback strategy where applicable.

Discovery results can produce read-only navigation suggestions. Suggestions are advisory and must not be treated as proof of a fault or as authorization to change system state.

## Diagnostics and knowledge matching
The diagnostics page accepts a free-form Hebrew or English problem description and searches a versioned knowledge catalog hosted at `data/diagnostics/catalog.json` in this GitHub repository. By default, each diagnosis downloads and validates the latest catalog from the public raw GitHub endpoint. The user can explicitly download the catalog to `%LOCALAPPDATA%\\WinPilot\\Knowledge` and select offline mode later. The app does not silently fall back to a stale local copy when online loading fails; it explains that the catalog could not be loaded. Matching uses deterministic token matching, curated aliases, symptom terms, and ranked matches, without requiring a local model, API key, or background process.

Each knowledge entry stores a stable ID, category, description, symptoms, keywords, suggested investigation checks, an evidence note, and optional source references. The JSON catalog has a schema version and catalog version; the client validates schema, required fields, and duplicate IDs before using it. A text match is only a lead: it is not proof that a fault exists. The current UI does not yet execute those checks or apply repairs. The next stages are to research and curate source-backed cases, add read-only evidence collectors, validate findings against the current machine, and only then expose approved repair actions.

The knowledge catalog must distinguish documented facts from community reports, record supported Windows versions and source dates, and avoid copying unverified commands into executable actions. A local semantic embedding model and optional local/API LLM can later improve interpretation, but the deterministic path must remain fully functional without AI.

## Action model
Every built-in or imported action must declare:
- Stable ID, name, description and category.
- Risk level and availability requirements.
- Parameters and required privileges.
- Execution implementation.
- Verification strategy.
- Undo/rollback strategy when possible.
- Export support and portability requirements.

The current `ActionPreflightService` evaluates declared availability, whether a supported Settings URI exists, and whether confirmation or administrator privileges would be required. It is a gate for future execution, not an executor. Planned actions are explicitly marked `NotImplemented` and cannot pass preflight.

## Execution safety
- Imported action packages are never executed automatically.
- Show a readable execution plan before privileged or destructive actions.
- Request elevation only for the specific operation that needs it.
- Record start, completion, result and error details locally.
- Verify the postcondition instead of trusting only the process exit code.
- Never claim an action is reversible unless a tested rollback exists.
- Discovery is read-only; no scan may silently modify settings.

## Export formats
- LNK: shortcut to an installed app, URI, or generated runner.
- PS1/CMD: inspectable scripts with explicit requirements.
- WPA: WinPilot action package (metadata, parameters, workflow and implementation).
- EXE: optional self-contained runner; it must not silently elevate or execute imported code.

## Current milestone
A Windows Settings-inspired WPF shell, a searchable hidden-capability catalog, and full/deep read-only discovery. CI build validation is enabled; local runtime validation on a Windows desktop is still required.


## Diagnostic evidence probes

The diagnostic knowledge catalog currently contains 22 issue families. Each catalog result can invoke an allowlisted read-only PowerShell probe through `DiagnosticProbeService`. Probe IDs are explicitly allowlisted; unknown IDs are rejected. The probes cover Explorer/ APK handlers and event history, memory and process usage, storage, DNS, application crashes, Windows Update services and events, DISM CheckHealth, Bluetooth, audio, printers, cameras, BugCheck/WHEA events, startup performance events, Plug and Play error states, Windows Search, power events, Defender status, activation status, Wi-Fi interface state, application compatibility events, and Firewall profile/rule state.

The user must approve each probe. Probe execution is bounded by a 45-second timeout. Probes are intended to be read-only and do not apply repairs, change services, disable security controls, delete caches, or modify Registry values. Event log messages are truncated before display. The current implementation is an initial probe set and requires validation across Windows editions, permissions, language settings, and hardware configurations. A probe returning no event does not prove that no issue occurred.
