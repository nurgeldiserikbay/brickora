"""Export checked-in Brickora SVG masters with Inkscape (no external artwork)."""
from pathlib import Path
import argparse
import subprocess
import struct

ROOT = Path(__file__).resolve().parent.parent
JOBS = (
    ("Assets/Brickora/Branding/brickora-icon.svg", "brickora-store-512.png", 512, 512),
    ("Branding/brickora-adaptive-foreground.svg", "brickora-adaptive-foreground.png", 432, 432),
    ("Assets/Brickora/Branding/brickora-logo.svg", "brickora-logo-dark.png", 1600, 400),
    ("Branding/brickora-logo-light.svg", "brickora-logo-light.png", 1600, 400),
)

def verify(path, width, height):
    with path.open("rb") as stream:
        header = stream.read(24)
    if len(header) != 24 or header[:8] != b"\x89PNG\r\n\x1a\n" or header[12:16] != b"IHDR":
        raise ValueError(f"Invalid PNG header: {path}")
    if struct.unpack(">II", header[16:24]) != (width, height):
        raise ValueError(f"Unexpected dimensions: {path}")

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inkscape", default="inkscape")
    parser.add_argument("--output", type=Path, default=ROOT / "Builds" / "Branding")
    args = parser.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=True)
    for source, name, width, height in JOBS:
        target = out / name
        temporary = out / (name + ".tmp.png")
        try:
            subprocess.run([args.inkscape, str(ROOT / source), "--export-type=png",
                            f"--export-width={width}", f"--export-height={height}",
                            f"--export-filename={temporary}"], check=True)
            verify(temporary, width, height)
            temporary.replace(target)
            print(f"{target}: {width}x{height}")
        finally:
            temporary.unlink(missing_ok=True)

if __name__ == "__main__":
    main()
