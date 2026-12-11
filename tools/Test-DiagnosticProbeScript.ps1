$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '..\src\WinPilot.Core\Services\DiagnosticProbeService.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw
$pattern = '(?s)private const string Script = """\r?\n(?<script>.*?)\r?\n\s*""";'
$match = [regex]::Match($source, $pattern)
if (-not $match.Success) { throw "Could not locate diagnostic probe PowerShell script in $sourcePath" }

$diagnosticIds = @(
    'explorer.apk-icons', 'explorer.hangs', 'system.memory-pressure', 'storage.low-space',
    'network.dns-resolution', 'app.crashes', 'windows.update-failures', 'windows.system-file-corruption',
    'device.bluetooth', 'device.audio', 'device.printer', 'device.camera', 'system.blue-screen',
    'system.startup-slow', 'system.device-errors', 'system.search', 'system.shutdown',
    'security.defender', 'system.activation', 'network.wifi', 'system.app-compatibility', 'network.firewall'
)

foreach ($id in $diagnosticIds) {
    $probeScript = $match.Groups['script'].Value.Replace('__CHECK_ID__', $id)
    $tokens = $null
    $parseErrors = $null
    [System.Management.Automation.Language.Parser]::ParseInput($probeScript, [ref]$tokens, [ref]$parseErrors) | Out-Null
    if ($parseErrors.Count -gt 0) {
        $details = $parseErrors | ForEach-Object { "Line $($_.Extent.StartLineNumber): $($_.Message)" }
        throw ("Diagnostic probe PowerShell syntax failed for ${id}:" + [Environment]::NewLine + ($details -join [Environment]::NewLine))
    }
}

Write-Host "Diagnostic probe PowerShell syntax: OK ($($diagnosticIds.Count) diagnostic IDs)"
