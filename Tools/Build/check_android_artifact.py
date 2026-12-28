"""Read-only structural and 16 KiB ELF checks for Brickora Android artifacts."""
import argparse
import os
import re
import xml.etree.ElementTree as ET
import struct
import subprocess
import sys
import zipfile
from pathlib import Path

PAGE = 16384
MACHINES = {"arm64-v8a": 183, "x86_64": 62}
# 32-bit ARM, for devices such as the Galaxy Tab A 10.1 (2019) that run a
# 32-bit Android. Those use 4 KiB pages only, so no 16 KiB check applies.
MACHINES_32 = {"armeabi-v7a": 40}


def check_elf(stream, size, machine):
    header = stream.read(64)
    if len(header) != 64 or header[:4] != b"\x7fELF" or header[4:7] != b"\x02\x01\x01":
        raise ValueError("expected little-endian ELF64")
    fields = struct.unpack("<16sHHIQQQIHHHHHH", header)
    _, elf_type, elf_machine, version, _, phoff, _, _, ehsize, phentsize, phnum, *_ = fields
    if elf_type != 3 or elf_machine != machine or version != 1 or ehsize != 64:
        raise ValueError("unexpected ELF type, architecture or header")
    if phoff < 64 or phentsize != 56 or not 0 < phnum <= 4096 or phoff + phentsize * phnum > size:
        raise ValueError("invalid program header table")
    stream.seek(phoff)
    loads = 0
    for _ in range(phnum):
        raw = stream.read(56)
        if len(raw) != 56:
            raise ValueError("truncated program header")
        kind, _, offset, vaddr, _, filesz, memsz, alignment = struct.unpack("<IIQQQQQQ", raw)
        if kind != 1:
            continue
        loads += 1
        if alignment < PAGE or alignment & (alignment - 1) or (offset - vaddr) % alignment:
            raise ValueError(f"PT_LOAD alignment is not 16 KiB compatible ({alignment})")
        if filesz > memsz or offset + filesz > size:
            raise ValueError("invalid PT_LOAD extent")
    if not loads:
        raise ValueError("no load segments")


def check_elf32(stream, size, machine):
    header = stream.read(52)
    if len(header) != 52 or header[:4] != b"\x7fELF" or header[4:7] != b"\x01\x01\x01":
        raise ValueError("expected little-endian ELF32")
    elf_type, elf_machine, version, _, phoff, _, _, ehsize, phentsize, phnum = struct.unpack("<HHIIIIIHHH", header[16:46])
    if elf_type != 3 or elf_machine != machine or version != 1 or ehsize != 52:
        raise ValueError("unexpected ELF type, architecture or header")
    if phoff < 52 or phentsize != 32 or not 0 < phnum <= 4096 or phoff + phentsize * phnum > size:
        raise ValueError("invalid program header table")


def check_archive(path):
    bundle = path.suffix.lower() == ".aab"
    if not bundle and path.suffix.lower() != ".apk":
        raise ValueError("expected .apk or .aab")
    with zipfile.ZipFile(path) as archive:
        names = archive.namelist()
        if len(names) != len(set(names)):
            raise ValueError("duplicate archive entries")
        expected = (
            ("BundleConfig.pb", "base/manifest/AndroidManifest.xml", "base/lib/arm64-v8a/libil2cpp.so",
             "base/lib/armeabi-v7a/libil2cpp.so")
            if bundle else ("AndroidManifest.xml", "lib/arm64-v8a/libil2cpp.so", "lib/armeabi-v7a/libil2cpp.so")
        )
        for name in expected:
            if name not in names or archive.getinfo(name).file_size == 0:
                raise ValueError("missing or empty " + name)
        checked = checked32 = 0
        for entry in archive.infolist():
            parts = entry.filename.split("/")
            if not entry.filename.endswith(".so"):
                continue
            if bundle and len(parts) == 4 and parts[1] == "lib":
                abi = parts[2]
            elif not bundle and len(parts) == 3 and parts[0] == "lib":
                abi = parts[1]
            else:
                continue
            if abi not in MACHINES and abi not in MACHINES_32:
                raise ValueError("unexpected ABI: " + abi)
            try:
                with archive.open(entry) as stream:
                    if abi in MACHINES:
                        check_elf(stream, entry.file_size, MACHINES[abi])
                    else:
                        check_elf32(stream, entry.file_size, MACHINES_32[abi])
            except ValueError as error:
                raise ValueError(entry.filename + ": " + str(error)) from error
            if abi in MACHINES:
                checked += 1
            else:
                checked32 += 1
        if not checked:
            raise ValueError("no native libraries checked")
    print(f"PASS ELF 16 KiB PT_LOAD alignment: {checked} libraries; 32-bit ARM: {checked32} libraries")


def run_bundletool(java, jar, *args):
    result = subprocess.run([java, "-jar", str(jar), *args], capture_output=True, text=True, timeout=120)
    if result.returncode:
        raise ValueError("bundletool failed: " + args[0] + " " + (args[1] if len(args)>1 else ""))
    return result.stdout.strip()


ANDROID = "{http://schemas.android.com/apk/res/android}"


def check_release_manifest(xml, version_name, version_code, min_api=36):
    try:
        root = ET.fromstring(xml)
    except ET.ParseError as error:
        raise ValueError("invalid bundle manifest XML") from error
    if root.tag != "manifest" or root.get("package") != "com.thelightcome.brickora":
        raise ValueError("unexpected Android application ID")
    if root.get(ANDROID + "versionName") != version_name or root.get(ANDROID + "versionCode") != version_code:
        raise ValueError("bundle version does not match requested release")
    sdk = root.find("uses-sdk")
    target = sdk.get(ANDROID + "targetSdkVersion", "") if sdk is not None else ""
    if not target.isascii() or not target.isdigit() or int(target) < min_api:
        raise ValueError("target SDK must be >= " + str(min_api))
    app = root.find("application")
    if app is None or any(app.get(ANDROID + key, "false") != "false" for key in ("debuggable", "testOnly")):
        raise ValueError("release manifest is debuggable, test-only or invalid")
    # Ads come from AdMob. A release must carry exactly one real AdMob app ID,
    # never Google's sample one, which only serves test ads.
    # This is not a general tracker/privacy audit.
    app_ids = [child.get(ANDROID + "value", "") for child in root.iter("meta-data")
               if child.get(ANDROID + "name", "") == "com.google.android.gms.ads.APPLICATION_ID"]
    if len(app_ids) != 1 or not re.fullmatch(r"ca-app-pub-[0-9]{10,20}~[0-9]{6,12}", app_ids[0]):
        raise ValueError("release manifest needs exactly one AdMob app ID")
    if app_ids[0].startswith("ca-app-pub-3940256099942544"):
        raise ValueError("release uses Google's sample AdMob app ID")
    return target


def verify_upload_signature(path, java, fingerprint):
    normalized = re.sub(r"[:\s]", "", fingerprint).upper()
    if not re.fullmatch(r"[0-9A-F]{64}", normalized):
        raise ValueError("expected upload certificate SHA-256 fingerprint (64 hex digits)")
    checker = Path(__file__).with_name("VerifyUploadSignature.java")
    result = subprocess.run([java, str(checker), str(path.resolve()), normalized],
                            capture_output=True, text=True, timeout=120)
    if result.returncode or "PASS upload signature" not in result.stdout:
        raise ValueError("AAB signature or upload certificate verification failed")
    print(result.stdout.strip())


def check_bundle_policy(path, java, jar, min_api=36, version_name=None, version_code=None):
    if not jar.is_file():
        raise ValueError("bundletool JAR not found")
    option = "--bundle=" + str(path.resolve())
    run_bundletool(java, jar, "validate", option)
    manifest = run_bundletool(java, jar, "dump", "manifest", option)
    target = check_release_manifest(manifest, version_name, version_code, min_api)
    config = run_bundletool(java, jar, "dump", "config", option)
    if "PAGE_ALIGNMENT_16K" not in config or "PAGE_ALIGNMENT_4K" in config:
        raise ValueError("bundle does not request 16 KiB ZIP alignment")
    print("PASS bundletool validation, target API " + target + ", 16 KiB ZIP alignment request")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("artifact", type=Path)
    parser.add_argument("--bundletool", type=Path)
    parser.add_argument("--java", default="java")
    args = parser.parse_args()
    try:
        check_archive(args.artifact)
        if args.artifact.suffix.lower() == ".aab":
            if args.bundletool is None:
                raise ValueError("AAB policy check requires --bundletool")
            version_name = os.environ.get("BRICKORA_VERSION_NAME")
            version_code = os.environ.get("BRICKORA_VERSION_CODE")
            fingerprint = os.environ.get("BRICKORA_UPLOAD_CERT_SHA256")
            if not version_name or not version_code or not fingerprint:
                raise ValueError("set release version and BRICKORA_UPLOAD_CERT_SHA256")
            check_bundle_policy(args.artifact, args.java, args.bundletool,
                                version_name=version_name, version_code=version_code)
            verify_upload_signature(args.artifact, args.java, fingerprint)
    except (OSError, ValueError, zipfile.BadZipFile, struct.error, subprocess.SubprocessError) as error:
        print("FAIL Android artifact check:", error, file=sys.stderr)
        return 1
    print("Artifact checks passed; generated APK alignment and device behavior must still be verified.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
