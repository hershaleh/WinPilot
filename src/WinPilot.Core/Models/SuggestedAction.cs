namespace WinPilot.Core.Models;

public sealed record SuggestedAction(
    string Id,
    string Name,
    string Description,
    string Reason,
    string Target,
    string Category)
{
    public bool CanOpen =>
        Target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase) ||
        Target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
}
