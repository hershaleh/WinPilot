# WinPilot

**WinPilot** is a local-first Windows control and automation center.

The goal is to bring Windows settings, system tools, reusable actions, shortcuts, and multi-step automations into one clear application. The default interface is approachable; advanced system controls are available when needed.

## Current status

**Early development — foundation milestone**

The repository currently contains:
- A .NET 10 WPF solution.
- A separate core library for action definitions and the starter catalog.
- A Hebrew, right-to-left desktop shell.
- Quick links to selected Windows Settings pages.
- Initial architecture and safety guidelines.

The action engine, automation builder, package format, and standalone export are planned milestones; they are not implemented yet.

## Requirements

- Windows 10/11 (initial target: Windows 11)
- .NET 10 SDK
- Visual Studio 2022 with the .NET desktop development workload, or the .NET CLI

## Build

From the repository root:

```powershell
dotnet restore .\WinPilot.sln
dotnet build .\WinPilot.sln -c Release
dotnet run --project .\src\WinPilot.App\WinPilot.App.csproj
```

## Project layout

- `src/WinPilot.App` — WPF desktop application.
- `src/WinPilot.Core` — action models and core logic.
- `docs/ARCHITECTURE.md` — architecture and execution-safety principles.

## Safety principles

- Imported action packages must never run automatically.
- Privileged or destructive actions must show what they will change and request confirmation.
- Elevation should be requested only for the specific operation that needs it.
- Results should be verified, not inferred only from a process exit code.
- An action must not be described as reversible unless a tested rollback exists.

## License

License has not yet been selected.
