using System.Diagnostics;
using System.Text;
using System.Text.Json;
using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Read-only discovery using built-in Windows PowerShell and system inventory commands.
/// No discovered setting is modified by this service.
/// </summary>
public sealed class DiscoveryService
{
    private const string DiscoveryScriptTemplate = """
        $ErrorActionPreference = 'Continue'
        $DeepScan = __DEEP_SCAN__
        $items = [System.Collections.Generic.List[object]]::new()
        function Add-Finding([string]$category, [string]$name, [string]$value, [string]$source, [string]$confidence, [string]$details = '') {
            $items.Add([pscustomobject]@{ Category=$category; Name=$name; Value=$value; Source=$source; Confidence=$confidence; Details=$details }) | Out-Null
        }

        try {
            $os = Get-CimInstance Win32_OperatingSystem
            Add-Finding 'מערכת' 'מערכת הפעלה' "$($os.Caption) (Build $($os.BuildNumber))" 'Win32_OperatingSystem' 'גבוהה' "גרסה $($os.Version)"
            Add-Finding 'מערכת' 'ארכיטקטורה' $os.OSArchitecture 'Win32_OperatingSystem' 'גבוהה'
            Add-Finding 'מערכת' 'זמן פעולה מאז אתחול' ((Get-Date) - $os.LastBootUpTime).ToString() 'Win32_OperatingSystem' 'גבוהה'
        } catch {}

        try {
            Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object {
                $free = if ($_.Size -gt 0) { '{0:N1} GB free of {1:N1} GB' -f ($_.FreeSpace / 1GB), ($_.Size / 1GB) } else { 'לא זמין' }
                Add-Finding 'אחסון' "כונן $($_.DeviceID)" $free 'Win32_LogicalDisk' 'גבוהה' $_.VolumeName
            }
        } catch {}

        try {
            $activePower = (& powercfg.exe /getactivescheme 2>$null | Out-String).Trim()
            if ($activePower) { Add-Finding 'חשמל' 'תוכנית צריכת חשמל פעילה' $activePower 'powercfg' 'גבוהה' }
        } catch {}

        try {
            $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
            Add-Finding 'חומרה' 'מעבד' $cpu.Name 'Win32_Processor' 'גבוהה' "$($cpu.NumberOfCores) ליבות, $($cpu.NumberOfLogicalProcessors) מעבדים לוגיים"
            $ram = Get-CimInstance Win32_ComputerSystem
            Add-Finding 'חומרה' 'זיכרון RAM' ('{0:N1} GB' -f ($ram.TotalPhysicalMemory / 1GB)) 'Win32_ComputerSystem' 'גבוהה'
            Get-CimInstance Win32_VideoController | ForEach-Object { Add-Finding 'חומרה' 'מתאם תצוגה' $_.Name 'Win32_VideoController' 'גבוהה' }
        } catch {}

        try {
            $services = Get-CimInstance Win32_Service
            Add-Finding 'שירותים' 'מספר שירותים' ([string]@($services).Count) 'Win32_Service' 'גבוהה'
            $services | Where-Object { $_.StartMode -eq 'Auto' -and $_.State -ne 'Running' } | Select-Object -First 30 | ForEach-Object {
                Add-Finding 'שירותים' $_.DisplayName "$($_.State) / $($_.StartMode)" 'Win32_Service' 'גבוהה' $_.Name
            }
        } catch {}

        try {
            $processes = Get-Process | Sort-Object CPU -Descending | Select-Object -First 30
            Add-Finding 'תהליכים' 'תהליכים פעילים' ([string]@(Get-Process).Count) 'Get-Process' 'גבוהה'
            foreach ($processItem in $processes) {
                $cpu = if ($null -eq $processItem.CPU) { 'לא זמין' } else { [math]::Round($processItem.CPU, 1).ToString() + ' שניות CPU' }
                $memory = [math]::Round($processItem.WorkingSet64 / 1MB, 1)
                Add-Finding 'תהליכים' $processItem.ProcessName "$cpu · $memory MB RAM" 'Get-Process' 'גבוהה' "PID $($processItem.Id)"
            }
        } catch {}

        try {
            $adapters = Get-NetAdapter -ErrorAction Stop
            foreach ($adapter in $adapters) {
                Add-Finding 'רשת' $adapter.Name "$($adapter.Status) · $($adapter.InterfaceDescription)" 'Get-NetAdapter' 'גבוהה' "מהירות: $($adapter.LinkSpeed)"
            }
            Get-DnsClientServerAddress -ErrorAction SilentlyContinue | Where-Object { $_.ServerAddresses.Count -gt 0 } | ForEach-Object {
                Add-Finding 'רשת' "שרתי DNS · $($_.InterfaceAlias)" ($_.ServerAddresses -join ', ') 'Get-DnsClientServerAddress' 'גבוהה'
            }
        } catch {}

        try {
            Get-NetFirewallProfile -ErrorAction Stop | ForEach-Object {
                Add-Finding 'אבטחה' "Firewall · $($_.Name)" ([string]$_.Enabled) 'Get-NetFirewallProfile' 'גבוהה' 'True = פעיל'
            }
        } catch {}

        try {
            $tpm = Get-Tpm -ErrorAction Stop
            Add-Finding 'אבטחה' 'TPM נוכח' ([string]$tpm.TpmPresent) 'Get-Tpm' 'גבוהה'
            Add-Finding 'אבטחה' 'TPM מוכן' ([string]$tpm.TpmReady) 'Get-Tpm' 'גבוהה'
        } catch {}

        try {
            $defender = Get-MpComputerStatus -ErrorAction Stop
            Add-Finding 'אבטחה' 'Microsoft Defender Antivirus' ([string]$defender.AntivirusEnabled) 'Get-MpComputerStatus' 'גבוהה'
            Add-Finding 'אבטחה' 'הגנה בזמן אמת' ([string]$defender.RealTimeProtectionEnabled) 'Get-MpComputerStatus' 'גבוהה'
            Add-Finding 'אבטחה' 'גרסת חתימות Defender' $defender.AntivirusSignatureVersion 'Get-MpComputerStatus' 'גבוהה'
        } catch {}

        try {
            Get-BitLockerVolume -ErrorAction Stop | ForEach-Object {
                Add-Finding 'אבטחה' "BitLocker · $($_.MountPoint)" ([string]$_.ProtectionStatus) 'Get-BitLockerVolume' 'בינונית' ([string]$_.VolumeStatus)
            }
        } catch {}

        try {
            $secureBoot = Confirm-SecureBootUEFI -ErrorAction Stop
            Add-Finding 'אבטחה' 'Secure Boot' ([string]$secureBoot) 'Confirm-SecureBootUEFI' 'גבוהה'
        } catch {
            Add-Finding 'אבטחה' 'Secure Boot' 'לא ניתן לבדוק במצב האתחול הנוכחי' 'Confirm-SecureBootUEFI' 'נמוכה' $_.Exception.Message
        }

        try {
            $features = Get-WindowsOptionalFeature -Online -ErrorAction Stop | Where-Object { $_.State -eq 'Enabled' }
            Add-Finding 'תכונות Windows' 'תכונות אופציונליות פעילות' ([string]@($features).Count) 'Get-WindowsOptionalFeature' 'גבוהה'
            $features | Select-Object -First 25 | ForEach-Object { Add-Finding 'תכונות Windows' $_.FeatureName $_.State 'Get-WindowsOptionalFeature' 'גבוהה' }
        } catch {}

        try {
            $startup = Get-CimInstance Win32_StartupCommand
            Add-Finding 'אתחול' 'פריטי הפעלה אוטומטית' ([string]@($startup).Count) 'Win32_StartupCommand' 'גבוהה'
            $startup | Select-Object -First 30 | ForEach-Object { Add-Finding 'אתחול' $_.Name $_.Command 'Win32_StartupCommand' 'גבוהה' $_.Location }
        } catch {}

        try {
            $tasks = Get-ScheduledTask -ErrorAction Stop
            Add-Finding 'משימות מתוזמנות' 'מספר משימות' ([string]@($tasks).Count) 'Get-ScheduledTask' 'גבוהה'
            $tasks | Select-Object -First 40 | ForEach-Object {
                Add-Finding 'משימות מתוזמנות' ($_.TaskPath + $_.TaskName) ([string]$_.State) 'Get-ScheduledTask' 'גבוהה'
            }
        } catch {}

        try {
            $devices = Get-PnpDevice -PresentOnly -ErrorAction Stop
            Add-Finding 'התקנים' 'התקנים מחוברים' ([string]@($devices).Count) 'Get-PnpDevice' 'גבוהה'
            $devices | Where-Object { $_.Status -ne 'OK' } | Select-Object -First 25 | ForEach-Object {
                Add-Finding 'התקנים' $_.FriendlyName $_.Status 'Get-PnpDevice' 'גבוהה' $_.Class
            }
        } catch {}

        try {
            $paths = @(
                @{ Name='Sticky Keys'; Path='HKCU:\Control Panel\Accessibility\StickyKeys'; Value='Flags' },
                @{ Name='Filter Keys'; Path='HKCU:\Control Panel\Accessibility\Keyboard Response'; Value='Flags' },
                @{ Name='Toggle Keys'; Path='HKCU:\Control Panel\Accessibility\ToggleKeys'; Value='Flags' },
                @{ Name='Mouse Keys'; Path='HKCU:\Control Panel\Accessibility\MouseKeys'; Value='Flags' }
            )
            foreach ($entry in $paths) {
                $value = Get-ItemPropertyValue -Path $entry.Path -Name $entry.Value -ErrorAction SilentlyContinue
                if ($null -ne $value) { Add-Finding 'יכולות נסתרות · נגישות' $entry.Name ([string]$value) 'Accessibility Registry' 'בינונית' $entry.Path }
            }
        } catch {}

        if ($DeepScan) {
            # Read selected configuration and policy locations; do not recursively dump the registry.
            $registryPaths = @(
                @{ Label='Explorer Advanced'; Path='HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' },
                @{ Label='Desktop'; Path='HKCU:\Control Panel\Desktop' },
                @{ Label='Personalization'; Path='HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' },
                @{ Label='Accessibility'; Path='HKCU:\Control Panel\Accessibility' },
                @{ Label='System Policy'; Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' },
                @{ Label='Explorer Policy'; Path='HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer' },
                @{ Label='Machine Windows Policy'; Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows' },
                @{ Label='User Windows Policy'; Path='HKCU:\Software\Policies\Microsoft\Windows' },
                @{ Label='Machine Run'; Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' },
                @{ Label='User Run'; Path='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' }
            )
            function Add-RegistryKeyFindings([string]$path, [string]$label) {
                try {
                    if (-not (Test-Path -LiteralPath $path)) { return }
                    $keysToRead = @((Get-Item -LiteralPath $path -ErrorAction Stop))
                    $keysToRead += @(Get-ChildItem -LiteralPath $path -ErrorAction SilentlyContinue | Select-Object -First 60)
                    foreach ($registryKey in $keysToRead) {
                        try {
                            $key = Get-Item -LiteralPath $registryKey.PSPath -ErrorAction Stop
                            foreach ($valueName in $key.GetValueNames()) {
                                $value = $key.GetValue($valueName, $null, 'DoNotExpandEnvironmentNames')
                                if ($null -ne $value) {
                                    $displayValue = if ($value -is [byte[]]) { [BitConverter]::ToString($value) } elseif ($value -is [array]) { $value -join ', ' } else { [string]$value }
                                    $keyLabel = if ($key.Name -eq $path) { $label } else { $label + ' · ' + $key.PSChildName }
                                    Add-Finding 'Registry ומדיניות' "$keyLabel · $valueName" $displayValue 'Registry' 'בינונית' $key.Name
                                }
                            }
                        } catch {}
                    }
                } catch {}
            }
            foreach ($entry in $registryPaths) {
                Add-RegistryKeyFindings $entry.Path $entry.Label
            }

            try {
                $apps = @()
                $uninstallPaths = @(
                    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
                    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
                    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
                )
                foreach ($path in $uninstallPaths) {
                    $apps += Get-ItemProperty -Path $path -ErrorAction SilentlyContinue |
                        Where-Object { $_.DisplayName } |
                        Select-Object DisplayName, DisplayVersion, Publisher
                }
                Add-Finding 'תוכנות' 'תוכנות מותקנות שהתגלו' ([string]@($apps | Sort-Object DisplayName -Unique).Count) 'Uninstall Registry' 'גבוהה'
                $apps | Sort-Object DisplayName -Unique | Select-Object -First 100 | ForEach-Object {
                    Add-Finding 'תוכנות' $_.DisplayName $_.DisplayVersion 'Uninstall Registry' 'גבוהה' $_.Publisher
                }
            } catch {}

            try {
                $capabilities = Get-WindowsCapability -Online -ErrorAction Stop
                Add-Finding 'יכולות Windows' 'מספר יכולות מערכת' ([string]@($capabilities).Count) 'Get-WindowsCapability' 'גבוהה'
                $capabilities | Where-Object { $_.State -ne 'NotPresent' } | ForEach-Object {
                    Add-Finding 'יכולות Windows' $_.Name $_.State 'Get-WindowsCapability' 'גבוהה' $_.DisplayName
                }
            } catch {}

        }

        try {
            ConvertTo-Json -InputObject @($items.ToArray()) -Depth 4 -Compress
        } catch {
            '[]'
        }
        """;

    public async Task<IReadOnlyList<DiscoveryFinding>> ScanAsync(bool deepScan = false, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("סריקת WinPilot זמינה ב-Windows בלבד.");

        var script = DiscoveryScriptTemplate.Replace("__DEEP_SCAN__", deepScan ? "$true" : "$false", StringComparison.Ordinal);
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        var output = await outputTask;
        var error = await errorTask;

        if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                ? "סריקת Windows נכשלה."
                : error.Trim());

        if (string.IsNullOrWhiteSpace(output))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<DiscoveryFinding>>(output,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("לא ניתן לפענח את תוצאות הסריקה.", ex);
        }
    }
}
