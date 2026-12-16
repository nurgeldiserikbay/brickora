[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Serial,
    [string]$Adb = $env:ADB_PATH,
    [string]$Apk = "Builds/Android/Brickora-development.apk",
    [string]$OutputDirectory = "Builds/Android/smoke",
    [ValidateRange(5,60)][int]$ObservationSeconds = 10,
    [switch]$CaptureScreenshot
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
if (-not $Adb) {
    $command = Get-Command adb -ErrorAction SilentlyContinue
    if (-not $command) { throw "Set ADB_PATH to Android platform-tools adb.exe." }
    $Adb = $command.Source
}
if (-not [IO.Path]::IsPathRooted($Apk)) { $Apk = Join-Path $root $Apk }
if (-not (Test-Path -LiteralPath $Apk -PathType Leaf)) { throw "Build the development APK first." }
if (-not [IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $root $OutputDirectory }
# Keep each run's evidence separate. A failed run must not reuse an earlier pass.
$out = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) ("run-" + [DateTime]::UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + [Guid]::NewGuid().ToString("N").Substring(0,8))
New-Item -ItemType Directory -Path $out -Force | Out-Null
$package = "com.thelightcome.brickora"
function Invoke-Device {
    param([Parameter(Mandatory=$true)][string[]]$Arguments)
    $lines = & $Adb -s $Serial @Arguments
    if ($LASTEXITCODE -ne 0) { throw "adb failed: $($Arguments[0]) (exit $LASTEXITCODE)." }
    $lines
}
function Get-AppPid {
    $value = (Invoke-Device -Arguments @("shell","pidof",$package) | Out-String).Trim()
    if ($value -notmatch '^\d+$') { throw "Brickora main process missing or ambiguous." }
    return $value
}
function Assert-Foreground {
    $activities = Invoke-Device -Arguments @("shell","dumpsys","activity","activities")
    $resumed = @($activities | Where-Object { $_ -match 'mResumedActivity|topResumedActivity|ResumedActivity:' })
    if (-not ($resumed | Where-Object { $_ -match '\bcom\.thelightcome\.brickora/[A-Za-z0-9_.$]+' })) {
        throw "Brickora foreground activity could not be confirmed. Unlock the test device and inspect it."
    }
}
if ((Invoke-Device -Arguments @("get-state") | Out-String).Trim() -ne "device") { throw "Target device is not authorized/connected." }
$abi = (Invoke-Device -Arguments @("shell","getprop","ro.product.cpu.abilist") | Out-String).Trim()
if ($abi -notmatch '(^|,)arm64-v8a(,|$)') { throw "Device does not support the ARM64 APK." }
$api = (Invoke-Device -Arguments @("shell","getprop","ro.build.version.sdk") | Out-String).Trim()
$page = "unknown"
try { $page = (Invoke-Device -Arguments @("shell","getconf","PAGE_SIZE") | Out-String).Trim() } catch { Write-Warning "Device page size unavailable." }
# No uninstall, data wipe, log clearing or permission grants.
$install = Invoke-Device -Arguments @("install","-r",$Apk)
$install | Set-Content -LiteralPath (Join-Path $out "install.txt") -Encoding UTF8
if (($install | Out-String) -notmatch '\bSuccess\b') { throw "APK installation not confirmed." }
$resolved = Invoke-Device -Arguments @("shell","cmd","package","resolve-activity","--brief","-a","android.intent.action.MAIN","-c","android.intent.category.LAUNCHER",$package)
$component = $resolved | Where-Object { $_ -match '^com\.thelightcome\.brickora/[A-Za-z0-9_.$]+$' } | Select-Object -Last 1
if (-not $component) { throw "No launcher activity resolved." }
$component = $component.Trim()
Invoke-Device -Arguments @("shell","am","force-stop",$package) | Out-Null
$launch = Invoke-Device -Arguments @("shell","am","start","-W","-n",$component)
$launch | Set-Content -LiteralPath (Join-Path $out "launch.txt") -Encoding UTF8
if (($launch | Out-String) -notmatch 'Status:\s+ok') { throw "Launcher did not report Status: ok." }
$appPid = Get-AppPid
for ($i=0; $i -lt $ObservationSeconds; $i++) {
    Start-Sleep -Seconds 1
    if ((Get-AppPid) -ne $appPid) { throw "Brickora process restarted during observation." }
}
Assert-Foreground
# Only process-scoped logs; do not collect full device logcat.
$log = Invoke-Device -Arguments @("logcat","-d","--pid=$appPid","-t","1000")
$log | Set-Content -LiteralPath (Join-Path $out "app-log.txt") -Encoding UTF8
if (($log | Out-String) -match 'FATAL EXCEPTION|Fatal signal|AndroidRuntime.*FATAL|ANR in com\.thelightcome\.brickora') { throw "Fatal app log detected." }
if ($CaptureScreenshot) {
    Assert-Foreground
    $remote = "/data/local/tmp/brickora-smoke-$([Guid]::NewGuid().ToString('N')).png"
    $imagePath = Join-Path $out "launch.png"
    try {
        Invoke-Device -Arguments @("shell","screencap","-p",$remote) | Out-Null
        Invoke-Device -Arguments @("pull",$remote,$imagePath) | Out-Null
        if (-not (Test-Path -LiteralPath $imagePath -PathType Leaf) -or (Get-Item -LiteralPath $imagePath).Length -lt 24) { throw "Screenshot missing or invalid." }
    } finally {
        & $Adb -s $Serial shell rm -f $remote | Out-Null
    }
}
$report = [ordered]@{
    result = "launch-smoke-passed"
    utc = [DateTime]::UtcNow.ToString("o")
    package = $package
    apkSha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $Apk).Hash
    androidApi = $api
    pageSize = $page
    abi = $abi
    observationSeconds = $ObservationSeconds
    samePid = $true
    foregroundConfirmed = $true
    screenshotCaptured = [bool]$CaptureScreenshot
    limitations = "Launch only; not gameplay, rendering, FPS, ANR certification or complete crash detection."
}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out "report.json") -Encoding UTF8
Write-Host "Launch smoke passed. Evidence: $out"
Write-Host "Manually verify gameplay; review logs locally before sharing."
