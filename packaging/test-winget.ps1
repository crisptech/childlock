# Installs and removes ChildLock with winget, from the manifest files in packaging/winget.
# Only for a throwaway machine: it changes a winget setting and installs for all users.
param([string]$Manifest = "$PSScriptRoot\winget", [string]$Pictures = "$PWD\winget-pictures")
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'This only runs on a GitHub-hosted runner.' }

$exe = "$env:ProgramFiles\ChildLock\ChildLock.exe"
$version = [regex]::Match((Get-Content "$Manifest\CrispTech.ChildLock.yaml" -Raw), 'PackageVersion: (\S+)').Groups[1].Value
New-Item -ItemType Directory $Pictures -Force | Out-Null
Add-Type -AssemblyName System.Drawing, System.Windows.Forms

function Save-Screen([string]$Name) {
    $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = New-Object Drawing.Bitmap $screen.Width, $screen.Height
    [Drawing.Graphics]::FromImage($picture).CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
    $picture.Save("$Pictures\$Name.png")
}

# Runs winget with a time limit. If it hangs, shows what is on screen and what is running.
function Invoke-Winget([string]$Name, [string]$Arguments, [int[]]$Ok = @(0), [int]$Seconds = 90) {
    Write-Host "== $Name"
    $out = "$env:RUNNER_TEMP\winget-$Name.txt"
    $p = Start-Process winget -ArgumentList $Arguments -PassThru -NoNewWindow -RedirectStandardOutput $out
    $null = $p.Handle
    $done = $p.WaitForExit($Seconds * 1000)
    Get-Content $out -Encoding utf8 | Where-Object { $_ -match '[A-Za-z]{3}' } | Write-Host
    if ($done) {
        if ($p.ExitCode -notin $Ok) { throw "$Name failed with exit code $($p.ExitCode)" }
        return
    }
    Save-Screen $Name
    Write-Host '-- processes started in the last minutes, with their windows'
    Get-Process | Where-Object { try { $_.StartTime -gt (Get-Date).AddSeconds(-$Seconds - 5) } catch { $false } } |
        Select-Object Id, ProcessName, StartTime, MainWindowTitle | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
    Get-ChildItem "$env:LOCALAPPDATA\Packages\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe\LocalState\DiagOutputDir" -Filter '*.log' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 2 | ForEach-Object { Write-Host "-- $($_.Name)"; Get-Content $_.FullName -Tail 25 | Write-Host }
    Get-Process 'ChildLock-Setup*' -ErrorAction SilentlyContinue | Stop-Process -Force
    if (-not $p.HasExited) { $p.Kill() }
    throw "$Name hangs"
}

winget --version
# 0x8A150028: valid, with warnings. GitHub's winget can be older than the newest manifest version.
Invoke-Winget 'validate' "validate --manifest `"$Manifest`" --disable-interactivity" 0, 0x8A150028
Invoke-Winget 'settings' 'settings --enable LocalManifestFiles'
$install = "install --manifest `"$Manifest`" --silent --accept-package-agreements --accept-source-agreements --disable-interactivity"
# From its own list, winget marks a download as trusted (it was scanned there). From local files it doesn't, and
# SmartScreen would ask about the unsigned setup with nobody here to answer.
$env:SEE_MASK_NOZONECHECKS = '1'
Invoke-Winget 'install' $install

$installed = (Get-Item $exe).VersionInfo.ProductVersion
if ($installed -ne $version) { throw "Installed $installed, expected $version" }
Write-Host "installed $installed in $(Split-Path $exe)"
if (-not ((dotnet --list-runtimes) -match '^Microsoft\.WindowsDesktop\.App 10\.')) { throw 'The .NET 10 Desktop Runtime is missing' }

Invoke-Winget 'uninstall' "uninstall --manifest `"$Manifest`" --silent --accept-source-agreements --disable-interactivity"
# The uninstaller finishes from a copy of itself, a moment after winget returns.
for ($i = 0; $i -lt 20 -and (Test-Path (Split-Path $exe)); $i++) { Start-Sleep -Milliseconds 500 }
if (Test-Path (Split-Path $exe)) { throw 'The ChildLock folder is still there' }
Write-Host 'all steps passed'
