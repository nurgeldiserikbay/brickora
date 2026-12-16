[CmdletBinding()]
param(
    [string]$UnityEditor = $env:UNITY_EDITOR_PATH,
    [string]$OutputDirectory = "Builds/Android",
    [switch]$VerifyOnly,
    [switch]$ReleaseBundle,
    [string]$BundletoolJar = $env:BUNDLETOOL_JAR,
    [string]$Python = "python",
    [string]$Java = "java"
)
$ErrorActionPreference = "Stop"
if ($VerifyOnly -and $ReleaseBundle) { throw "Choose VerifyOnly or ReleaseBundle, not both." }
if ($ReleaseBundle) {
    if (-not $BundletoolJar -or -not (Test-Path -LiteralPath $BundletoolJar -PathType Leaf)) { throw "Set BUNDLETOOL_JAR to an official bundletool JAR for release validation." }
    $BundletoolJar = (Resolve-Path -LiteralPath $BundletoolJar).Path
    if (-not (Get-Command $Python -ErrorAction SilentlyContinue) -or -not (Get-Command $Java -ErrorAction SilentlyContinue)) { throw "Python 3 and Java are required for release artifact checks." }
    foreach ($name in @("BRICKORA_KEYSTORE", "BRICKORA_KEY_ALIAS", "BRICKORA_KEYSTORE_PASSWORD", "BRICKORA_KEY_PASSWORD", "BRICKORA_VERSION_NAME", "BRICKORA_VERSION_CODE", "BRICKORA_UPLOAD_CERT_SHA256")) {
        if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) { throw "Missing release environment variable: $name" }
    }
}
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
$apk = Join-Path $out $(if ($ReleaseBundle) { "Brickora-release.aab" } else { "Brickora-development.apk" })
$log = Join-Path $out $(if ($ReleaseBundle) { "unity-release.log" } else { "unity.log" })
$marker = if ($VerifyOnly) { "BRICKORA_PROJECT_VERIFIED" } elseif ($ReleaseBundle) { "BRICKORA_AAB_READY" } else { "BRICKORA_APK_READY" }
$method = if ($VerifyOnly) { "Brickora.Editor.ProjectVerification.Verify" } elseif ($ReleaseBundle) { "Brickora.Editor.AndroidBuild.BuildRelease" } else { "Brickora.Editor.AndroidBuild.Build" }
if (Test-Path $log) { Remove-Item $log -Force }
if (-not $VerifyOnly -and (Test-Path $apk)) { Remove-Item $apk -Force }
$old = $env:BRICKORA_APK_PATH
$oldAab = $env:BRICKORA_AAB_PATH
try {
    if ($ReleaseBundle) { $env:BRICKORA_AAB_PATH = $apk } else { $env:BRICKORA_APK_PATH = $apk }
    $arguments = "-batchmode -quit -projectPath `"$root`" -buildTarget Android -executeMethod $method -logFile `"$log`""
    $process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "Unity exited with $($process.ExitCode); inspect $log." }
    if (-not (Test-Path $log) -or -not (Select-String -Path $log -SimpleMatch $marker -Quiet)) { throw "Unity did not emit $marker; inspect $log." }
    if (-not $VerifyOnly) {
        if (-not (Test-Path -LiteralPath $apk -PathType Leaf)) { throw "No Android artifact generated." }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($apk)
        try {
            if ($ReleaseBundle) {
                if (-not $zip.GetEntry("BundleConfig.pb") -or -not $zip.GetEntry("base/manifest/AndroidManifest.xml")) { throw "AAB missing bundle configuration or base manifest." }
                if (-not $zip.GetEntry("base/lib/arm64-v8a/libil2cpp.so")) { throw "AAB missing ARM64 IL2CPP library." }
                if (-not ($zip.Entries | Where-Object { $_.FullName -match "^META-INF/[^/]+\.(RSA|DSA|EC)$" })) { throw "AAB missing signature block." }
            } else {
                if (-not $zip.GetEntry("AndroidManifest.xml")) { throw "APK missing AndroidManifest.xml." }
                if (-not $zip.GetEntry("lib/arm64-v8a/libil2cpp.so")) { throw "APK missing ARM64 IL2CPP library." }
            }
        } finally { $zip.Dispose() }
        if ($ReleaseBundle) {
            & $Python (Join-Path $PSScriptRoot "check_android_artifact.py") $apk --bundletool $BundletoolJar --java $Java
            if ($LASTEXITCODE -ne 0) { throw "AAB failed manifest, signature or API 36 / 16 KiB release checks. Do not upload." }
        }
        Get-FileHash -Algorithm SHA256 -LiteralPath $apk | Format-List
        Write-Host "Android archive structure verified: $apk"
    }
    Write-Host "Unity gate completed. Play Mode and physical-device testing remain required."
} finally {
    $env:BRICKORA_APK_PATH = $old
    $env:BRICKORA_AAB_PATH = $oldAab
}
