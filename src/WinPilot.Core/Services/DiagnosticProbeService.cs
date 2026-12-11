using System.Diagnostics;
using System.Text;
using System.Text.Json;
using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Runs bounded, read-only Windows checks for selected diagnostic patterns.
/// It never changes settings, disables components, or applies repairs.
/// </summary>
public sealed class DiagnosticProbeService
{
    private const string Script = """
        $ErrorActionPreference = 'SilentlyContinue'
        $id = '__CHECK_ID__'
        $items = [System.Collections.Generic.List[object]]::new()
        function Add-Evidence([string]$title,[string]$status,[string]$details,[string]$source,[string]$confidence='בינונית') {
            $items.Add([pscustomobject]@{ Title=$title; Status=$status; Details=$details; Source=$source; Confidence=$confidence }) | Out-Null
        }

        switch ($id) {
            'explorer.apk-icons' {
                $assoc = cmd.exe /c 'assoc .apk' 2>$null
                Add-Evidence 'שיוך סיומת APK' $(if($assoc){'נמצא'}else{'לא נמצא'}) ([string]$assoc) 'assoc .apk'
                $progId = if ($assoc -match '=(.+)$') { $Matches[1].Trim() } else { $null }
                if ($progId) {
                    $open = Get-ItemProperty -LiteralPath ('Registry::HKEY_CLASSES_ROOT\' + $progId) -ErrorAction SilentlyContinue
                    Add-Evidence 'ProgID של APK' $progId ([string]$open.'(default)') 'HKEY_CLASSES_ROOT'
                }
                $handlerRoots = @(
                    'Registry::HKEY_CLASSES_ROOT\*\shellex\IconHandler',
                    'Registry::HKEY_CLASSES_ROOT\SystemFileAssociations\.apk\shellex',
                    'Registry::HKEY_CLASSES_ROOT\.apk\shellex',
                    'Registry::HKEY_CLASSES_ROOT\CLSID'
                )
                foreach($root in $handlerRoots[0..2]) {
                    if(Test-Path -LiteralPath $root) {
                        Get-ChildItem -LiteralPath $root -ErrorAction SilentlyContinue | Select-Object -First 30 | ForEach-Object {
                            Add-Evidence 'רכיב Shell רשום' $_.PSChildName $_.Name $root 'בינונית'
                        }
                    } else { Add-Evidence 'מיקום Handler' 'לא קיים' $root 'Registry' 'גבוהה' }
                }
                $handlerParents = @(
                    'Registry::HKEY_CLASSES_ROOT\\.apk\\shellex',
                    ('Registry::HKEY_CLASSES_ROOT\\' + $(if($progId){$progId}else{'.apk'}) + '\\shellex'),
                    'Registry::HKEY_CLASSES_ROOT\\SystemFileAssociations\\.apk\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\*\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\AllFilesystemObjects\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\Directory\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\Folder\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\Drive\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\Directory\\Background\\shellex',
                    'Registry::HKEY_CLASSES_ROOT\\SystemFileAssociations\\.exe\\shellex'
                )
                $handlerKeys = [System.Collections.Generic.List[string]]::new()
                foreach($parent in $handlerParents) {
                    if(Test-Path -LiteralPath $parent) {
                        foreach($child in (Get-ChildItem -LiteralPath $parent -ErrorAction SilentlyContinue | Select-Object -First 80)) {
                            $handlerKeys.Add($child.PSPath)
                            foreach($nested in (Get-ChildItem -LiteralPath $child.PSPath -ErrorAction SilentlyContinue | Select-Object -First 40)) {
                                $handlerKeys.Add($nested.PSPath)
                            }
                        }
                    }
                }
                $seenClsids = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
                foreach($handlerKey in $handlerKeys) {
                    $handler = Get-ItemProperty -LiteralPath $handlerKey -ErrorAction SilentlyContinue
                    $clsid = [string]$handler.'(default)'
                    if($clsid -match '^\\{[0-9A-Fa-f-]{36}\\}$' -and $seenClsids.Add($clsid)) {
                        $serverKey = 'Registry::HKEY_CLASSES_ROOT\\CLSID\\' + $clsid + '\\InprocServer32'
                        $server = Get-ItemProperty -LiteralPath $serverKey -ErrorAction SilentlyContinue
                        $rawDll = [string]$server.'(default)'
                        if($rawDll) {
                            $dllPath = [Environment]::ExpandEnvironmentVariables(($rawDll -replace '^"(.+?)".*$','$1'))
                            $file = Get-Item -LiteralPath $dllPath -ErrorAction SilentlyContinue
                            $version = if($file){$file.VersionInfo}else{$null}
                            $signature = if($file){Get-AuthenticodeSignature -LiteralPath $dllPath -ErrorAction SilentlyContinue}else{$null}
                            $publisher = if($version -and $version.CompanyName){$version.CompanyName}elseif($signature -and $signature.SignerCertificate){$signature.SignerCertificate.Subject}else{'לא זוהה'}
                            $product = if($version -and $version.ProductName){$version.ProductName}else{'לא זוהה'}
                            $owner = 'לא זוהה'
                            if($file) {
                                $uninstallRoots = @('Registry::HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall','Registry::HKEY_LOCAL_MACHINE\\SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall','Registry::HKEY_CURRENT_USER\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall')
                                foreach($uninstallRoot in $uninstallRoots) {
                                    foreach($appKey in (Get-ChildItem -LiteralPath $uninstallRoot -ErrorAction SilentlyContinue)) {
                                        $app = Get-ItemProperty -LiteralPath $appKey.PSPath -ErrorAction SilentlyContinue
                                        $installRoot = if($app.InstallLocation){([string]$app.InstallLocation).TrimEnd([char[]]@('\\','/'))}else{$null}
                                        if($app.DisplayName -and $installRoot -and ($dllPath.Equals($installRoot,[System.StringComparison]::OrdinalIgnoreCase) -or $dllPath.StartsWith($installRoot + '\\',[System.StringComparison]::OrdinalIgnoreCase))) {
                                            $owner = [string]$app.DisplayName
                                            break
                                        }
                                    }
                                    if($owner -ne 'לא זוהה'){break}
                                }
                            }
                            Add-Evidence 'רכיב Shell — DLL' $clsid ("מיקום: $handlerKey · DLL: $dllPath · מוצר: $product · מפרסם: $publisher · תוכנה משויכת: $owner · גרסה: $($version.FileVersion) · חתימה: $($signature.Status)") 'Registry CLSID / file metadata / Authenticode / Uninstall registry' 'בינונית'
                        } else {
                            Add-Evidence 'רכיב Shell — CLSID' $clsid ("לא נמצא InprocServer32 · מיקום: $handlerKey") 'Registry CLSID' 'בינונית'
                        }
                    }
                }
                $iconKey = 'Registry::HKEY_CLASSES_ROOT\' + $(if($progId){$progId}else{'.apk'}) + '\DefaultIcon'
                if(Test-Path -LiteralPath $iconKey) {
                    $defaultIcon = Get-ItemProperty -LiteralPath $iconKey
                    Add-Evidence 'DefaultIcon' 'נמצא' ([string]$defaultIcon.'(default)') $iconKey 'גבוהה'
                } else { Add-Evidence 'DefaultIcon' 'לא נמצא' $iconKey 'Registry' 'בינונית' }
                $shellApps = Get-ChildItem 'Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved' -ErrorAction SilentlyContinue
                foreach($item in ($shellApps | Select-Object -First 40)) {
                    $name = (Get-ItemProperty -LiteralPath $item.PSPath).'(default)'
                    if($name) { Add-Evidence 'Shell Extension מאושרת' $item.PSChildName ([string]$name) 'Shell Extensions Approved' 'נמוכה' }
                }
                Add-Evidence 'הערת אבחון' 'נדרש אימות' 'רישום Handler אינו מוכיח שהוא פעיל או גורם לתקלה. נדרשת הצלבה עם אירועי Explorer ובדיקה מבוקרת.' 'WinPilot' 'גבוהה'
            }
            'explorer.hangs' {
                $since = (Get-Date).AddDays(-7)
                $events = Get-WinEvent -FilterHashtable @{LogName='Application'; StartTime=$since; Id=1000,1001,1002} -MaxEvents 100 |
                    Where-Object { $_.Message -match 'explorer.exe|Windows Explorer' } | Select-Object -First 20
                foreach($event in $events) {
                    $msg = ($event.Message -replace '\\s+',' ').Trim()
                    if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    $module = if($event.Message -match '(?im)Faulting module name:\\s*([^,\\r\\n]+)'){$Matches[1].Trim().Trim('"')}else{$null}
                    if($module){
                        Add-Evidence 'מודול שדווח באירוע Explorer' $module $msg 'Application Event Log · Faulting module' 'גבוהה'
                        $moduleLeaf = [System.IO.Path]::GetFileName($module)
                        if($moduleLeaf -and $moduleLeaf -notin @('ntdll.dll','kernelbase.dll','kernel32.dll','ucrtbase.dll')) {
                            $shellRoots = @('Registry::HKEY_CLASSES_ROOT\\*\\shellex','Registry::HKEY_CLASSES_ROOT\\AllFilesystemObjects\\shellex','Registry::HKEY_CLASSES_ROOT\\Directory\\shellex','Registry::HKEY_CLASSES_ROOT\\Folder\\shellex','Registry::HKEY_CLASSES_ROOT\\Drive\\shellex','Registry::HKEY_CLASSES_ROOT\\Directory\\Background\\shellex','Registry::HKEY_CLASSES_ROOT\\SystemFileAssociations\\.apk\\shellex')
                            $matched = $false
                            foreach($root in $shellRoots) {
                                foreach($kind in (Get-ChildItem -LiteralPath $root -ErrorAction SilentlyContinue | Select-Object -First 80)) {
                                    $candidateKeys = @($kind) + @(Get-ChildItem -LiteralPath $kind.PSPath -ErrorAction SilentlyContinue | Select-Object -First 60)
                                    foreach($handler in $candidateKeys) {
                                        $clsid = [string](Get-ItemProperty -LiteralPath $handler.PSPath -ErrorAction SilentlyContinue).'(default)'
                                        if($clsid -match '^\\{[0-9A-Fa-f-]{36}\\}
                            if(-not $matched){Add-Evidence 'בדיקת מודול מול Shell Extensions' $module 'לא נמצאה התאמה לפי שם קובץ בלבד במיקומי Shell שנבדקו.' 'Registry Shell Extensions' 'נמוכה'}
                        }
                    }
                    Add-Evidence 'אירוע Explorer מהשבוע האחרון' ("Event " + $event.Id) $msg 'Application Event Log' 'גבוהה'
                }
                if(-not $events){Add-Evidence 'אירועי Explorer' 'לא נמצאו אירועים תואמים' 'לא נמצאו אירועי 1000/1001/1002 תואמים בשבעת הימים האחרונים.' 'Application Event Log' 'בינונית'}
                $proc = Get-Process explorer -ErrorAction SilentlyContinue
                foreach($p in $proc){Add-Evidence 'תהליך Explorer' 'פעיל' ("PID $($p.Id), RAM {0:N0} MB" -f ($p.WorkingSet64/1MB)) 'Get-Process' 'גבוהה'}
            }
            'system.memory-pressure' {
                $os=Get-CimInstance Win32_OperatingSystem
                $cs=Get-CimInstance Win32_ComputerSystem
                $free=[math]::Round($os.FreePhysicalMemory/1MB,2)
                $total=[math]::Round($cs.TotalPhysicalMemory/1GB,2)
                $pct=if($total -gt 0){[math]::Round(($free/($total*1024))*100,1)}else{0}
                Add-Evidence 'זיכרון פיזי פנוי' "$free GB" "מתוך $total GB RAM · כ-$pct% פנוי" 'Win32_OperatingSystem' 'גבוהה'
                Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 12 | ForEach-Object {
                    Add-Evidence 'תהליך עתיר זיכרון' $_.ProcessName ("PID $($_.Id) · {0:N0} MB" -f ($_.WorkingSet64/1MB)) 'Get-Process' 'גבוהה'
                }
                $counter=Get-Counter '\Memory\Committed Bytes' -ErrorAction SilentlyContinue
                if($counter){Add-Evidence 'זיכרון מחויב' 'נמדד' ("{0:N0} MB" -f ($counter.CounterSamples[0].CookedValue/1MB)) 'Performance Counter' 'בינונית'}
            }
            'storage.low-space' {
                Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object {
                    $free=if($_.Size -gt 0){[math]::Round($_.FreeSpace/1GB,2)}else{0}
                    $pct=if($_.Size -gt 0){[math]::Round(100*$_.FreeSpace/$_.Size,1)}else{0}
                    Add-Evidence "נפח פנוי $($_.DeviceID)" "$free GB" "$pct% פנוי מתוך $([math]::Round($_.Size/1GB,1)) GB" 'Win32_LogicalDisk' 'גבוהה'
                }
                Get-WinEvent -FilterHashtable @{LogName='System'; StartTime=(Get-Date).AddDays(-7)} -MaxEvents 100 |
                    Where-Object { $_.ProviderName -match 'disk|storahci|stornvme|Ntfs' -and $_.Level -le 3 } | Select-Object -First 10 |
                    ForEach-Object { Add-Evidence 'אירוע אחסון' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'System Event Log' 'בינונית' }
            }
            'network.dns-resolution' {
                Get-DnsClientServerAddress | Where-Object {$_.ServerAddresses.Count -gt 0} | ForEach-Object {
                    Add-Evidence "שרתי DNS · $($_.InterfaceAlias)" 'מוגדרים' ($_.ServerAddresses -join ', ') 'Get-DnsClientServerAddress' 'גבוהה'
                }
                foreach($hostName in @('www.microsoft.com','github.com')) {
                    try {
                        $resolved=[System.Net.Dns]::GetHostAddresses($hostName) | Select-Object -First 2
                        Add-Evidence "בדיקת DNS · $hostName" 'הצליח' (($resolved.IPAddressToString) -join ', ') 'System.Net.Dns' 'גבוהה'
                    } catch { Add-Evidence "בדיקת DNS · $hostName" 'נכשל' $_.Exception.Message 'System.Net.Dns' 'גבוהה' }
                }
            }
            'app.crashes' {
                $since=(Get-Date).AddDays(-7)
                $events=Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=$since;Id=1000,1001,1002} -MaxEvents 100
                foreach($event in ($events | Select-Object -First 30)) {
                    $msg=($event.Message -replace '\s+',' ').Trim()
                    if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    Add-Evidence 'אירוע שגיאה ביישום' ("Event $($event.Id) · $($event.TimeCreated)") $msg 'Application Event Log' 'גבוהה'
                }
                if(-not $events){Add-Evidence 'אירועי יישומים' 'לא נמצאו אירועים' 'לא נמצאו אירועי Application Error/Hang בשבעת הימים האחרונים.' 'Application Event Log' 'בינונית'}
            }
            'windows.update-failures' {
                $services=@('wuauserv','BITS','cryptsvc','UsoSvc')
                foreach($name in $services){$svc=Get-Service -Name $name -ErrorAction SilentlyContinue; if($svc){Add-Evidence "שירות $name" ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}}
                $events=Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-14)} -MaxEvents 150 |
                    Where-Object {$_.ProviderName -match 'WindowsUpdateClient|Service Control Manager'} | Select-Object -First 25
                foreach($event in $events){$msg=($event.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע עדכון/שירות' ("Event $($event.Id) · $($event.TimeCreated)") $msg $event.ProviderName 'בינונית'}
                $os=Get-CimInstance Win32_OperatingSystem
                Add-Evidence 'גרסת Windows' "$($os.Caption) · Build $($os.BuildNumber)" $os.Version 'Win32_OperatingSystem' 'גבוהה'
            }
            'windows.system-file-corruption' {
                $dismOutput = (& dism.exe /Online /Cleanup-Image /CheckHealth 2>&1 | Out-String).Trim()
                if($dismOutput.Length -gt 1200){$dismOutput=$dismOutput.Substring(0,1200)}
                Add-Evidence 'DISM CheckHealth' 'הושלם' $dismOutput 'DISM' 'בינונית'
                $sfc=Get-Command sfc.exe -ErrorAction SilentlyContinue
                Add-Evidence 'System File Checker' $(if($sfc){'זמין'}else{'לא נמצא'}) 'זוהה כלי SFC. לא בוצעה סריקת תיקון.' 'sfc.exe' 'גבוהה'
            }
            'device.bluetooth' {
                Get-PnpDevice -Class Bluetooth -ErrorAction SilentlyContinue | ForEach-Object { Add-Evidence 'מתאם/התקן Bluetooth' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
                $svc=Get-Service bthserv -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Bluetooth Support Service' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
            }
            'device.audio' {
                foreach($name in @('Audiosrv','AudioEndpointBuilder')){$svc=Get-Service $name -ErrorAction SilentlyContinue;if($svc){Add-Evidence "שירות $name" ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}}
                Get-PnpDevice -Class Media -ErrorAction SilentlyContinue | Select-Object -First 25 | ForEach-Object { Add-Evidence 'התקן שמע' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
            }
            'device.printer' {
                $svc=Get-Service Spooler -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Print Spooler' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
                Get-Printer -ErrorAction SilentlyContinue | Select-Object -First 30 | ForEach-Object { Add-Evidence 'מדפסת מותקנת' ([string]$_.PrinterStatus) $_.Name 'Get-Printer' 'גבוהה' }
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-PrintService/Operational';StartTime=(Get-Date).AddDays(-7)} -MaxEvents 30 | ForEach-Object { Add-Evidence 'אירוע PrintService' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'PrintService' 'בינונית' }
            }
            'device.camera' {
                Get-PnpDevice -Class Camera -ErrorAction SilentlyContinue | ForEach-Object { Add-Evidence 'מצלמה' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
                Get-PnpDevice -Class Image -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { Add-Evidence 'התקן תמונה' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'בינונית' }
            }
            'system.blue-screen' {
                $events=Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-30);Id=41,1001,17,18,19} -MaxEvents 60
                foreach($event in ($events | Where-Object {$_.ProviderName -match 'BugCheck|WHEA|Kernel-Power'} | Select-Object -First 30)) {
                    $msg=($event.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    Add-Evidence 'אירוע קריסה/חומרה' ("$($event.ProviderName) · Event $($event.Id) · $($event.TimeCreated)") $msg 'System Event Log' 'גבוהה'
                }
                Get-ChildItem "$env:SystemRoot\Minidump" -Filter '*.dmp' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 10 | ForEach-Object { Add-Evidence 'קובץ Minidump' ([string]$_.LastWriteTime) $_.Name 'Minidump folder (metadata only)' 'גבוהה' }
            }
            'system.startup-slow' {
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Diagnostics-Performance/Operational';StartTime=(Get-Date).AddDays(-14)} -MaxEvents 80 | Where-Object {$_.Id -ge 100 -and $_.Id -le 199} | Select-Object -First 25 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע ביצועי אתחול' ("Event $($_.Id) · $($_.TimeCreated)") $msg 'Diagnostics-Performance' 'גבוהה' }
                Get-CimInstance Win32_StartupCommand | Select-Object -First 30 | ForEach-Object { Add-Evidence 'פריט אתחול' $_.Name $_.Command 'Win32_StartupCommand' 'בינונית' }
            }
            'system.device-errors' {
                $entities = Get-CimInstance Win32_PnPEntity -ErrorAction SilentlyContinue
                Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object {$_.Status -ne 'OK'} | Select-Object -First 50 | ForEach-Object {
                    $device = $_
                    $entity = $entities | Where-Object {$_.PNPDeviceID -eq $device.InstanceId} | Select-Object -First 1
                    $problem = if($entity){$entity.ConfigManagerErrorCode}else{'לא זמין'}
                    Add-Evidence 'התקן עם מצב חריג' ([string]$device.Status) "$($device.FriendlyName) · ProblemCode $problem" 'Get-PnpDevice / Win32_PnPEntity' 'גבוהה'
                }
            }
            'system.search' {
                $svc=Get-Service WSearch -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Windows Search' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Search/Operational';StartTime=(Get-Date).AddDays(-7)} -MaxEvents 30 | ForEach-Object {Add-Evidence 'אירוע Windows Search' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'Search Event Log' 'בינונית'}
            }
            'system.shutdown' {
                Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-14);Id=1,12,13,41,42,107,109,1074,6005,6006,6008} -MaxEvents 60 | Select-Object -First 35 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 400){$msg=$msg.Substring(0,400)}; Add-Evidence 'אירוע כיבוי/שינה' ("Event $($_.Id) · $($_.TimeCreated)") $msg $_.ProviderName 'בינונית' }
            }
            'security.defender' {
                try{$status=Get-MpComputerStatus -ErrorAction Stop; Add-Evidence 'Defender Antivirus' ([string]$status.AntivirusEnabled) "Real-time protection: $($status.RealTimeProtectionEnabled) · Signature: $($status.AntivirusSignatureVersion)" 'Get-MpComputerStatus' 'גבוהה'}catch{Add-Evidence 'מצב Defender' 'לא זמין' $_.Exception.Message 'Get-MpComputerStatus' 'נמוכה'}
                $svc=Get-Service WinDefend -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'WinDefend service' ([string]$svc.Status) $svc.StartType 'Get-Service' 'בינונית'}
            }
            'system.activation' {
                $products=Get-CimInstance SoftwareLicensingProduct -Filter "PartialProductKey IS NOT NULL" -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Windows'}
                foreach($p in $products){Add-Evidence 'מצב רישוי Windows' ([string]$p.LicenseStatus) "$($p.Name) · Partial key suffix: $($p.PartialProductKey)" 'SoftwareLicensingProduct' 'בינונית'}
            }
            'network.wifi' {
                Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Wi-Fi|Wireless' -or $_.InterfaceDescription -match 'Wi-Fi|Wireless'} | ForEach-Object {Add-Evidence 'מתאם Wi-Fi' ([string]$_.Status) $_.InterfaceDescription 'Get-NetAdapter' 'גבוהה'}
                $wlan=(& netsh.exe wlan show interfaces 2>&1 | Out-String).Trim()
                if($wlan.Length -gt 1800){$wlan=$wlan.Substring(0,1800)}
                Add-Evidence 'מצב ממשק WLAN' 'נאסף' $wlan 'netsh wlan show interfaces' 'בינונית'
            }
            'system.app-compatibility' {
                Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=(Get-Date).AddDays(-14);Id=33,59,1000,1001} -MaxEvents 80 | Select-Object -First 30 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע תאימות/יישום' ("Event $($_.Id) · $($_.TimeCreated)") $msg $_.ProviderName 'בינונית' }
            }
            'network.firewall' {
                Get-NetFirewallProfile -ErrorAction SilentlyContinue | ForEach-Object {Add-Evidence "Firewall · $($_.Name)" ([string]$_.Enabled) "Default inbound: $($_.DefaultInboundAction) · outbound: $($_.DefaultOutboundAction)" 'Get-NetFirewallProfile' 'גבוהה'}
                $rules=Get-NetFirewallRule -Enabled True -ErrorAction SilentlyContinue
                Add-Evidence 'כללי Firewall פעילים' ([string]@($rules).Count) 'נספרו כללים פעילים בלבד; לא בוצע שינוי.' 'Get-NetFirewallRule' 'בינונית'
            }
        }
        ConvertTo-Json -InputObject @($items.ToArray()) -Depth 4 -Compress
        """;

    private static readonly HashSet<string> AllowedIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.apk-icons", "explorer.hangs", "system.memory-pressure",
        "storage.low-space", "network.dns-resolution", "app.crashes",
        "windows.update-failures", "windows.system-file-corruption",
        "device.bluetooth", "device.audio", "device.printer", "device.camera",
        "system.blue-screen", "system.startup-slow", "system.device-errors",
        "system.search", "system.shutdown", "security.defender", "system.activation",
        "network.wifi", "system.app-compatibility", "network.firewall"
    };

    public bool Supports(string diagnosticId) => AllowedIds.Contains(diagnosticId);

    public async Task<DiagnosticEvidenceReport> RunAsync(string diagnosticId, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("בדיקות אבחון זמינות ב-Windows בלבד.");
        if (!AllowedIds.Contains(diagnosticId))
            throw new ArgumentException("סוג האבחון אינו מאושר.", nameof(diagnosticId));

        var script = Script.Replace("__CHECK_ID__", diagnosticId, StringComparison.Ordinal);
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
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch {} throw; }

        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "בדיקת האבחון נכשלה." : error.Trim());

        List<DiagnosticEvidence> evidence = string.IsNullOrWhiteSpace(output)
            ? []
            : JsonSerializer.Deserialize<List<DiagnosticEvidence>>(output,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        return new DiagnosticEvidenceReport(diagnosticId, DateTimeOffset.Now, evidence);
    }
}
) {
                                            $server = Get-ItemProperty -LiteralPath ('Registry::HKEY_CLASSES_ROOT\\CLSID\\' + $clsid + '\\InprocServer32') -ErrorAction SilentlyContinue
                                            $dll = [Environment]::ExpandEnvironmentVariables(([string]$server.'(default)' -replace '^"(.+?)".*
                            if(-not $matched){Add-Evidence 'בדיקת מודול מול Shell Extensions' $module 'לא נמצאה התאמה לפי שם קובץ בלבד במיקומי Shell שנבדקו.' 'Registry Shell Extensions' 'נמוכה'}
                        }
                    }
                    Add-Evidence 'אירוע Explorer מהשבוע האחרון' ("Event " + $event.Id) $msg 'Application Event Log' 'גבוהה'
                }
                if(-not $events){Add-Evidence 'אירועי Explorer' 'לא נמצאו אירועים תואמים' 'לא נמצאו אירועי 1000/1001/1002 תואמים בשבעת הימים האחרונים.' 'Application Event Log' 'בינונית'}
                $proc = Get-Process explorer -ErrorAction SilentlyContinue
                foreach($p in $proc){Add-Evidence 'תהליך Explorer' 'פעיל' ("PID $($p.Id), RAM {0:N0} MB" -f ($p.WorkingSet64/1MB)) 'Get-Process' 'גבוהה'}
            }
            'system.memory-pressure' {
                $os=Get-CimInstance Win32_OperatingSystem
                $cs=Get-CimInstance Win32_ComputerSystem
                $free=[math]::Round($os.FreePhysicalMemory/1MB,2)
                $total=[math]::Round($cs.TotalPhysicalMemory/1GB,2)
                $pct=if($total -gt 0){[math]::Round(($free/($total*1024))*100,1)}else{0}
                Add-Evidence 'זיכרון פיזי פנוי' "$free GB" "מתוך $total GB RAM · כ-$pct% פנוי" 'Win32_OperatingSystem' 'גבוהה'
                Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 12 | ForEach-Object {
                    Add-Evidence 'תהליך עתיר זיכרון' $_.ProcessName ("PID $($_.Id) · {0:N0} MB" -f ($_.WorkingSet64/1MB)) 'Get-Process' 'גבוהה'
                }
                $counter=Get-Counter '\Memory\Committed Bytes' -ErrorAction SilentlyContinue
                if($counter){Add-Evidence 'זיכרון מחויב' 'נמדד' ("{0:N0} MB" -f ($counter.CounterSamples[0].CookedValue/1MB)) 'Performance Counter' 'בינונית'}
            }
            'storage.low-space' {
                Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object {
                    $free=if($_.Size -gt 0){[math]::Round($_.FreeSpace/1GB,2)}else{0}
                    $pct=if($_.Size -gt 0){[math]::Round(100*$_.FreeSpace/$_.Size,1)}else{0}
                    Add-Evidence "נפח פנוי $($_.DeviceID)" "$free GB" "$pct% פנוי מתוך $([math]::Round($_.Size/1GB,1)) GB" 'Win32_LogicalDisk' 'גבוהה'
                }
                Get-WinEvent -FilterHashtable @{LogName='System'; StartTime=(Get-Date).AddDays(-7)} -MaxEvents 100 |
                    Where-Object { $_.ProviderName -match 'disk|storahci|stornvme|Ntfs' -and $_.Level -le 3 } | Select-Object -First 10 |
                    ForEach-Object { Add-Evidence 'אירוע אחסון' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'System Event Log' 'בינונית' }
            }
            'network.dns-resolution' {
                Get-DnsClientServerAddress | Where-Object {$_.ServerAddresses.Count -gt 0} | ForEach-Object {
                    Add-Evidence "שרתי DNS · $($_.InterfaceAlias)" 'מוגדרים' ($_.ServerAddresses -join ', ') 'Get-DnsClientServerAddress' 'גבוהה'
                }
                foreach($hostName in @('www.microsoft.com','github.com')) {
                    try {
                        $resolved=[System.Net.Dns]::GetHostAddresses($hostName) | Select-Object -First 2
                        Add-Evidence "בדיקת DNS · $hostName" 'הצליח' (($resolved.IPAddressToString) -join ', ') 'System.Net.Dns' 'גבוהה'
                    } catch { Add-Evidence "בדיקת DNS · $hostName" 'נכשל' $_.Exception.Message 'System.Net.Dns' 'גבוהה' }
                }
            }
            'app.crashes' {
                $since=(Get-Date).AddDays(-7)
                $events=Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=$since;Id=1000,1001,1002} -MaxEvents 100
                foreach($event in ($events | Select-Object -First 30)) {
                    $msg=($event.Message -replace '\s+',' ').Trim()
                    if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    Add-Evidence 'אירוע שגיאה ביישום' ("Event $($event.Id) · $($event.TimeCreated)") $msg 'Application Event Log' 'גבוהה'
                }
                if(-not $events){Add-Evidence 'אירועי יישומים' 'לא נמצאו אירועים' 'לא נמצאו אירועי Application Error/Hang בשבעת הימים האחרונים.' 'Application Event Log' 'בינונית'}
            }
            'windows.update-failures' {
                $services=@('wuauserv','BITS','cryptsvc','UsoSvc')
                foreach($name in $services){$svc=Get-Service -Name $name -ErrorAction SilentlyContinue; if($svc){Add-Evidence "שירות $name" ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}}
                $events=Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-14)} -MaxEvents 150 |
                    Where-Object {$_.ProviderName -match 'WindowsUpdateClient|Service Control Manager'} | Select-Object -First 25
                foreach($event in $events){$msg=($event.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע עדכון/שירות' ("Event $($event.Id) · $($event.TimeCreated)") $msg $event.ProviderName 'בינונית'}
                $os=Get-CimInstance Win32_OperatingSystem
                Add-Evidence 'גרסת Windows' "$($os.Caption) · Build $($os.BuildNumber)" $os.Version 'Win32_OperatingSystem' 'גבוהה'
            }
            'windows.system-file-corruption' {
                $dismOutput = (& dism.exe /Online /Cleanup-Image /CheckHealth 2>&1 | Out-String).Trim()
                if($dismOutput.Length -gt 1200){$dismOutput=$dismOutput.Substring(0,1200)}
                Add-Evidence 'DISM CheckHealth' 'הושלם' $dismOutput 'DISM' 'בינונית'
                $sfc=Get-Command sfc.exe -ErrorAction SilentlyContinue
                Add-Evidence 'System File Checker' $(if($sfc){'זמין'}else{'לא נמצא'}) 'זוהה כלי SFC. לא בוצעה סריקת תיקון.' 'sfc.exe' 'גבוהה'
            }
            'device.bluetooth' {
                Get-PnpDevice -Class Bluetooth -ErrorAction SilentlyContinue | ForEach-Object { Add-Evidence 'מתאם/התקן Bluetooth' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
                $svc=Get-Service bthserv -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Bluetooth Support Service' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
            }
            'device.audio' {
                foreach($name in @('Audiosrv','AudioEndpointBuilder')){$svc=Get-Service $name -ErrorAction SilentlyContinue;if($svc){Add-Evidence "שירות $name" ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}}
                Get-PnpDevice -Class Media -ErrorAction SilentlyContinue | Select-Object -First 25 | ForEach-Object { Add-Evidence 'התקן שמע' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
            }
            'device.printer' {
                $svc=Get-Service Spooler -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Print Spooler' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
                Get-Printer -ErrorAction SilentlyContinue | Select-Object -First 30 | ForEach-Object { Add-Evidence 'מדפסת מותקנת' ([string]$_.PrinterStatus) $_.Name 'Get-Printer' 'גבוהה' }
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-PrintService/Operational';StartTime=(Get-Date).AddDays(-7)} -MaxEvents 30 | ForEach-Object { Add-Evidence 'אירוע PrintService' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'PrintService' 'בינונית' }
            }
            'device.camera' {
                Get-PnpDevice -Class Camera -ErrorAction SilentlyContinue | ForEach-Object { Add-Evidence 'מצלמה' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
                Get-PnpDevice -Class Image -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { Add-Evidence 'התקן תמונה' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'בינונית' }
            }
            'system.blue-screen' {
                $events=Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-30);Id=41,1001,17,18,19} -MaxEvents 60
                foreach($event in ($events | Where-Object {$_.ProviderName -match 'BugCheck|WHEA|Kernel-Power'} | Select-Object -First 30)) {
                    $msg=($event.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    Add-Evidence 'אירוע קריסה/חומרה' ("$($event.ProviderName) · Event $($event.Id) · $($event.TimeCreated)") $msg 'System Event Log' 'גבוהה'
                }
                Get-ChildItem "$env:SystemRoot\Minidump" -Filter '*.dmp' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 10 | ForEach-Object { Add-Evidence 'קובץ Minidump' ([string]$_.LastWriteTime) $_.Name 'Minidump folder (metadata only)' 'גבוהה' }
            }
            'system.startup-slow' {
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Diagnostics-Performance/Operational';StartTime=(Get-Date).AddDays(-14)} -MaxEvents 80 | Where-Object {$_.Id -ge 100 -and $_.Id -le 199} | Select-Object -First 25 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע ביצועי אתחול' ("Event $($_.Id) · $($_.TimeCreated)") $msg 'Diagnostics-Performance' 'גבוהה' }
                Get-CimInstance Win32_StartupCommand | Select-Object -First 30 | ForEach-Object { Add-Evidence 'פריט אתחול' $_.Name $_.Command 'Win32_StartupCommand' 'בינונית' }
            }
            'system.device-errors' {
                $entities = Get-CimInstance Win32_PnPEntity -ErrorAction SilentlyContinue
                Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object {$_.Status -ne 'OK'} | Select-Object -First 50 | ForEach-Object {
                    $device = $_
                    $entity = $entities | Where-Object {$_.PNPDeviceID -eq $device.InstanceId} | Select-Object -First 1
                    $problem = if($entity){$entity.ConfigManagerErrorCode}else{'לא זמין'}
                    Add-Evidence 'התקן עם מצב חריג' ([string]$device.Status) "$($device.FriendlyName) · ProblemCode $problem" 'Get-PnpDevice / Win32_PnPEntity' 'גבוהה'
                }
            }
            'system.search' {
                $svc=Get-Service WSearch -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Windows Search' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Search/Operational';StartTime=(Get-Date).AddDays(-7)} -MaxEvents 30 | ForEach-Object {Add-Evidence 'אירוע Windows Search' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'Search Event Log' 'בינונית'}
            }
            'system.shutdown' {
                Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-14);Id=1,12,13,41,42,107,109,1074,6005,6006,6008} -MaxEvents 60 | Select-Object -First 35 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 400){$msg=$msg.Substring(0,400)}; Add-Evidence 'אירוע כיבוי/שינה' ("Event $($_.Id) · $($_.TimeCreated)") $msg $_.ProviderName 'בינונית' }
            }
            'security.defender' {
                try{$status=Get-MpComputerStatus -ErrorAction Stop; Add-Evidence 'Defender Antivirus' ([string]$status.AntivirusEnabled) "Real-time protection: $($status.RealTimeProtectionEnabled) · Signature: $($status.AntivirusSignatureVersion)" 'Get-MpComputerStatus' 'גבוהה'}catch{Add-Evidence 'מצב Defender' 'לא זמין' $_.Exception.Message 'Get-MpComputerStatus' 'נמוכה'}
                $svc=Get-Service WinDefend -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'WinDefend service' ([string]$svc.Status) $svc.StartType 'Get-Service' 'בינונית'}
            }
            'system.activation' {
                $products=Get-CimInstance SoftwareLicensingProduct -Filter "PartialProductKey IS NOT NULL" -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Windows'}
                foreach($p in $products){Add-Evidence 'מצב רישוי Windows' ([string]$p.LicenseStatus) "$($p.Name) · Partial key suffix: $($p.PartialProductKey)" 'SoftwareLicensingProduct' 'בינונית'}
            }
            'network.wifi' {
                Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Wi-Fi|Wireless' -or $_.InterfaceDescription -match 'Wi-Fi|Wireless'} | ForEach-Object {Add-Evidence 'מתאם Wi-Fi' ([string]$_.Status) $_.InterfaceDescription 'Get-NetAdapter' 'גבוהה'}
                $wlan=(& netsh.exe wlan show interfaces 2>&1 | Out-String).Trim()
                if($wlan.Length -gt 1800){$wlan=$wlan.Substring(0,1800)}
                Add-Evidence 'מצב ממשק WLAN' 'נאסף' $wlan 'netsh wlan show interfaces' 'בינונית'
            }
            'system.app-compatibility' {
                Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=(Get-Date).AddDays(-14);Id=33,59,1000,1001} -MaxEvents 80 | Select-Object -First 30 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע תאימות/יישום' ("Event $($_.Id) · $($_.TimeCreated)") $msg $_.ProviderName 'בינונית' }
            }
            'network.firewall' {
                Get-NetFirewallProfile -ErrorAction SilentlyContinue | ForEach-Object {Add-Evidence "Firewall · $($_.Name)" ([string]$_.Enabled) "Default inbound: $($_.DefaultInboundAction) · outbound: $($_.DefaultOutboundAction)" 'Get-NetFirewallProfile' 'גבוהה'}
                $rules=Get-NetFirewallRule -Enabled True -ErrorAction SilentlyContinue
                Add-Evidence 'כללי Firewall פעילים' ([string]@($rules).Count) 'נספרו כללים פעילים בלבד; לא בוצע שינוי.' 'Get-NetFirewallRule' 'בינונית'
            }
        }
        ConvertTo-Json -InputObject @($items.ToArray()) -Depth 4 -Compress
        """;

    private static readonly HashSet<string> AllowedIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.apk-icons", "explorer.hangs", "system.memory-pressure",
        "storage.low-space", "network.dns-resolution", "app.crashes",
        "windows.update-failures", "windows.system-file-corruption",
        "device.bluetooth", "device.audio", "device.printer", "device.camera",
        "system.blue-screen", "system.startup-slow", "system.device-errors",
        "system.search", "system.shutdown", "security.defender", "system.activation",
        "network.wifi", "system.app-compatibility", "network.firewall"
    };

    public bool Supports(string diagnosticId) => AllowedIds.Contains(diagnosticId);

    public async Task<DiagnosticEvidenceReport> RunAsync(string diagnosticId, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("בדיקות אבחון זמינות ב-Windows בלבד.");
        if (!AllowedIds.Contains(diagnosticId))
            throw new ArgumentException("סוג האבחון אינו מאושר.", nameof(diagnosticId));

        var script = Script.Replace("__CHECK_ID__", diagnosticId, StringComparison.Ordinal);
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
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch {} throw; }

        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "בדיקת האבחון נכשלה." : error.Trim());

        List<DiagnosticEvidence> evidence = string.IsNullOrWhiteSpace(output)
            ? []
            : JsonSerializer.Deserialize<List<DiagnosticEvidence>>(output,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        return new DiagnosticEvidenceReport(diagnosticId, DateTimeOffset.Now, evidence);
    }
}
,'$1'))
                                            if($dll -and [System.IO.Path]::GetFileName($dll).Equals($moduleLeaf,[System.StringComparison]::OrdinalIgnoreCase)) {
                                                Add-Evidence 'התאמה אפשרית לרכיב Shell' $module ("נמצא DLL בעל אותו שם ברישום CLSID $clsid · $dll · מיקום: $($handler.PSPath)") 'Explorer faulting module ↔ Shell CLSID registry' 'בינונית'
                                                $matched = $true
                                            }
                                        }
                                    }
                                }
                            }
                            if(-not $matched){Add-Evidence 'בדיקת מודול מול Shell Extensions' $module 'לא נמצאה התאמה לפי שם קובץ בלבד במיקומי Shell שנבדקו.' 'Registry Shell Extensions' 'נמוכה'}
                        }
                    }
                    Add-Evidence 'אירוע Explorer מהשבוע האחרון' ("Event " + $event.Id) $msg 'Application Event Log' 'גבוהה'
                }
                if(-not $events){Add-Evidence 'אירועי Explorer' 'לא נמצאו אירועים תואמים' 'לא נמצאו אירועי 1000/1001/1002 תואמים בשבעת הימים האחרונים.' 'Application Event Log' 'בינונית'}
                $proc = Get-Process explorer -ErrorAction SilentlyContinue
                foreach($p in $proc){Add-Evidence 'תהליך Explorer' 'פעיל' ("PID $($p.Id), RAM {0:N0} MB" -f ($p.WorkingSet64/1MB)) 'Get-Process' 'גבוהה'}
            }
            'system.memory-pressure' {
                $os=Get-CimInstance Win32_OperatingSystem
                $cs=Get-CimInstance Win32_ComputerSystem
                $free=[math]::Round($os.FreePhysicalMemory/1MB,2)
                $total=[math]::Round($cs.TotalPhysicalMemory/1GB,2)
                $pct=if($total -gt 0){[math]::Round(($free/($total*1024))*100,1)}else{0}
                Add-Evidence 'זיכרון פיזי פנוי' "$free GB" "מתוך $total GB RAM · כ-$pct% פנוי" 'Win32_OperatingSystem' 'גבוהה'
                Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 12 | ForEach-Object {
                    Add-Evidence 'תהליך עתיר זיכרון' $_.ProcessName ("PID $($_.Id) · {0:N0} MB" -f ($_.WorkingSet64/1MB)) 'Get-Process' 'גבוהה'
                }
                $counter=Get-Counter '\Memory\Committed Bytes' -ErrorAction SilentlyContinue
                if($counter){Add-Evidence 'זיכרון מחויב' 'נמדד' ("{0:N0} MB" -f ($counter.CounterSamples[0].CookedValue/1MB)) 'Performance Counter' 'בינונית'}
            }
            'storage.low-space' {
                Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object {
                    $free=if($_.Size -gt 0){[math]::Round($_.FreeSpace/1GB,2)}else{0}
                    $pct=if($_.Size -gt 0){[math]::Round(100*$_.FreeSpace/$_.Size,1)}else{0}
                    Add-Evidence "נפח פנוי $($_.DeviceID)" "$free GB" "$pct% פנוי מתוך $([math]::Round($_.Size/1GB,1)) GB" 'Win32_LogicalDisk' 'גבוהה'
                }
                Get-WinEvent -FilterHashtable @{LogName='System'; StartTime=(Get-Date).AddDays(-7)} -MaxEvents 100 |
                    Where-Object { $_.ProviderName -match 'disk|storahci|stornvme|Ntfs' -and $_.Level -le 3 } | Select-Object -First 10 |
                    ForEach-Object { Add-Evidence 'אירוע אחסון' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'System Event Log' 'בינונית' }
            }
            'network.dns-resolution' {
                Get-DnsClientServerAddress | Where-Object {$_.ServerAddresses.Count -gt 0} | ForEach-Object {
                    Add-Evidence "שרתי DNS · $($_.InterfaceAlias)" 'מוגדרים' ($_.ServerAddresses -join ', ') 'Get-DnsClientServerAddress' 'גבוהה'
                }
                foreach($hostName in @('www.microsoft.com','github.com')) {
                    try {
                        $resolved=[System.Net.Dns]::GetHostAddresses($hostName) | Select-Object -First 2
                        Add-Evidence "בדיקת DNS · $hostName" 'הצליח' (($resolved.IPAddressToString) -join ', ') 'System.Net.Dns' 'גבוהה'
                    } catch { Add-Evidence "בדיקת DNS · $hostName" 'נכשל' $_.Exception.Message 'System.Net.Dns' 'גבוהה' }
                }
            }
            'app.crashes' {
                $since=(Get-Date).AddDays(-7)
                $events=Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=$since;Id=1000,1001,1002} -MaxEvents 100
                foreach($event in ($events | Select-Object -First 30)) {
                    $msg=($event.Message -replace '\s+',' ').Trim()
                    if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    Add-Evidence 'אירוע שגיאה ביישום' ("Event $($event.Id) · $($event.TimeCreated)") $msg 'Application Event Log' 'גבוהה'
                }
                if(-not $events){Add-Evidence 'אירועי יישומים' 'לא נמצאו אירועים' 'לא נמצאו אירועי Application Error/Hang בשבעת הימים האחרונים.' 'Application Event Log' 'בינונית'}
            }
            'windows.update-failures' {
                $services=@('wuauserv','BITS','cryptsvc','UsoSvc')
                foreach($name in $services){$svc=Get-Service -Name $name -ErrorAction SilentlyContinue; if($svc){Add-Evidence "שירות $name" ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}}
                $events=Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-14)} -MaxEvents 150 |
                    Where-Object {$_.ProviderName -match 'WindowsUpdateClient|Service Control Manager'} | Select-Object -First 25
                foreach($event in $events){$msg=($event.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע עדכון/שירות' ("Event $($event.Id) · $($event.TimeCreated)") $msg $event.ProviderName 'בינונית'}
                $os=Get-CimInstance Win32_OperatingSystem
                Add-Evidence 'גרסת Windows' "$($os.Caption) · Build $($os.BuildNumber)" $os.Version 'Win32_OperatingSystem' 'גבוהה'
            }
            'windows.system-file-corruption' {
                $dismOutput = (& dism.exe /Online /Cleanup-Image /CheckHealth 2>&1 | Out-String).Trim()
                if($dismOutput.Length -gt 1200){$dismOutput=$dismOutput.Substring(0,1200)}
                Add-Evidence 'DISM CheckHealth' 'הושלם' $dismOutput 'DISM' 'בינונית'
                $sfc=Get-Command sfc.exe -ErrorAction SilentlyContinue
                Add-Evidence 'System File Checker' $(if($sfc){'זמין'}else{'לא נמצא'}) 'זוהה כלי SFC. לא בוצעה סריקת תיקון.' 'sfc.exe' 'גבוהה'
            }
            'device.bluetooth' {
                Get-PnpDevice -Class Bluetooth -ErrorAction SilentlyContinue | ForEach-Object { Add-Evidence 'מתאם/התקן Bluetooth' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
                $svc=Get-Service bthserv -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Bluetooth Support Service' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
            }
            'device.audio' {
                foreach($name in @('Audiosrv','AudioEndpointBuilder')){$svc=Get-Service $name -ErrorAction SilentlyContinue;if($svc){Add-Evidence "שירות $name" ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}}
                Get-PnpDevice -Class Media -ErrorAction SilentlyContinue | Select-Object -First 25 | ForEach-Object { Add-Evidence 'התקן שמע' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
            }
            'device.printer' {
                $svc=Get-Service Spooler -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Print Spooler' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
                Get-Printer -ErrorAction SilentlyContinue | Select-Object -First 30 | ForEach-Object { Add-Evidence 'מדפסת מותקנת' ([string]$_.PrinterStatus) $_.Name 'Get-Printer' 'גבוהה' }
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-PrintService/Operational';StartTime=(Get-Date).AddDays(-7)} -MaxEvents 30 | ForEach-Object { Add-Evidence 'אירוע PrintService' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'PrintService' 'בינונית' }
            }
            'device.camera' {
                Get-PnpDevice -Class Camera -ErrorAction SilentlyContinue | ForEach-Object { Add-Evidence 'מצלמה' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'גבוהה' }
                Get-PnpDevice -Class Image -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { Add-Evidence 'התקן תמונה' ([string]$_.Status) $_.FriendlyName 'Get-PnpDevice' 'בינונית' }
            }
            'system.blue-screen' {
                $events=Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-30);Id=41,1001,17,18,19} -MaxEvents 60
                foreach($event in ($events | Where-Object {$_.ProviderName -match 'BugCheck|WHEA|Kernel-Power'} | Select-Object -First 30)) {
                    $msg=($event.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 500){$msg=$msg.Substring(0,500)}
                    Add-Evidence 'אירוע קריסה/חומרה' ("$($event.ProviderName) · Event $($event.Id) · $($event.TimeCreated)") $msg 'System Event Log' 'גבוהה'
                }
                Get-ChildItem "$env:SystemRoot\Minidump" -Filter '*.dmp' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 10 | ForEach-Object { Add-Evidence 'קובץ Minidump' ([string]$_.LastWriteTime) $_.Name 'Minidump folder (metadata only)' 'גבוהה' }
            }
            'system.startup-slow' {
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Diagnostics-Performance/Operational';StartTime=(Get-Date).AddDays(-14)} -MaxEvents 80 | Where-Object {$_.Id -ge 100 -and $_.Id -le 199} | Select-Object -First 25 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע ביצועי אתחול' ("Event $($_.Id) · $($_.TimeCreated)") $msg 'Diagnostics-Performance' 'גבוהה' }
                Get-CimInstance Win32_StartupCommand | Select-Object -First 30 | ForEach-Object { Add-Evidence 'פריט אתחול' $_.Name $_.Command 'Win32_StartupCommand' 'בינונית' }
            }
            'system.device-errors' {
                $entities = Get-CimInstance Win32_PnPEntity -ErrorAction SilentlyContinue
                Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object {$_.Status -ne 'OK'} | Select-Object -First 50 | ForEach-Object {
                    $device = $_
                    $entity = $entities | Where-Object {$_.PNPDeviceID -eq $device.InstanceId} | Select-Object -First 1
                    $problem = if($entity){$entity.ConfigManagerErrorCode}else{'לא זמין'}
                    Add-Evidence 'התקן עם מצב חריג' ([string]$device.Status) "$($device.FriendlyName) · ProblemCode $problem" 'Get-PnpDevice / Win32_PnPEntity' 'גבוהה'
                }
            }
            'system.search' {
                $svc=Get-Service WSearch -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'Windows Search' ([string]$svc.Status) $svc.StartType 'Get-Service' 'גבוהה'}
                Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Search/Operational';StartTime=(Get-Date).AddDays(-7)} -MaxEvents 30 | ForEach-Object {Add-Evidence 'אירוע Windows Search' ("Event $($_.Id)") (($_.Message -replace '\s+',' ').Substring(0,[math]::Min(350,($_.Message -replace '\s+',' ').Length))) 'Search Event Log' 'בינונית'}
            }
            'system.shutdown' {
                Get-WinEvent -FilterHashtable @{LogName='System';StartTime=(Get-Date).AddDays(-14);Id=1,12,13,41,42,107,109,1074,6005,6006,6008} -MaxEvents 60 | Select-Object -First 35 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 400){$msg=$msg.Substring(0,400)}; Add-Evidence 'אירוע כיבוי/שינה' ("Event $($_.Id) · $($_.TimeCreated)") $msg $_.ProviderName 'בינונית' }
            }
            'security.defender' {
                try{$status=Get-MpComputerStatus -ErrorAction Stop; Add-Evidence 'Defender Antivirus' ([string]$status.AntivirusEnabled) "Real-time protection: $($status.RealTimeProtectionEnabled) · Signature: $($status.AntivirusSignatureVersion)" 'Get-MpComputerStatus' 'גבוהה'}catch{Add-Evidence 'מצב Defender' 'לא זמין' $_.Exception.Message 'Get-MpComputerStatus' 'נמוכה'}
                $svc=Get-Service WinDefend -ErrorAction SilentlyContinue
                if($svc){Add-Evidence 'WinDefend service' ([string]$svc.Status) $svc.StartType 'Get-Service' 'בינונית'}
            }
            'system.activation' {
                $products=Get-CimInstance SoftwareLicensingProduct -Filter "PartialProductKey IS NOT NULL" -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Windows'}
                foreach($p in $products){Add-Evidence 'מצב רישוי Windows' ([string]$p.LicenseStatus) "$($p.Name) · Partial key suffix: $($p.PartialProductKey)" 'SoftwareLicensingProduct' 'בינונית'}
            }
            'network.wifi' {
                Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Wi-Fi|Wireless' -or $_.InterfaceDescription -match 'Wi-Fi|Wireless'} | ForEach-Object {Add-Evidence 'מתאם Wi-Fi' ([string]$_.Status) $_.InterfaceDescription 'Get-NetAdapter' 'גבוהה'}
                $wlan=(& netsh.exe wlan show interfaces 2>&1 | Out-String).Trim()
                if($wlan.Length -gt 1800){$wlan=$wlan.Substring(0,1800)}
                Add-Evidence 'מצב ממשק WLAN' 'נאסף' $wlan 'netsh wlan show interfaces' 'בינונית'
            }
            'system.app-compatibility' {
                Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=(Get-Date).AddDays(-14);Id=33,59,1000,1001} -MaxEvents 80 | Select-Object -First 30 | ForEach-Object { $msg=($_.Message -replace '\s+',' ').Trim(); if($msg.Length -gt 450){$msg=$msg.Substring(0,450)}; Add-Evidence 'אירוע תאימות/יישום' ("Event $($_.Id) · $($_.TimeCreated)") $msg $_.ProviderName 'בינונית' }
            }
            'network.firewall' {
                Get-NetFirewallProfile -ErrorAction SilentlyContinue | ForEach-Object {Add-Evidence "Firewall · $($_.Name)" ([string]$_.Enabled) "Default inbound: $($_.DefaultInboundAction) · outbound: $($_.DefaultOutboundAction)" 'Get-NetFirewallProfile' 'גבוהה'}
                $rules=Get-NetFirewallRule -Enabled True -ErrorAction SilentlyContinue
                Add-Evidence 'כללי Firewall פעילים' ([string]@($rules).Count) 'נספרו כללים פעילים בלבד; לא בוצע שינוי.' 'Get-NetFirewallRule' 'בינונית'
            }
        }
        ConvertTo-Json -InputObject @($items.ToArray()) -Depth 4 -Compress
        """;

    private static readonly HashSet<string> AllowedIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.apk-icons", "explorer.hangs", "system.memory-pressure",
        "storage.low-space", "network.dns-resolution", "app.crashes",
        "windows.update-failures", "windows.system-file-corruption",
        "device.bluetooth", "device.audio", "device.printer", "device.camera",
        "system.blue-screen", "system.startup-slow", "system.device-errors",
        "system.search", "system.shutdown", "security.defender", "system.activation",
        "network.wifi", "system.app-compatibility", "network.firewall"
    };

    public bool Supports(string diagnosticId) => AllowedIds.Contains(diagnosticId);

    public async Task<DiagnosticEvidenceReport> RunAsync(string diagnosticId, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("בדיקות אבחון זמינות ב-Windows בלבד.");
        if (!AllowedIds.Contains(diagnosticId))
            throw new ArgumentException("סוג האבחון אינו מאושר.", nameof(diagnosticId));

        var script = Script.Replace("__CHECK_ID__", diagnosticId, StringComparison.Ordinal);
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
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch {} throw; }

        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "בדיקת האבחון נכשלה." : error.Trim());

        List<DiagnosticEvidence> evidence = string.IsNullOrWhiteSpace(output)
            ? []
            : JsonSerializer.Deserialize<List<DiagnosticEvidence>>(output,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        return new DiagnosticEvidenceReport(diagnosticId, DateTimeOffset.Now, evidence);
    }
}
