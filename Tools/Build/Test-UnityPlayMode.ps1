[CmdletBinding()]
param(
    [string]$UnityEditor = $env:UNITY_EDITOR_PATH,
    [string]$OutputDirectory = "Builds/Android",
    [ValidateRange(60,1800)][int]$TimeoutSeconds = 900,
    [switch]$IsolatedCheckout
)
$ErrorActionPreference = "Stop"
if (-not $IsolatedCheckout) { throw "Use a disposable checkout and isolated OS test account, then pass -IsolatedCheckout." }
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$versionLine = Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
$version = ($versionLine -split ':', 2)[1].Trim()
if (-not $UnityEditor) { $UnityEditor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe" }
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw "Install and activate Unity $version, or set UNITY_EDITOR_PATH." }
if (-not [IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $root $OutputDirectory }
$out = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$log = Join-Path $out "unity-startup-smoke.log"
if (Test-Path -LiteralPath $log) { Remove-Item -LiteralPath $log -Force }
$old = $env:BRICKORA_SMOKE_ISOLATED
try {
    $env:BRICKORA_SMOKE_ISOLATED = "1"
    # Do not use -quit: the test exits Unity after the Play Mode round trip.
    # Do not use -nographics: the test initializes actual meshes and cameras.
    $arguments = "-batchmode -projectPath `"$root`" -executeMethod Brickora.Editor.StartupSmoke.Run -logFile `"$log`""
    $process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -PassThru
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        if (-not $process.HasExited) { $process.Kill() }
        throw "Startup smoke timed out; inspect $log. Discard this test checkout."
    }
    if ($process.ExitCode -ne 0) { throw "Unity startup smoke failed (exit $($process.ExitCode)); inspect $log." }
    if (-not (Test-Path -LiteralPath $log) -or -not (Select-String -Path $log -SimpleMatch "BRICKORA_STARTUP_SMOKE_PASSED" -Quiet)) {
        throw "Missing startup smoke pass marker; inspect $log."
    }
    Write-Host "Unity startup smoke passed. This does not certify input, rendering quality or Android behavior."
} finally {
    $env:BRICKORA_SMOKE_ISOLATED = $old
}
