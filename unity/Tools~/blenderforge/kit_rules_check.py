"""Kit item rules check (placeholder audit 2026-12-13): every kit hero's design resolves to the items its portrait shows.

The 119 kit heroes (the "kit" rows of the Build column in docs/sigilbound/art/GEAR_AUDIT.md) get their held items,
shields and carried accessories from keyword rules on the design text (kit_props.classify / offhand / shield_type,
kit_acc.route / back_kind). A rule added for one hero can silently change another (Wren's crook lost to the lantern rule,
Dunstan's horn read as head horns, Merrit's back shield fell through to a sack). This runs the rules without Blender (bpy
is stubbed: the routing is pure text) and compares every kit hero with kit_items_expected.json.

    python3 kit_rules_check.py            print the table and the differences
    python3 kit_rules_check.py --check    CI: exit 1 on any difference, a new unmapped item, or a kit hero with no entry
                                          (an unmapped item already in the table is a reviewed gap: abel's millstone, 2026-12-13)
    python3 kit_rules_check.py --write    rewrite kit_items_expected.json from the current rules (review the diff first)
"""
import sys, os, re, json, types

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
EXPECTED = os.path.join(HERE, "kit_items_expected.json")


class _Any:
    """Stands in for any bpy / mathutils object: every attribute, call, index and operator gives another _Any."""
    def __init__(self, *a, **k): pass
    def __getattr__(self, k): return _Any()
    def __call__(self, *a, **k): return _Any()
    def __getitem__(self, k): return _Any()
    def __iter__(self): return iter(())
    def __mul__(self, o): return _Any()
    __rmul__ = __add__ = __radd__ = __sub__ = __rsub__ = __matmul__ = __rmatmul__ = __truediv__ = __neg__ = __mul__
    def __float__(self): return 0.0


def _stub():
    for name in ("bpy", "bmesh", "mathutils", "mathutils.bvhtree"):
        m = types.ModuleType(name)
        m.__getattr__ = lambda k: _Any
        sys.modules[name] = m
    sys.modules["mathutils"].Vector = sys.modules["mathutils"].Matrix = sys.modules["mathutils"].Euler = _Any


def designs():
    out = {}
    for f in ("concepts", "new_heroes", "new_heroes_6", "creatures"):
        p = os.path.join(ROOT, "docs", "sigilbound", "concepts", f + ".json")
        if not os.path.exists(p): continue
        j = json.load(open(p, encoding="utf-8"))
        for c in (j if isinstance(j, list) else j.get("heroes", [])):
            if isinstance(c, dict) and c.get("id"): out.setdefault(c["id"], c)
    return out


def kit_heroes():
    """The heroes built by ubc.py from the keyword rules: GEAR_AUDIT.md's Build column says kit (image-to-3D heroes say i3d)."""
    ids = []
    for line in open(os.path.join(ROOT, "docs", "sigilbound", "art", "GEAR_AUDIT.md"), encoding="utf-8"):
        cells = [x.strip() for x in line.split("|")]
        if len(cells) > 5 and cells[4] == "kit": ids.append(cells[2])
    return sorted(set(ids))


def resolve(c):
    import kit_props as KP, kit_acc as KA
    typ, opts = KP.classify(c)
    off = KP.offhand(c)
    sh = KP.shield_type(c)
    return {
        "main": [typ, opts],
        "offhand": [off[0], off[1]] if off else None,
        "shield": [sh[0], sh[1]] if sh else None,
        "acc": [[it, kind] for it, kind in KA.route(c)],
    }


def main():
    _stub(); sys.path.insert(0, HERE)
    D = designs(); ids = kit_heroes()
    got = {}
    for hid in ids:
        if hid not in D: got[hid] = {"error": "no design"}; continue
        got[hid] = json.loads(json.dumps(resolve(D[hid]), sort_keys=True))
    if "--write" in sys.argv:
        json.dump(got, open(EXPECTED, "w", encoding="utf-8", newline="\n"), indent=1, sort_keys=True)
        print(f"wrote {EXPECTED} ({len(got)} kit heroes)"); return 0
    exp = json.load(open(EXPECTED, encoding="utf-8")) if os.path.exists(EXPECTED) else {}
    bad = []
    for hid in ids:
        g = got[hid]
        if "error" in g: bad.append(f"{hid}: {g['error']}"); continue
        e = exp.get(hid)
        known = {it for it, kind in (e or {}).get("acc", []) if kind == "unmapped"}   # a reviewed gap, listed in the PR that recorded it
        for it, kind in g["acc"]:
            if kind == "unmapped" and it not in known: bad.append(f"{hid}: kit item {it!r} matches no builder (name its item in kit_acc.back_kind / route, or reword it)")
        if e is None: bad.append(f"{hid}: no entry in kit_items_expected.json"); continue
        for k in ("main", "offhand", "shield", "acc"):
            if e.get(k) != g.get(k): bad.append(f"{hid}: {k} {json.dumps(e.get(k))} -> {json.dumps(g.get(k))}")
    for hid in sorted(set(exp) - set(ids)): bad.append(f"{hid}: in kit_items_expected.json but not a kit hero in GEAR_AUDIT.md")
    if "--check" not in sys.argv:
        for hid in ids:
            g = got[hid]
            print(f"{hid:12} main={g.get('main')} off={g.get('offhand')} shield={g.get('shield')}")
    for b in bad: print("KIT RULES:", b)
    print(f"kit rules: {len(ids)} kit heroes, {len(bad)} problem(s)")
    return 1 if bad and "--check" in sys.argv else 0


if __name__ == "__main__":
    sys.exit(main())
