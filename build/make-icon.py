#!/usr/bin/env python3
"""Erzeugt src/Protokollant.App/Assets/app.ico (Mehrfach-Icon, 16-256 px).

Motiv: Blatt mit Textzeilen, eine Zeile mit rotem Rahmen markiert (wie in den Protokollen).
Benötigt Pillow:  pip install pillow
Aufruf (aus dem Repo-Stamm):  python3 build/make-icon.py
"""
from pathlib import Path

from PIL import Image, ImageDraw

MASTER = 1024
SIZES = [16, 24, 32, 48, 64, 128, 256]
OUT = Path(__file__).resolve().parent.parent / "src" / "Protokollant.App" / "Assets" / "app.ico"

BLUE = (29, 78, 216, 255)
SHEET = (255, 255, 255, 255)
CLIP = (15, 23, 42, 255)
LINE = (148, 163, 184, 255)
RED = (220, 38, 38, 255)


def draw_master() -> Image.Image:
    img = Image.new("RGBA", (MASTER, MASTER), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    d.rounded_rectangle((32, 32, 992, 992), radius=210, fill=BLUE)          # Hintergrund
    d.rounded_rectangle((232, 170, 792, 860), radius=56, fill=SHEET)        # Blatt
    d.rounded_rectangle((372, 120, 652, 236), radius=40, fill=CLIP)         # Klemme

    for y, right in ((330, 690), (430, 720), (530, 640), (630, 700), (730, 560)):
        d.rounded_rectangle((312, y, right, y + 40), radius=20, fill=LINE)  # Textzeilen

    d.rounded_rectangle((288, 498, 740, 604), radius=28, outline=RED, width=24)  # roter Rahmen
    return img


def main() -> None:
    master = draw_master()
    frames = [master.resize((s, s), Image.LANCZOS) for s in SIZES]
    OUT.parent.mkdir(parents=True, exist_ok=True)
    frames[-1].save(OUT, format="ICO", sizes=[(s, s) for s in SIZES], append_images=frames[:-1])
    print(f"geschrieben: {OUT} ({OUT.stat().st_size} Bytes)")


if __name__ == "__main__":
    main()
