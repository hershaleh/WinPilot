# WinPilot Architecture

## Product direction
WinPilot is a local-first Windows control and automation application.
The default experience is approachable; advanced capabilities are available in an explicit advanced mode.

## Projects
- `WinPilot.App`: WPF desktop application and presentation layer.
- `WinPilot.Core`: platform-independent action definitions and catalog contracts.

## Action model
Every built-in or imported action must declare:
- Stable ID, name, description and category.
- Risk level and availability requirements.
- Parameters and required privileges (to be expanded).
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

## Export formats
- LNK: shortcut to an installed app, URI, or generated runner.
- PS1/CMD: inspectable scripts with explicit requirements.
- WPA: WinPilot action package (metadata, parameters, workflow and implementation).
- EXE: optional self-contained runner; it must not silently elevate or execute imported code.

## Initial milestone
Create a working WPF shell, starter action catalog, and safe navigation to Windows Settings pages.
