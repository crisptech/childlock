# Installs, updates and removes the real ChildLock-Setup.exe. Only for a throwaway machine: it runs on GitHub Actions
# and refuses to run anywhere else, because it would replace and then remove an installed ChildLock.
param([string]$Setup = 'publish\ChildLock-Setup.exe', [string]$Portable = 'publish\ChildLock.exe')

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'This test only runs on a GitHub-hosted runner.' }

$Setup = (Resolve-Path $Setup).Path
$Portable = (Resolve-Path $Portable).Path
$dir = Join-Path $env:ProgramFiles 'ChildLock'
$exe = Join-Path $dir 'ChildLock.exe'
$common = Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'ChildLock.lnk'
$own = Join-Path ([Environment]::GetFolderPath('Programs')) 'ChildLock.lnk'
$settings = Join-Path $env:APPDATA 'ChildLock\settings.json'
$appId = 'HKCU:\Software\Classes\AppUserModelId\CrispTech.ChildLock'
$task = 'CrispTech\ChildLock'
$script:failed = 0

function Check([string]$What, $Ok, [string]$Detail = '') {
    if ($Ok) { Write-Host "PASS  $What" } else { $script:failed++; Write-Host "FAIL  $What  $Detail" }
}

function Install([string[]]$More = @()) {
    $log = Join-Path $env:RUNNER_TEMP 'setup.log'
    $p = Start-Process $Setup -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $More) -PassThru
    if (-not $p.WaitForExit(60000)) { $p.Kill(); throw "setup hangs. Log:`n$(Get-Content $log -Raw)" }
    $p.ExitCode
}

function Entry {
    Get-ItemProperty 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -eq 'ChildLock' }
}

function Running { @(Get-Process ChildLock -ErrorAction SilentlyContinue) }

function WaitUntil([scriptblock]$Condition, [int]$Seconds = 15) {
    for ($i = 0; $i -lt $Seconds * 5; $i++) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 200 }
    return [bool](& $Condition)
}

# No admin prompt, which nobody could answer here. The first-run notice stays on: it makes the portable copy's Start menu entry.
New-Item -ItemType Directory (Split-Path $settings) -Force | Out-Null
'{ "runAsAdmin": false, "soundEnabled": false }' | Set-Content $settings -Encoding utf8

Write-Host '--- the setup window'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Start-Process $Setup
$window = WaitUntil { @(Get-Process 'ChildLock-Setup*' | Where-Object MainWindowTitle).Count -gt 0 }
Check 'it opens' $window
Start-Sleep -Seconds 2
$screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$picture = New-Object Drawing.Bitmap $screen.Width, $screen.Height
$graphics = [Drawing.Graphics]::FromImage($picture)
$graphics.CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
$picture.Save((Join-Path (Split-Path $Setup) 'setup-window.png'))
Get-Process 'ChildLock-Setup*' | Stop-Process -Force

Write-Host '--- a portable copy was used before'
$old = Start-Process $Portable -PassThru
Check 'portable copy starts' (WaitUntil { (Running).Count -eq 1 })
Check 'it makes its own Start menu entry' (WaitUntil { (Test-Path $own) -and (Test-Path $appId) } 30)
Start-Sleep -Seconds 3

Write-Host '--- another folder is refused'
$code = Install '/DIR="C:\ChildLockElsewhere"'
Check 'setup fails' ($code -ne 0) "exit code $code"
Check 'nothing was installed' (-not (Test-Path 'C:\ChildLockElsewhere') -and -not (Test-Path $exe))
Check 'the running copy was left alone' (-not $old.HasExited)

Write-Host '--- install'
$code = Install
Check 'setup succeeds' ($code -eq 0) "exit code $code"
Check 'the portable copy was closed' $old.HasExited
Check 'same exe as the portable one' ((Get-FileHash $exe).Hash -eq (Get-FileHash $Portable).Hash)
$version = (Get-Item $Portable).VersionInfo.ProductVersion
$entry = Entry
Check 'one entry in Windows Settings, right version and publisher' (@($entry).Count -eq 1 -and $entry.DisplayVersion -eq $version -and $entry.Publisher -eq 'Crisp Tech') "$($entry | Out-String)"
Check 'Start menu entry for everyone' (Test-Path $common)

$writers = (Get-Acl $dir).Access | Where-Object {
    $_.AccessControlType -eq 'Allow' -and $_.FileSystemRights.ToString() -match 'Write|Modify|FullControl|Delete' -and
    $_.IdentityReference.Value -notmatch '^(NT AUTHORITY\\SYSTEM|BUILTIN\\Administrators|NT SERVICE\\TrustedInstaller|CREATOR OWNER)$'
}
Check 'only admins can change the folder' (-not $writers) "$($writers | Out-String)"

Check 'ChildLock was started again' (WaitUntil { (Running).Count -eq 1 -and (Running)[0].Path -eq $exe })
Check 'only one Start menu entry is left' (WaitUntil { -not (Test-Path $own) })

Write-Host '--- update over a running copy, started by the sign-in task'
$user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
Register-ScheduledTask -TaskPath '\CrispTech\' -TaskName 'ChildLock' -Action (New-ScheduledTaskAction -Execute $exe) `
    -Trigger (New-ScheduledTaskTrigger -AtLogOn -User $user) -Principal (New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest) | Out-Null
$before = (Running)[0].Id
$code = Install
Check 'update succeeds' ($code -eq 0) "exit code $code"
Check 'ChildLock runs again as a new process' (WaitUntil { (Running).Count -eq 1 -and (Running)[0].Id -ne $before })
Check 'the sign-in task was used' ((Get-Content (Join-Path $env:RUNNER_TEMP 'setup.log') -Raw) -match 'schtasks\.exe /Run .* -> 0')
Check 'still one entry in Windows Settings' (@(Entry).Count -eq 1)

Write-Host '--- update from the published 0.6.0, the way someone does it by hand'
$old = Join-Path $env:RUNNER_TEMP 'ChildLock-Setup-0.6.0.exe'
Invoke-WebRequest 'https://github.com/crisptech/childlock/releases/download/v0.6.0/ChildLock-Setup.exe' -OutFile $old
Check 'the download is the published one' ((Get-FileHash $old).Hash -eq 'AD576856A695991A323EF4E2542475EB9B26BDD39F5A66D79B4EAF4879063ACC')
Start-Process $exe -ArgumentList '--quit' -Wait
$p = Start-Process $old -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait
Check '0.6.0 is installed' ($p.ExitCode -eq 0 -and (Get-Item $exe).VersionInfo.ProductVersion.Trim() -eq '0.6.0')
Start-ScheduledTask -TaskPath '\CrispTech\' -TaskName 'ChildLock'
Check '0.6.0 runs' (WaitUntil { (Running).Count -eq 1 })
Start-Sleep -Seconds 5
$before = (Running)[0].Id
$start = Get-Date
$p = Start-Process $Setup -ArgumentList '/SILENT', '/NORESTART' -PassThru
Check 'the update finishes' ($p.WaitForExit(60000) -and $p.ExitCode -eq 0) "exit code $($p.ExitCode)"
Check 'the new version is installed' ((Get-FileHash $exe).Hash -eq (Get-FileHash $Portable).Hash)
Check 'ChildLock runs again after an update from 0.6.0' (WaitUntil { (Running).Count -eq 1 -and (Running)[0].Id -ne $before })
$log = Get-ChildItem $env:TEMP -Filter 'Setup Log*.txt' | Where-Object LastWriteTime -ge $start | Sort-Object LastWriteTime | Select-Object -Last 1
Check 'the setup left a log' $log
if ($log) { Get-Content $log.FullName | Select-String '--quit|schtasks' | ForEach-Object { Write-Host "      $_" } }

Write-Host '--- close it, then install without a running copy'
$quit = Start-Process $exe -ArgumentList '--quit' -PassThru -Wait
Check '--quit closes it' ($quit.ExitCode -eq 0 -and (Running).Count -eq 0) "exit code $($quit.ExitCode)"
$code = Install
Start-Sleep -Seconds 2
Check 'an install does not start it uninvited' ($code -eq 0 -and (Running).Count -eq 0) "exit code $code"

Write-Host '--- uninstall while it runs'
Start-Process $exe
Check 'ChildLock runs' (WaitUntil { (Running).Count -eq 1 })
Start-Sleep -Seconds 3
$p = Start-Process (Join-Path $dir 'unins000.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait
Check 'uninstall succeeds' ($p.ExitCode -eq 0) "exit code $($p.ExitCode)"
Check 'ChildLock was closed' ((Running).Count -eq 0)
Check 'folder is gone' (WaitUntil { -not (Test-Path $dir) })
Check 'Start menu entries are gone' (-not (Test-Path $common) -and -not (Test-Path $own))
Check 'entry in Windows Settings is gone' (@(Entry).Count -eq 0)
Check 'notification registration is gone' (-not (Test-Path $appId))
schtasks /Query /TN $task 2>&1 | Out-Null
Check 'sign-in task is gone' ($LASTEXITCODE -ne 0)
Check 'settings are kept' (Test-Path $settings)

if ($script:failed) { Get-Content (Join-Path $env:RUNNER_TEMP 'setup.log') | Select-Object -Last 60 }
Write-Host "`n$script:failed failed"
exit [int]($script:failed -gt 0)
