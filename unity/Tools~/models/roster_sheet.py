"""Every hero's portrait card beside the current model, rarest first, 15 to a sheet (roster check, 2026-12-11).
    python roster_sheet.py RENDER_DIR OUT_DIR     RENDER_DIR holds HERO.png from
        node solid_check.mjs HERO --pose Idle_Loop:0.3 --size 480 --views front,q_fl,back --sheet RENDER_DIR/HERO.png
Pink in the renders is solid_check's see-through marker, not paint."""
import re, sys, os, glob, json, collections
from PIL import Image, ImageDraw, ImageChops
R, OUT = sys.argv[1], sys.argv[2]; U = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
src = open(U + "/Assets/Sigilbound/Core/GameData.cs", encoding="utf8").read()
rar = dict(re.findall(r'H\("(\w+)", "[^"]*", Rarity\.(\w+)', src)); rar.update(re.findall(r'Id = "(\w+)", Name = "[^"]*", Rarity = Rarity\.(\w+)', src))
have = [os.path.basename(p)[:-4] for p in glob.glob(R + "/*.png")]
order = ["Mythical", "Legendary", "Epic", "Rare", "Common", "?"]; L = sorted(have, key=lambda h: (order.index(rar.get(h, "?")), h))
json.dump([(h, rar.get(h, "?")) for h in L], open(OUT + "/list.json", "w")); print(collections.Counter(rar.get(h, "?") for h in have))
def crop(m):
    d = ImageChops.difference(m, Image.new("RGB", m.size, "white")).convert("L").point(lambda v: 255 if v > 30 else 0)
    return m.crop(d.getbbox() or (0, 0, *m.size))
for s in range(0, len(L), 15):
    o = Image.new("RGB", (2400, 1200), (235, 235, 235)); D = ImageDraw.Draw(o)
    for i, h in enumerate(L[s:s + 15]):
        x, y = i % 5 * 480, i // 5 * 400; c = f"{U}/Assets/Resources/Portraits/portrait_{h}.jpg"
        if os.path.exists(c): a = Image.open(c).convert("RGB"); a.thumbnail((225, 370)); o.paste(a, (x + 2, y + 26))
        m = Image.open(f"{R}/{h}.png").convert("RGB"); w = m.width // 3; hh = min(m.height, 480)
        q = crop(m.crop((w + 3, 3, 2 * w - 3, hh - 8))); f = min(245 / q.width, 370 / q.height)
        o.paste(q.resize((max(1, int(q.width * f)), max(1, int(q.height * f)))), (x + 230, y + 26))
        D.text((x + 4, y + 3), f"{h} [{rar.get(h, '?')}]", fill=(0, 0, 0), font_size=19)
    o.save(f"{OUT}/s{s // 15:02d}.png")
