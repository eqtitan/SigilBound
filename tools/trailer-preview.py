"""Trailer clip previews (docs/sigilbound/store/TRAILER.md): for each clip folder of numbered JPEGs written by the
trailer tour (Client/ShotsMode.Trailer.cs), an animated WebP at 640 px and 15 fps (every other frame) and a contact
strip of 6 frames, so the clips can be reviewed without a video editor. Needs Pillow only.

Usage:  py tools/trailer-preview.py <out>/trailer/clips
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw


def preview(clip: Path) -> None:
    frames = sorted(clip.glob("*.jpg"))
    if not frames:
        return
    small = [Image.open(f).convert("RGB").resize((640, 360)) for f in frames[::2]]
    out = clip.parent / f"{clip.name}.webp"
    small[0].save(out, save_all=True, append_images=small[1:], duration=1000 // 15, loop=0, quality=70)
    picks = [small[round(i * (len(small) - 1) / 5)] for i in range(6)] if len(small) >= 6 else small
    strip = Image.new("RGB", (320 * len(picks), 180 + 18))
    d = ImageDraw.Draw(strip)
    d.text((4, 2), f"{clip.name}: {len(frames)} frames, {len(frames) / 30:.1f} s", fill=(255, 220, 0))
    for i, im in enumerate(picks):
        strip.paste(im.resize((320, 180)), (320 * i, 18))
    strip.save(clip.parent / f"{clip.name}-strip.jpg", quality=85)
    print(f"{clip.name}: {len(frames)} frames -> {out.name}")


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    root = Path(sys.argv[1])
    for clip in sorted(p for p in root.iterdir() if p.is_dir()):
        preview(clip)
    return 0


if __name__ == "__main__":
    sys.exit(main())
