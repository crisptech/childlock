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

# ChildLock's own settings: no first-run notice, and no admin prompt, which nobody could answer here.
New-Item -ItemType Directory (Split-Path $settings) -Force | Out-Null
'{ "firstRunDone": true, "runAsAdmin": false, "soundEnabled": false }' | Set-Content $settings -Encoding utf8

Write-Host '--- a portable copy was used before'
$old = Start-Process $Portable -PassThru
Check 'portable copy starts' (WaitUntil { (Test-Path $appId) -or (Running).Count -eq 1 })
Start-Sleep -Seconds 3
# The Start menu entry a portable copy makes with its first notification.
New-Item $appId -Force | Out-Null
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($own); $link.TargetPath = $Portable; $link.Save()
Set-ItemProperty $appId DisplayName 'ChildLock'; Set-ItemProperty $appId Shortcut $own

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
schtasks /Create /TN $task /TR "\`"$exe\`"" /SC ONLOGON /RL HIGHEST /IT /F | Out-Null
$before = (Running)[0].Id
$code = Install
Check 'update succeeds' ($code -eq 0) "exit code $code"
Check 'ChildLock runs again as a new process' (WaitUntil { (Running).Count -eq 1 -and (Running)[0].Id -ne $before })
Check 'the sign-in task was used' ((Get-Content (Join-Path $env:RUNNER_TEMP 'setup.log') -Raw) -match 'schtasks\.exe /Run .* -> 0')
Check 'still one entry in Windows Settings' (@(Entry).Count -eq 1)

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

Write-Host "`n$script:failed failed"
exit [int]($script:failed -gt 0)
