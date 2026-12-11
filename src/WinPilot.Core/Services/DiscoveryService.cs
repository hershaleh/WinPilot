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
    private const string DiscoveryScript = """
        $ErrorActionPreference = 'Continue'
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

        try {
            ConvertTo-Json -InputObject @($items.ToArray()) -Depth 4 -Compress
        } catch {
            '[]'
        }
        """;

    public async Task<IReadOnlyList<DiscoveryFinding>> ScanAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("סריקת WinPilot זמינה ב-Windows בלבד.");

        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(DiscoveryScript));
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
