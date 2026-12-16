"""Run the actual PowerShell device launcher against a fake adb on hosted Linux."""
import json
import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent

class DeviceSmokeTests(unittest.TestCase):
    def test_device_paths(self):
        with tempfile.TemporaryDirectory(prefix="brickora smoke ") as folder:
            root = Path(folder)
            adb = root / "fake adb"
            shutil.copyfile(HERE / "fake_adb.py", adb)
            adb.chmod(0o755)
            apk = root / "fixture APK.apk"
            apk.write_bytes(b"not an actual APK; mock only")
            cases = ("success", "screenshot", "unauthorized", "wrong_abi", "install_failed",
                     "crash", "restart", "background", "fatal")
            for mode in cases:
                with self.subTest(mode=mode):
                    env = dict(os.environ, BRICKORA_FAKE_ADB_MODE=mode,
                               BRICKORA_FAKE_ADB_STATE=str(root / (mode + ".state")))
                    out = root / mode
                    cmd = ["pwsh", "-NoProfile", "-File", str(HERE / "Test-AndroidDevice.ps1"),
                           "-Serial", "fixture-device", "-Adb", str(adb), "-Apk", str(apk),
                           "-OutputDirectory", str(out), "-ObservationSeconds", "5"]
                    if mode == "screenshot":
                        cmd.append("-CaptureScreenshot")
                    run = subprocess.run(cmd, env=env, capture_output=True, text=True, timeout=45)
                    reports = list(out.glob("*/report.json"))
                    if mode in ("success", "screenshot"):
                        self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
                        self.assertEqual(len(reports), 1)
                        report = json.loads(reports[0].read_text(encoding="utf-8-sig"))
                        self.assertEqual(report["result"], "launch-smoke-passed")
                        self.assertEqual(report["pageSize"], "16384")
                        self.assertEqual(report["screenshotCaptured"], mode == "screenshot")
                        self.assertEqual((reports[0].parent / "launch.png").exists(), mode == "screenshot")
                        self.assertNotIn("fixture-device", reports[0].read_text(encoding="utf-8-sig"))
                    else:
                        self.assertNotEqual(run.returncode, 0, run.stdout + run.stderr)
                        self.assertEqual(reports, [])
                        expected = {"unauthorized": "not authorized", "wrong_abi": "ARM64",
                                    "install_failed": "installation not confirmed", "crash": "adb failed",
                                    "restart": "restarted", "background": "foreground activity",
                                    "fatal": "Fatal app log"}[mode]
                        self.assertIn(expected, run.stdout + run.stderr)

if __name__ == "__main__":
    unittest.main()
