[CmdletBinding()]
param(
    [string]$UnityEditor = $env:UNITY_EDITOR_PATH,
    [string]$OutputDirectory = "Builds/Android",
    [switch]$VerifyOnly
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$versionLine = Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
$version = ($versionLine -split ':', 2)[1].Trim()
if (-not $UnityEditor) {
    $UnityEditor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) {
    throw "Install Unity $version with Android Build Support (SDK, NDK, OpenJDK), activate it, or set UNITY_EDITOR_PATH."
}
if (-not [System.IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $root $OutputDirectory }
$out = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$apk = Join-Path $out "Brickora-development.apk"
$log = Join-Path $out "unity.log"
$marker = if ($VerifyOnly) { "BRICKORA_PROJECT_VERIFIED" } else { "BRICKORA_APK_READY" }
$method = if ($VerifyOnly) { "Brickora.Editor.ProjectVerification.Verify" } else { "Brickora.Editor.AndroidBuild.Build" }
if (Test-Path $log) { Remove-Item $log -Force }
if (-not $VerifyOnly -and (Test-Path $apk)) { Remove-Item $apk -Force }
$old = $env:BRICKORA_APK_PATH
try {
    $env:BRICKORA_APK_PATH = $apk
    $arguments = "-batchmode -quit -projectPath `"$root`" -buildTarget Android -executeMethod $method -logFile `"$log`""
    $process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "Unity exited with $($process.ExitCode); inspect $log." }
    if (-not (Test-Path $log) -or -not (Select-String -Path $log -SimpleMatch $marker -Quiet)) { throw "Unity did not emit $marker; inspect $log." }
    if (-not $VerifyOnly) {
        if (-not (Test-Path -LiteralPath $apk -PathType Leaf)) { throw "No APK generated." }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($apk)
        try {
            if (-not $zip.GetEntry("AndroidManifest.xml")) { throw "APK missing AndroidManifest.xml." }
            if (-not ($zip.Entries | Where-Object { $_.FullName -like "lib/arm64-v8a/libil2cpp.so" })) { throw "APK missing ARM64 IL2CPP library." }
        } finally { $zip.Dispose() }
        Get-FileHash -Algorithm SHA256 -LiteralPath $apk | Format-List
        Write-Host "Verified APK archive: $apk"
    }
    Write-Host "Unity gate completed. Play Mode and physical-device testing remain required."
} finally {
    $env:BRICKORA_APK_PATH = $old
}
