using System.Text.RegularExpressions;

namespace WinPilot.Core.Services;

/// <summary>Conservative correlation helpers for Shell extension diagnostic evidence.</summary>
public static partial class ShellExtensionCorrelation
{
    [GeneratedRegex(@"(?im)Faulting module name:\s*([^,\r\n]+)", RegexOptions.CultureInvariant)]
    private static partial Regex FaultingModuleRegex();

    public static string? ExtractFaultingModule(string? eventMessage)
    {
        if (string.IsNullOrWhiteSpace(eventMessage))
            return null;

        var match = FaultingModuleRegex().Match(eventMessage);
        return match.Success ? match.Groups[1].Value.Trim().Trim('"') : null;
    }

    public static string? FindOwningProduct(
        string? dllPath,
        IEnumerable<(string DisplayName, string? InstallLocation, string? ProductName)> products)
    {
        if (string.IsNullOrWhiteSpace(dllPath))
            return null;

        var normalizedDll = NormalizePath(dllPath);
        var pathMatches = products
            .Where(p => !string.IsNullOrWhiteSpace(p.InstallLocation))
            .Where(p => IsWithinDirectory(normalizedDll, NormalizePath(p.InstallLocation!)))
            .Select(p => p.DisplayName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (pathMatches.Length == 1)
            return pathMatches[0];

        if (pathMatches.Length > 1)
            return null;

        return null;
    }

    private static string NormalizePath(string path) =>
        path.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');

    private static bool IsWithinDirectory(string filePath, string directory) =>
        filePath.Equals(directory, StringComparison.OrdinalIgnoreCase) ||
        filePath.StartsWith(directory + "\\", StringComparison.OrdinalIgnoreCase);
}
