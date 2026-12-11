namespace WinPilot.Core.Models;

public enum ActionRisk
{
    ReadOnly,
    Low,
    Moderate,
    High,
    Critical
}

public enum ActionAvailability
{
    Available,
    RequiresAdministrator,
    Unsupported,
    Unavailable,
    NotImplemented,
    Unknown
}

public sealed record ActionDefinition(
    string Id,
    string Name,
    string Description,
    string Category,
    ActionRisk Risk,
    ActionAvailability Availability,
    string? SettingsUri = null,
    bool RequiresConfirmation = false);
