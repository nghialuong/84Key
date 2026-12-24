#!/usr/bin/env python3
"""Generate the Windows app icon from the macOS app icon artwork.

    python3 tools/gen_windows_icon.py

Writes platform/windows/app/Assets/app.ico (every size Windows asks for, from
16 px in the notification area to 256 px in Explorer) and app-256.png (used
inside the app's own windows). Requires Pillow.

The macOS artwork has transparent padding around the keycap, as macOS icons
do. Windows icons fill their square, so the padding is cropped first;
otherwise the icon looks small next to every other icon on the taskbar.
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "platform/macos/Resources/Assets.xcassets/AppIcon.appiconset/icon_512x512@2x.png"
OUT_DIR = ROOT / "platform/windows/app/Assets"
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]


def main() -> None:
    image = Image.open(SOURCE).convert("RGBA")
    box = image.getbbox()  # bounds of the non-transparent artwork
    art = image.crop(box)
    side = max(art.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(art, ((side - art.width) // 2, (side - art.height) // 2))

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    square.resize((256, 256), Image.LANCZOS).save(OUT_DIR / "app-256.png")
    square.save(OUT_DIR / "app.ico", sizes=[(s, s) for s in SIZES])
    print(f"wrote {OUT_DIR / 'app.ico'} and app-256.png (artwork {art.width}x{art.height} of {image.width})")


if __name__ == "__main__":
    main()
