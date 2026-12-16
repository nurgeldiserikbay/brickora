[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Serial,
    [string]$Adb = $env:ADB_PATH,
    [string]$Apk = "Builds/Android/Brickora-development.apk",
    [string]$OutputDirectory = "Builds/Android/smoke",
    [ValidateRange(5,60)][int]$ObservationSeconds = 10
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
if (-not $Adb) {
    $command = Get-Command adb -ErrorAction SilentlyContinue
    if (-not $command) { throw "Set ADB_PATH to the Android platform-tools adb.exe." }
    $Adb = $command.Source
}
if (-not [IO.Path]::IsPathRooted($Apk)) { $Apk = Join-Path $root $Apk }
if (-not (Test-Path -LiteralPath $Apk -PathType Leaf)) { throw "Build the development APK first." }
if (-not [IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $root $OutputDirectory }
$out = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$package = "com.thelightcome.brickora"
function Invoke-Device {
    param([Parameter(ValueFromRemainingArguments=$true)][string[]]$Arguments)
    $lines = & $Adb -s $Serial @Arguments
    if ($LASTEXITCODE -ne 0) { throw "adb failed: $($Arguments[0]) (exit $LASTEXITCODE)." }
    $lines
}
if ((Invoke-Device get-state | Out-String).Trim() -ne "device") { throw "Target device is not authorized/connected." }
$abi = (Invoke-Device shell getprop ro.product.cpu.abilist | Out-String).Trim()
if ($abi -notmatch '(^|,)arm64-v8a(,|$)') { throw "Device does not support the ARM64 APK." }
# No uninstall, data wipe, log clearing or permission grants.
$install = Invoke-Device install -r $Apk
$install | Set-Content (Join-Path $out "install.txt") -Encoding UTF8
if (($install | Out-String) -notmatch '\bSuccess\b') { throw "APK installation not confirmed." }
$resolved = Invoke-Device shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER $package
$component = $resolved | Where-Object { $_ -match '^com\.thelightcome\.brickora/' } | Select-Object -Last 1
if (-not $component) { throw "No launcher activity resolved." }
$component = $component.Trim()
Invoke-Device shell am force-stop $package | Out-Null
$launch = Invoke-Device shell am start -W -n $component
$launch | Set-Content (Join-Path $out "launch.txt") -Encoding UTF8
if (($launch | Out-String) -notmatch 'Status:\s+ok') { throw "Launcher did not report Status: ok." }
Start-Sleep -Seconds $ObservationSeconds
$pidText = (Invoke-Device shell pidof $package | Out-String).Trim()
if ($pidText -notmatch '^\d+(\s+\d+)*$') { throw "Brickora process is no longer running." }
# Limit logs to the tested application process rather than unrelated device logs.
$appPid = ($pidText -split '\s+')[0]
$log = Invoke-Device logcat -d "--pid=$appPid" -t 1000
$log | Set-Content (Join-Path $out "app-log.txt") -Encoding UTF8
if (($log | Out-String) -match 'FATAL EXCEPTION|Fatal signal|AndroidRuntime.*FATAL') { throw "Fatal app log detected." }
$remote = "/data/local/tmp/brickora-smoke-$([Guid]::NewGuid().ToString('N')).png"
try {
    Invoke-Device shell screencap -p $remote | Out-Null
    Invoke-Device pull $remote (Join-Path $out "launch.png") | Out-Null
} finally {
    & $Adb -s $Serial shell rm -f $remote | Out-Null
}
Write-Host "Launch smoke passed: app process running after $ObservationSeconds seconds. Inspect screenshot and manually verify gameplay."
