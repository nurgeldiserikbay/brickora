"""Read-only structural and 16 KiB ELF checks for Brickora Android artifacts."""
import argparse
import struct
import subprocess
import sys
import zipfile
from pathlib import Path

PAGE = 16384
MACHINES = {"arm64-v8a": 183, "x86_64": 62}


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


def check_archive(path):
    bundle = path.suffix.lower() == ".aab"
    if not bundle and path.suffix.lower() != ".apk":
        raise ValueError("expected .apk or .aab")
    with zipfile.ZipFile(path) as archive:
        names = archive.namelist()
        if len(names) != len(set(names)):
            raise ValueError("duplicate archive entries")
        expected = (
            ("BundleConfig.pb", "base/manifest/AndroidManifest.xml", "base/lib/arm64-v8a/libil2cpp.so")
            if bundle else ("AndroidManifest.xml", "lib/arm64-v8a/libil2cpp.so")
        )
        for name in expected:
            if name not in names or archive.getinfo(name).file_size == 0:
                raise ValueError("missing or empty " + name)
        checked = 0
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
            if abi not in MACHINES:
                raise ValueError("unexpected non-64-bit ABI: " + abi)
            try:
                with archive.open(entry) as stream:
                    check_elf(stream, entry.file_size, MACHINES[abi])
            except ValueError as error:
                raise ValueError(entry.filename + ": " + str(error)) from error
            checked += 1
        if not checked:
            raise ValueError("no native libraries checked")
    print(f"PASS ELF 16 KiB PT_LOAD alignment: {checked} libraries")


def run_bundletool(java, jar, *args):
    result = subprocess.run([java, "-jar", str(jar), *args], capture_output=True, text=True, timeout=120)
    if result.returncode:
        raise ValueError("bundletool failed: " + args[0] + " " + (args[1] if len(args)>1 else ""))
    return result.stdout.strip()


def check_bundle_policy(path, java, jar, min_api=36):
    if not jar.is_file():
        raise ValueError("bundletool JAR not found")
    option = "--bundle=" + str(path.resolve())
    run_bundletool(java, jar, "validate", option)
    target = run_bundletool(java, jar, "dump", "manifest", option,
                            "--xpath=/manifest/uses-sdk/@android:targetSdkVersion")
    if not target.isascii() or not target.isdigit() or int(target) < min_api:
        raise ValueError("target SDK must be >= " + str(min_api))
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
            check_bundle_policy(args.artifact, args.java, args.bundletool)
    except (OSError, ValueError, zipfile.BadZipFile, struct.error, subprocess.SubprocessError) as error:
        print("FAIL Android artifact check:", error, file=sys.stderr)
        return 1
    print("Artifact checks passed; actual signature/certificate and device behavior must still be verified.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
