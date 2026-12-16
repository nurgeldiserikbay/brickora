"""Synthetic fixtures only: no Unity installation or Android SDK required."""
import io
import struct
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch
from check_android_artifact import check_archive, check_elf, check_bundle_policy


def elf(alignment=16384, machine=183, kind=1, offset=0, vaddr=0):
    ident = b"\x7fELF\x02\x01\x01" + bytes(9)
    return (struct.pack("<16sHHIQQQIHHHHHH", ident, 3, machine, 1, 0, 64, 0, 0, 64, 56, 1, 0, 0, 0)
            + struct.pack("<IIQQQQQQ", kind, 5, offset, vaddr, vaddr, 120, 120, alignment))


class ArtifactChecks(unittest.TestCase):
    def test_good_elf(self):
        data = elf()
        check_elf(io.BytesIO(data), len(data), 183)

    def test_bad_elf(self):
        for data in (elf(4096), elf(24576), elf(machine=62), elf(kind=0),
                     elf(vaddr=4096), elf()[:-1], b"not ELF"):
            with self.subTest(data=data):
                with self.assertRaises(ValueError):
                    check_elf(io.BytesIO(data), len(data), 183)

    def test_archives(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "sample.aab"
            base = {"BundleConfig.pb": b"x", "base/manifest/AndroidManifest.xml": b"x",
                    "base/lib/arm64-v8a/libil2cpp.so": elf()}
            def write(entries):
                with zipfile.ZipFile(path, "w") as z:
                    for key, data in entries.items():
                        z.writestr(key, data)
            write(base)
            check_archive(path)
            for extra in ({"feature/lib/arm64-v8a/libplugin.so": elf(4096)},
                          {"base/lib/armeabi-v7a/libplugin.so": elf()},
                          {"base/lib/arm64-v8a/libil2cpp.so": b""}):
                write({**base, **extra})
                with self.assertRaises(ValueError):
                    check_archive(path)
            write({"BundleConfig.pb": b"x"})
            with self.assertRaises(ValueError):
                check_archive(path)

    def test_policy(self):
        with tempfile.TemporaryDirectory() as folder:
            jar = Path(folder) / "bundletool.jar"
            jar.touch()
            with patch("check_android_artifact.run_bundletool", side_effect=["", "36", "alignment: PAGE_ALIGNMENT_16K"]):
                check_bundle_policy(Path("sample.aab"), "java", jar)
            for target, config in (("35", "PAGE_ALIGNMENT_16K"), ("36", "PAGE_ALIGNMENT_4K"),
                                   ("invalid", "PAGE_ALIGNMENT_16K"), ("36", "unknown")):
                with patch("check_android_artifact.run_bundletool", side_effect=["", target, config]):
                    with self.assertRaises(ValueError):
                        check_bundle_policy(Path("sample.aab"), "java", jar)


if __name__ == "__main__":
    unittest.main()
