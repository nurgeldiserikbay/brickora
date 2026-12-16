#!/usr/bin/env python3
"""Fake adb command for hosted smoke harness tests; never touches a device."""
import os
import sys
from pathlib import Path

mode = os.environ["BRICKORA_FAKE_ADB_MODE"]
state = Path(os.environ["BRICKORA_FAKE_ADB_STATE"])
args = sys.argv[1:]
if args[:2] != ["-s", "fixture-device"]:
    raise SystemExit("missing explicit device selection")
args = args[2:]
package = "com.thelightcome.brickora"
component = package + "/com.unity3d.player.UnityPlayerActivity"

def respond(value):
    print(value)
    raise SystemExit(0)

if args == ["get-state"]:
    respond("unauthorized" if mode == "unauthorized" else "device")
if args == ["shell", "getprop", "ro.product.cpu.abilist"]:
    respond("armeabi-v7a" if mode == "wrong_abi" else "arm64-v8a,armeabi-v7a")
if args == ["shell", "getprop", "ro.build.version.sdk"]:
    respond("36")
if args == ["shell", "getconf", "PAGE_SIZE"]:
    respond("16384")
if len(args) == 3 and args[:2] == ["install", "-r"] and Path(args[2]).is_file():
    respond("Failure" if mode == "install_failed" else "Success")
if args == ["shell", "cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", package]:
    respond(component)
if args == ["shell", "am", "force-stop", package]:
    respond("")
if args == ["shell", "am", "start", "-W", "-n", component]:
    respond("Status: ok")
if args == ["shell", "pidof", package]:
    count = int(state.read_text()) if state.exists() else 0
    state.write_text(str(count + 1))
    if mode == "crash" and count > 0:
        raise SystemExit(1)
    respond("4568" if mode == "restart" and count > 0 else "4567")
if args == ["shell", "dumpsys", "activity", "activities"]:
    respond("topResumedActivity=ActivityRecord{abc u0 " + ("other.app/.Main" if mode == "background" else component) + " t1}")
if args == ["logcat", "-d", "--pid=4567", "-t", "1000"]:
    respond("FATAL EXCEPTION: main" if mode == "fatal" else "Unity: fixture")
if len(args) == 4 and args[:3] == ["shell", "screencap", "-p"] and args[3].startswith("/data/local/tmp/brickora-smoke-"):
    respond("")
if len(args) == 3 and args[0] == "pull" and args[1].startswith("/data/local/tmp/brickora-smoke-"):
    Path(args[2]).write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(32))
    respond("")
if len(args) == 4 and args[:3] == ["shell", "rm", "-f"] and args[3].startswith("/data/local/tmp/brickora-smoke-"):
    respond("")
raise SystemExit("unexpected adb argument vector: " + repr(args))
