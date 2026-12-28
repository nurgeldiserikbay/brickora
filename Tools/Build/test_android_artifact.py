"""Synthetic fixtures only: no Unity installation or Android SDK required."""
import io
import hashlib
import subprocess
import struct
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch
from check_android_artifact import check_archive, check_elf, check_bundle_policy, check_release_manifest, verify_upload_signature


def elf(alignment=16384, machine=183, kind=1, offset=0, vaddr=0):
    ident = b"\x7fELF\x02\x01\x01" + bytes(9)
    return (struct.pack("<16sHHIQQQIHHHHHH", ident, 3, machine, 1, 0, 64, 0, 0, 64, 56, 1, 0, 0, 0)
            + struct.pack("<IIQQQQQQ", kind, 5, offset, vaddr, vaddr, 120, 120, alignment))


def elf32(machine=40, phnum=1):
    ident = b"\x7fELF\x01\x01\x01" + bytes(9)
    return (struct.pack("<16sHHIIIIIHHHHHH", ident, 3, machine, 1, 0, 52, 0, 0, 52, 32, phnum, 0, 0, 0)
            + struct.pack("<IIIIIIII", 1, 0, 0, 0, 120, 120, 5, 4096))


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
                    "base/lib/arm64-v8a/libil2cpp.so": elf(), "base/lib/armeabi-v7a/libil2cpp.so": elf32()}
            def write(entries):
                with zipfile.ZipFile(path, "w") as z:
                    for key, data in entries.items():
                        z.writestr(key, data)
            write(base)
            check_archive(path)
            for extra in ({"feature/lib/arm64-v8a/libplugin.so": elf(4096)},
                          {"base/lib/armeabi-v7a/libplugin.so": elf()},
                          {"base/lib/armeabi-v7a/libplugin.so": elf32(machine=3)},
                          {"base/lib/armeabi-v7a/libplugin.so": elf32(phnum=0)},
                          {"base/lib/x86/libplugin.so": elf32(machine=3)},
                          {"base/lib/arm64-v8a/libil2cpp.so": b""}):
                write({**base, **extra})
                with self.assertRaises(ValueError):
                    check_archive(path)
            # Without its 32-bit half the bundle would miss 32-bit tablets.
            for missing in ("base/lib/armeabi-v7a/libil2cpp.so", "base/lib/arm64-v8a/libil2cpp.so"):
                write({key: data for key, data in base.items() if key != missing})
                with self.assertRaises(ValueError):
                    check_archive(path)
            write({"BundleConfig.pb": b"x"})
            with self.assertRaises(ValueError):
                check_archive(path)

    ADMOB = '<meta-data android:name="com.google.android.gms.ads.APPLICATION_ID" android:value="{}"/>'

    def manifest(self, target="36", app_id="com.thelightcome.brickora", attrs="", extra="",
                 admob="ca-app-pub-1234567890123456~1234567890"):
        ads = self.ADMOB.format(admob) if admob else ""
        return (f'<manifest xmlns:android="http://schemas.android.com/apk/res/android" package="{app_id}" '
                f'android:versionName="1.0.0" android:versionCode="1"><uses-sdk android:targetSdkVersion="{target}"/>'
                f'<application {attrs}>{ads}{extra}</application></manifest>')

    def test_policy(self):
        with tempfile.TemporaryDirectory() as folder:
            jar = Path(folder) / "bundletool.jar"
            jar.touch()
            with patch("check_android_artifact.run_bundletool", side_effect=["", self.manifest(), "alignment: PAGE_ALIGNMENT_16K"]):
                check_bundle_policy(Path("sample.aab"), "java", jar, version_name="1.0.0", version_code="1")
            for target, config in (("35", "PAGE_ALIGNMENT_16K"), ("36", "PAGE_ALIGNMENT_4K"),
                                   ("invalid", "PAGE_ALIGNMENT_16K"), ("36", "unknown")):
                with patch("check_android_artifact.run_bundletool", side_effect=["", self.manifest(target), config]):
                    with self.assertRaises(ValueError):
                        check_bundle_policy(Path("sample.aab"), "java", jar, version_name="1.0.0", version_code="1")

    def test_manifest_identity(self):
        self.assertEqual(check_release_manifest(self.manifest(), "1.0.0", "1"), "36")
        for manifest in (self.manifest(app_id="wrong.app"), self.manifest(attrs='android:debuggable="true"'),
                         self.manifest(attrs='android:testOnly="true"'),
                         self.manifest(admob=None), self.manifest(admob="ca-app-pub-3940256099942544~3347511713"),
                         self.manifest(extra='<meta-data android:name="com.google.android.gms.ads.APPLICATION_ID"/>'),
                         self.manifest().replace('versionCode="1"', 'versionCode="2"'), "invalid XML"):
            with self.assertRaises(ValueError):
                check_release_manifest(manifest, "1.0.0", "1")

    def test_real_jar_signature(self):
        # Ephemeral disposable test key, never a production credential.
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            store = root / "fixture.p12"
            cert = root / "fixture.der"
            jar = root / "sample.aab"
            def run(*args):
                subprocess.run(args, check=True, capture_output=True, timeout=60)
            run("keytool", "-genkeypair", "-alias", "fixture", "-keyalg", "RSA", "-keysize", "2048",
                "-validity", "2", "-dname", "CN=Test Fixture", "-storetype", "PKCS12",
                "-keystore", str(store), "-storepass", "fixture123", "-keypass", "fixture123")
            run("keytool", "-exportcert", "-alias", "fixture", "-keystore", str(store),
                "-storepass", "fixture123", "-file", str(cert))
            fingerprint = hashlib.sha256(cert.read_bytes()).hexdigest()
            with zipfile.ZipFile(jar, "w") as z:
                z.writestr("base/payload", b"test payload")
            with self.assertRaises(ValueError):
                verify_upload_signature(jar, "java", fingerprint)
            run("jarsigner", "-keystore", str(store), "-storepass", "fixture123", str(jar), "fixture")
            verify_upload_signature(jar, "java", fingerprint)
            with self.assertRaises(ValueError):
                verify_upload_signature(jar, "java", "00" * 32)
            tampered = root / "tampered.aab"
            with zipfile.ZipFile(jar) as source, zipfile.ZipFile(tampered, "w") as out:
                for entry in source.infolist():
                    out.writestr(entry, b"changed" if entry.filename == "base/payload" else source.read(entry))
            with self.assertRaises(ValueError):
                verify_upload_signature(tampered, "java", fingerprint)
            with zipfile.ZipFile(jar, "a") as z:
                z.writestr("base/unsigned", b"injected")
            with self.assertRaises(ValueError):
                verify_upload_signature(jar, "java", fingerprint)


if __name__ == "__main__":
    unittest.main()
