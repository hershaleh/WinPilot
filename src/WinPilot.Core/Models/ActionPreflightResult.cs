namespace WinPilot.Core.Models;

public enum ActionReadiness
{
    Ready,
    ConfirmationRequired,
    AdministratorRequired,
    NotImplemented,
    Unsupported,
    Unavailable,
    Unknown,
    InvalidDefinition
}

public sealed record ActionPreflightResult(
    string ActionId,
    ActionReadiness Readiness,
    string Message,
    bool CanProceed,
    bool RequiresConfirmation,
    bool RequiresAdministrator);
