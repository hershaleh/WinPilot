$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '..\src\WinPilot.Core\Services\DiagnosticProbeService.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw
$pattern = '(?s)private const string Script = """\r?\n(?<script>.*?)\r?\n\s*""";'
$match = [regex]::Match($source, $pattern)
if (-not $match.Success) { throw "Could not locate diagnostic probe PowerShell script in $sourcePath" }

$probeScript = $match.Groups['script'].Value.Replace('__CHECK_ID__', 'explorer.apk-icons')
$tokens = $null
$parseErrors = $null
[System.Management.Automation.Language.Parser]::ParseInput($probeScript, [ref]$tokens, [ref]$parseErrors) | Out-Null
if ($parseErrors.Count -gt 0) {
    $details = $parseErrors | ForEach-Object { "Line $($_.Extent.StartLineNumber): $($_.Message)" }
    throw ("Diagnostic probe PowerShell syntax validation failed:" + [Environment]::NewLine + ($details -join [Environment]::NewLine))
}
Write-Host "Diagnostic probe PowerShell syntax: OK"
