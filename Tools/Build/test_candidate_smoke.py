"""Test the real candidate orchestrator with isolated, stubbed child scripts."""
import json
import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
STARTUP = r'''
param([string]$UnityEditor,[string]$OutputDirectory,[switch]$IsolatedCheckout)
if (-not $IsolatedCheckout) { throw "missing isolation" }
Add-Content -LiteralPath $env:FIXTURE_TRACE -Value "startup"
if ($env:FIXTURE_MODE -eq "startup_failure") { throw "fixture startup failure" }
'''
BUILD = r'''
param([string]$UnityEditor,[string]$OutputDirectory)
Add-Content -LiteralPath $env:FIXTURE_TRACE -Value "build"
if ($env:FIXTURE_MODE -eq "build_failure") { throw "fixture build failure" }
Set-Content -LiteralPath (Join-Path $OutputDirectory "Brickora-development.apk") -Value "fixture APK"
'''
DEVICE = r'''
param([string]$Serial,[string]$Adb,[string]$Apk,[string]$OutputDirectory,[switch]$CaptureScreenshot)
Add-Content -LiteralPath $env:FIXTURE_TRACE -Value "device"
if ($Serial -ne "fixture") { throw "missing device selection" }
if ($env:FIXTURE_MODE -eq "device_failure") { throw "fixture device failure" }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$hash=(Get-FileHash -LiteralPath $Apk -Algorithm SHA256).Hash
if ($env:FIXTURE_MODE -eq "wrong_hash") { $hash="wrong" }
$report=@{result="launch-smoke-passed";apkSha256=$hash;screenshotCaptured=[bool]$CaptureScreenshot}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory "report.json")
if ($env:FIXTURE_MODE -eq "duplicate_report") {
    $extra=Join-Path $OutputDirectory "extra"
    New-Item -ItemType Directory -Path $extra | Out-Null
    $report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $extra "report.json")
}
if ($env:FIXTURE_MODE -eq "changed_apk") { Add-Content -LiteralPath $Apk -Value "changed" }
'''

ADB = r'''#!/usr/bin/env python3
import os
import sys
mode=os.environ["FIXTURE_MODE"]
if sys.argv[1:] == ["-s","fixture","get-state"]:
    if mode=="device_missing":
        raise SystemExit(1)
    print("unauthorized" if mode=="unauthorized" else "device")
elif sys.argv[1:] == ["-s","fixture","shell","getprop","ro.product.cpu.abilist"]:
    print("armeabi-v7a" if mode=="wrong_abi" else "arm64-v8a")
else:
    raise SystemExit("unexpected ADB invocation")
'''

class CandidateTests(unittest.TestCase):
    def test_orchestration(self):
        cases = {
            "success": ("complete", ["startup","build","device"]),
            "startup_failure": ("startup", ["startup"]),
            "build_failure": ("build", ["startup","build"]),
            "device_failure": ("device", ["startup","build","device"]),
            "wrong_hash": ("device", ["startup","build","device"]),
            "duplicate_report": ("device", ["startup","build","device"]),
            "changed_apk": ("device", ["startup","build","device"]),
            "unauthorized": ("preflight", []),
            "device_missing": ("preflight", []),
            "wrong_abi": ("preflight", []),
            "dirty": (None, []),
            "no_isolation": (None, []),
        }
        for mode, (stage, expected) in cases.items():
            with self.subTest(mode=mode), tempfile.TemporaryDirectory(prefix="brickora candidate ") as folder:
                root=Path(folder)
                scripts=root/"Tools"/"Build"
                scripts.mkdir(parents=True)
                shutil.copyfile(HERE/"Test-AndroidCandidate.ps1", scripts/"Test-AndroidCandidate.ps1")
                for name, source in (("Test-UnityPlayMode.ps1", STARTUP), ("Build-Android.ps1", BUILD), ("Test-AndroidDevice.ps1", DEVICE)):
                    (scripts/name).write_text(source)
                adb=root/"fixture adb"
                adb.write_text(ADB)
                adb.chmod(0o755)
                (root/".gitignore").write_text("Builds/\ntrace.txt\n")
                def git(*args):
                    return subprocess.run(["git","-C",str(root),*args],check=True,capture_output=True,text=True).stdout.strip()
                git("init","-q")
                git("add",".")
                git("-c","user.name=Fixture","-c","user.email=fixture@example.invalid","commit","-qm","fixture")
                sha=git("rev-parse","HEAD")
                if mode=="dirty":
                    (root/"untracked.txt").write_text("dirty")
                trace=root/"trace.txt"
                env=dict(os.environ,FIXTURE_MODE=mode,FIXTURE_TRACE=str(trace))
                cmd=["pwsh","-NoProfile","-File",str(scripts/"Test-AndroidCandidate.ps1"),"-Serial","fixture","-Adb",str(adb),"-CaptureScreenshot"]
                if mode!="no_isolation":
                    cmd.append("-IsolatedCheckout")
                run=subprocess.run(cmd,env=env,capture_output=True,text=True,timeout=30)
                self.assertEqual(trace.read_text().splitlines() if trace.exists() else [],expected,run.stdout+run.stderr)
                reports=list((root/"Builds"/"Acceptance").glob("*/candidate.json"))
                if stage is None:
                    self.assertNotEqual(run.returncode,0)
                    self.assertEqual(reports,[])
                    continue
                self.assertEqual(len(reports),1,run.stdout+run.stderr)
                report=json.loads(reports[0].read_text(encoding="utf-8-sig"))
                self.assertEqual(report["commit"],sha)
                self.assertEqual(report["stage"],stage)
                self.assertIn("finishedUtc",report)
                if mode=="success":
                    self.assertEqual(run.returncode,0,run.stdout+run.stderr)
                    self.assertEqual(report["result"],"development-launch-passed")
                    self.assertEqual(report["apkSha256"],report["deviceReport"]["apkSha256"])
                    self.assertTrue(report["deviceReport"]["screenshotCaptured"])
                else:
                    self.assertNotEqual(run.returncode,0,run.stdout+run.stderr)
                    self.assertEqual(report["result"],"failed")
        print("PASS candidate orchestration: 12 isolated fixture scenarios")

if __name__=="__main__":
    unittest.main()
