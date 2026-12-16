[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Serial,
    [string]$UnityEditor=$env:UNITY_EDITOR_PATH,
    [string]$Adb=$env:ADB_PATH,
    [switch]$IsolatedCheckout,
    [switch]$CaptureScreenshot
)
$ErrorActionPreference="Stop"
if (-not $IsolatedCheckout) { throw "Use a disposable clean checkout and isolated OS test account." }
$root=(Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$sha=(& git -C $root rev-parse HEAD | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $sha -notmatch '^[a-f0-9]{40}$') { throw "Cannot identify candidate commit." }
$dirty=& git -C $root status --porcelain
if ($LASTEXITCODE -ne 0 -or $dirty) { throw "Candidate checkout must be clean before testing." }
$out=Join-Path $root ("Builds/Acceptance/"+$sha.Substring(0,12)+"-"+[Guid]::NewGuid().ToString("N").Substring(0,8))
New-Item -ItemType Directory -Path $out -Force | Out-Null
$report=[ordered]@{commit=$sha; startedUtc=[DateTime]::UtcNow.ToString("o"); result="incomplete"; stage="preflight"; apkSha256=$null; deviceReport=$null; limitations="Development APK launch only; manual gameplay, visual review and signed release remain required."}
function Save-Report { $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $out "candidate.json") -Encoding UTF8 }
Save-Report
try {
    # Detect USB/authorization failures before spending time compiling Unity.
    if (-not $Adb) {
        $command=Get-Command adb -ErrorAction SilentlyContinue
        if ($command) { $Adb=$command.Source }
        else {
            $editor=$UnityEditor
            if (-not $editor -and $env:ProgramFiles) {
                $versionLine=Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
                $version=($versionLine -split ':',2)[1].Trim()
                $editor=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
            }
            if ($editor) {
                $bundled=Join-Path (Split-Path -Parent $editor) "Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"
                if (Test-Path -LiteralPath $bundled -PathType Leaf) { $Adb=$bundled }
            }
        }
    }
    if (-not $Adb) { throw "ADB not found. Set ADB_PATH to adb.exe or install Unity Android Build Support." }
    $usbHelp="Device is not authorized/connected. Unlock the phone, enable USB debugging, reconnect USB and accept the RSA prompt. Confirm adb devices reports device."
    try {
        $state=(& $Adb -s $Serial get-state 2>$null | Out-String).Trim()
        if ($LASTEXITCODE -ne 0 -or $state -ne "device") { throw $usbHelp }
    } catch { throw $usbHelp }
    $abi=(& $Adb -s $Serial shell getprop ro.product.cpu.abilist | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $abi -notmatch '(^|,)arm64-v8a(,|$)') { throw "Target device does not support the ARM64 APK." }
    $report.stage="startup"; Save-Report
    & (Join-Path $PSScriptRoot "Test-UnityPlayMode.ps1") -UnityEditor $UnityEditor -OutputDirectory $out -IsolatedCheckout
    $report.stage="build"; Save-Report
    & (Join-Path $PSScriptRoot "Build-Android.ps1") -UnityEditor $UnityEditor -OutputDirectory $out
    $apk=Join-Path $out "Brickora-development.apk"
    $report.apkSha256=(Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
    $report.stage="device"; Save-Report
    $deviceOut=Join-Path $out "device"
    & (Join-Path $PSScriptRoot "Test-AndroidDevice.ps1") -Serial $Serial -Adb $Adb -Apk $apk -OutputDirectory $deviceOut -CaptureScreenshot:$CaptureScreenshot
    $reports=@(Get-ChildItem -LiteralPath $deviceOut -Filter "report.json" -Recurse -File)
    if ($reports.Count -ne 1) { throw "Expected exactly one device report." }
    $device=Get-Content -LiteralPath $reports[0].FullName -Raw | ConvertFrom-Json
    if ($device.result -ne "launch-smoke-passed" -or $device.apkSha256 -ne $report.apkSha256) { throw "Device evidence does not match candidate APK." }
    if ((Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash -ne $report.apkSha256) { throw "Candidate APK changed during device testing." }
    $finalSha=(& git -C $root rev-parse HEAD | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $finalSha -ne $sha) { throw "Candidate commit changed during testing." }
    $report.deviceReport=$device
    $report.stage="complete"; $report.result="development-launch-passed"
} catch {
    $report.result="failed"
    throw
} finally {
    $report.finishedUtc=[DateTime]::UtcNow.ToString("o")
    Save-Report
    Write-Host "Candidate evidence: $out"
}
