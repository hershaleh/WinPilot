# WinPilot Architecture

## Product direction
WinPilot is a local-first Windows control and automation application. Its interaction design follows Windows 11 Settings: light surfaces, a persistent navigation pane, restrained accent color, clear typography, compact settings cards, and consistent in-app dialogs. The interface is Hebrew and right-to-left.

The default experience is approachable; advanced capabilities are available in an explicit advanced mode.

## Projects
- `WinPilot.App`: WPF desktop application and presentation layer.
- `WinPilot.Core`: platform-independent models, catalogs, and discovery contracts.

## Windows discovery
Discovery is a first-class subsystem, not a manually maintained list of settings.

The initial read-only scanner gathers information from built-in Windows sources:
- CIM/WMI inventory for OS, CPU, memory, graphics, and services.
- PowerShell networking cmdlets for adapters and DNS.
- Windows Firewall, TPM, and Secure Boot status.
- Optional Windows features, startup entries, scheduled tasks, and present PnP devices.
- Selected accessibility configuration values from the current user's registry hive.

Every finding records its category, display name, observed value, source, confidence, and optional details. A scan must not change system state. Unsupported sources may be unavailable on a particular Windows edition or session; that must not be interpreted as proof that a capability does not exist.

## Hidden capabilities
The hidden-capability catalog is separate from the live machine scan. It contains documented Settings URIs, commands, shell identifiers, accessibility features, and other advanced mechanisms that may not have a visible Settings toggle.

Catalog entries must eventually include:
- Supported Windows versions and applicability checks.
- Discovery source and documentation.
- Risk, privilege requirements, and execution method.
- Verification and rollback strategy where applicable.

A catalog entry is not proof that the feature is present or usable on the current machine. Before offering execution, WinPilot must validate the target and explain the effect.

## Action model
Every built-in or imported action must declare:
- Stable ID, name, description and category.
- Risk level and availability requirements.
- Parameters and required privileges.
- Execution implementation.
- Verification strategy.
- Undo/rollback strategy when possible.
- Export support and portability requirements.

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
A WPF shell styled after Windows 11 Settings, an initial hidden-capabilities catalog, and a read-only PowerShell discovery scanner. Local build and runtime validation are still required.
