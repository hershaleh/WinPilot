$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '..\src\WinPilot.Core\Services\DiscoveryService.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw

$pattern = '(?s)private const string DiscoveryScriptTemplate = """\r?\n(?<script>.*?)\r?\n\s*""";'
$match = [regex]::Match($source, $pattern)

if (-not $match.Success) {
    throw "Could not locate the embedded PowerShell discovery script in $sourcePath"
}

$discoveryScript = $match.Groups['script'].Value.Replace('__DEEP_SCAN__', '$true')
$tokens = $null
$parseErrors = $null
[System.Management.Automation.Language.Parser]::ParseInput(
    $discoveryScript,
    [ref]$tokens,
    [ref]$parseErrors
) | Out-Null

if ($parseErrors.Count -gt 0) {
    $details = $parseErrors | ForEach-Object {
        "Line $($_.Extent.StartLineNumber): $($_.Message)"
    }
    throw ("Discovery PowerShell syntax validation failed:" + [Environment]::NewLine + ($details -join [Environment]::NewLine))
}

Write-Host "Discovery PowerShell syntax: OK"
