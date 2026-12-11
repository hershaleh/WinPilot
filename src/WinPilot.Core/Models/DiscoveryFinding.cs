namespace WinPilot.Core.Models;

public sealed record DiscoveryFinding(
    string Category,
    string Name,
    string Value,
    string Source,
    string Confidence,
    string Details = "");
