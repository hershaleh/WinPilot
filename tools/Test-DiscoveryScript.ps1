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

# Execute the read-only deep scan on the Windows runner and validate its JSON contract.
try {
    $runtimeOutput = Invoke-Expression $discoveryScript
    if ($runtimeOutput -isnot [string] -or [string]::IsNullOrWhiteSpace($runtimeOutput)) {
        throw "Discovery script did not return a JSON document."
    }

    $runtimeFindings = ConvertFrom-Json -InputObject $runtimeOutput -ErrorAction Stop
    if ($null -eq $runtimeFindings) {
        throw "Discovery script returned null instead of a findings array."
    }

    Write-Host ("Discovery runtime: OK ({0} findings)" -f @($runtimeFindings).Count)
}
catch {
    throw ("Discovery runtime validation failed: " + $_.Exception.Message)
}
