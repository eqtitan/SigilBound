"""Builds the review GIFs and contact sheets from action_review.py's frames (Pillow only; run with any Python 3).
  python action_gif.py REVIEW_DIR [hero title] [contact=Clip:frame,...]
Per clip: REVIEW_DIR/<clip>.gif (the four views side by side, labelled, at the clip's speed and at half speed) and
REVIEW_DIR/<clip>_sheet.png (every rendered frame, four views per row). The frame named in contact= is marked in red."""
import glob, json, os, sys
from PIL import Image, ImageDraw, ImageFont

D = sys.argv[1]
TITLE = sys.argv[2] if len(sys.argv) > 2 and "=" not in sys.argv[2] else ""
CONTACT = {}
for a in sys.argv[2:]:
    if a.startswith("contact="):
        for kv in a[8:].split(","):
            if ":" in kv: k, v = kv.split(":"); CONTACT[k] = int(v)
VIEWS = ["page_front", "page_back", "battle_front", "battle_back"]
LABEL = {"page_front": "hero page, front", "page_back": "hero page, back", "battle_front": "battle, front", "battle_back": "battle, back"}

def font(n):
    for f in ("C:/Windows/Fonts/segoeuib.ttf", "C:/Windows/Fonts/arialbd.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"):
        if os.path.exists(f): return ImageFont.truetype(f, n)
    return ImageFont.load_default()

for js in sorted(glob.glob(os.path.join(D, "*.json"))):
    meta = json.load(open(js)); clip = meta["clip"]; frames = meta["frames"]; step = meta.get("step", 2)
    cd = os.path.join(D, clip)
    first = Image.open(os.path.join(cd, f"{VIEWS[0]}_{frames[0]:03d}.png")); w, h = first.size
    bar = 30; f1, f2 = font(15), font(12)
    out = []
    for f in frames:
        im = Image.new("RGB", (w * 4, h + bar), (12, 12, 16)); d = ImageDraw.Draw(im)
        for i, v in enumerate(VIEWS):
            p = os.path.join(cd, f"{v}_{f:03d}.png")
            if os.path.exists(p): im.paste(Image.open(p).convert("RGB"), (i * w, bar))
            d.text((i * w + 6, bar + 4), LABEL[v], font=f2, fill=(235, 235, 235))
        hit = clip in CONTACT and abs(f - CONTACT[clip]) < step
        d.text((8, 6), f"PREVIEW (Blender)  {TITLE}  {clip}", font=f1, fill=(255, 214, 140))
        d.text((w * 4 - 150, 6), f"frame {f:02d}  {f / 30:0.2f}s" + ("  HIT" if hit else ""), font=f1, fill=(255, 80, 60) if hit else (230, 230, 230))
        out.append(im)
    dur = int(1000 * step / 30)
    out[0].save(os.path.join(D, f"{clip}.gif"), save_all=True, append_images=out[1:], duration=dur, loop=0)
    out[0].save(os.path.join(D, f"{clip}_half.gif"), save_all=True, append_images=out[1:], duration=dur * 2, loop=0)
    rows = out
    sheet = Image.new("RGB", (w * 4, (h + bar) * len(rows)))
    for r, im in enumerate(rows): sheet.paste(im, (0, r * (h + bar)))
    sheet.thumbnail((w * 4, 4000)); sheet.save(os.path.join(D, f"{clip}_sheet.png"))
    print("[gif]", clip, len(frames), "frames")
