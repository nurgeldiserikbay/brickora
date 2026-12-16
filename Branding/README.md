# Brickora brand masters

Supplementary SVG masters, outside Unity Assets until import settings are selected. The original icon and dark wordmark remain in Assets/Brickora/Branding.

- `brickora-adaptive-foreground.svg`: transparent foreground; pair with solid #203C48 background.
- `brickora-logo-light.svg`: wordmark for dark menus.

Export using Inkscape or another SVG renderer. Store icon: 512x512 opaque PNG, no baked corners. Adaptive foreground: 432x432 transparent PNG; test launcher masks. Wordmark: 1600x400 PNG. Review at 48 and 72 px. S3 owns launcher assignment, S1 owns UI placement. Raster exports and visual verification are pending.

## Repeatable export

Run `python Branding/export.py` with Inkscape on PATH, or supply `--inkscape /path/to/inkscape`. The default output directory is ignored by Git (Builds/Branding). The script checks PNG signatures and dimensions; visual and transparency checks remain manual.
