// Per-biome battle floors (owner decision 2026-12-04 on the arena review of build 47433832882: "every biome gets its own
// detailed floor like the Forge's, fading softly into the ground, plus a minimum floor brightness at dusk and night").
//
// Before: every arena but the Sigil Forge stood on one flat colour, and the Forge's flagstones ended in a hard straight
// edge where the sharp 14 m patch (Client/Scenery GroundArena) met the 35 cm-a-texel field. Now each biome names a floor
// kind (Biome.Floor) and three colours; Client/SceneryPaint.Ground paints it texel by texel in world space, on the field
// and on the sharp patch alike.
//
// The soft edge: the floor fades out inside the patch, so where the patch meets the field both show the same plain
// ground and no edge can show. Stone kinds (flagstones, cobbles, planks, pebbles, crag slabs) lose whole stones toward the
// edge (each stone's own hash against the fade at its centre), the last ones weathered toward the soil, so the floor ends
// in a ragged, stone-shaped border; the joints there turn to soil, not mortar. Loose kinds (ash, mire) fade through noise.
//
// Plain floats (no UnityEngine), so Tests~ checks the rules and renders previews from this very code (`-- floors DIR`).
using System;

namespace Sigilbound.Core
{
    public enum FloorKind { None, Forge, Quay, Shingle, Crag, Ash, Mire, Basalt, Road, Barrow, Paving, Glass, Tide, Clay, Boardwalk, Shale, Nave }

    public struct FloorRgb
    {
        public float R, G, B;
        public FloorRgb(float r, float g, float b) { R = r; G = g; B = b; }
        public static FloorRgb operator *(FloorRgb a, float k) => new FloorRgb(a.R * k, a.G * k, a.B * k);
        public static FloorRgb operator *(FloorRgb a, FloorRgb b) => new FloorRgb(a.R * b.R, a.G * b.G, a.B * b.B);
        public static FloorRgb operator +(FloorRgb a, FloorRgb b) => new FloorRgb(a.R + b.R, a.G + b.G, a.B + b.B);
        public static FloorRgb Lerp(FloorRgb a, FloorRgb b, float t) => new FloorRgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        public static FloorRgb Hex(string hex)
        {
            int v = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new FloorRgb(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
        }
        public float Luma => 0.2126f * R + 0.7152f * G + 0.0722f * B;
    }

    public static class FloorPaint
    {
        // The sharp patch's half size (Client/Scenery.ArenaFloorHalf: 512 px over 14 m).
        public const float Half = 7f;
        // The fade: by the lane ellipse (5.4 x 5.0 m around z 0.6, the ring SceneryPaint wears), and by a square guard so
        // nothing of the floor reaches the patch's own edge. Stones go by the fade at their centre, so the guard for centres
        // sits a stone's half size inside the last texel guard (EdgeIn..EdgeOut), which blends any remainder to the soil.
        public const float FadeIn = 0.8f, FadeOut = 1.18f, SquareIn = 5.9f, SquareOut = 6.5f, EdgeIn = 6.55f, EdgeOut = 6.92f;
        // Embers in the forge joints and the ash cracks (albedo only: the glow comes from the bloom on the warm key).
        public static readonly FloorRgb Ember = new FloorRgb(0.86f, 0.36f, 0.12f);
        // The lit lane floor's least luminance (albedo x the stage light; SceneGen.LightOf sets LaneLift to reach it): L* 16 by
        // day, L* 27 at dusk and night. The lift is capped, so a black biome is not painted white.
        public const double MinLit = 0.0225, MinLitDark = 0.05, LiftMax = 2.4;

        // 0 inside the fighting area, 1 beyond the floor.
        public static float Fade(float x, float z)
        {
            float e = MathF.Sqrt((x / 5.4f) * (x / 5.4f) + ((z - 0.6f) / 5.0f) * ((z - 0.6f) / 5.0f)) + (Fbm(x * 0.45f, z * 0.45f, 401, 3) - 0.5f) * 0.2f;
            float sq = MathF.Max(MathF.Abs(x), MathF.Abs(z));
            return MathF.Max(Smooth(FadeIn, FadeOut, e), Smooth(SquareIn, SquareOut, sq));
        }

        // The floor at world (x, z) over the ground already painted there. a: the main tone (stone, cobble, pebble, slab,
        // ash, mud), b: the dark (joints, soot, gaps, puddles), c: the accent (planks, wet sand, snow, moss).
        public static FloorRgb Texel(FloorKind k, float x, float z, FloorRgb ground, FloorRgb a, FloorRgb b, FloorRgb c)
        {
            FloorRgb r;
            switch (k)
            {
                case FloorKind.Forge: r = Forge(x, z, ground, a, b); break;
                case FloorKind.Quay: r = Quay(x, z, ground, a, b, c); break;
                case FloorKind.Shingle: r = Shingle(x, z, ground, a, b, c); break;
                case FloorKind.Crag: r = Crag(x, z, ground, a, b, c); break;
                case FloorKind.Ash: r = Ash(x, z, ground, a, b, c); break;
                case FloorKind.Mire: r = Mire(x, z, ground, a, b, c); break;
                case FloorKind.Road: r = Road(x, z, ground, a, b, c); break;
                case FloorKind.Barrow: r = Barrow(x, z, ground, a, b, c); break;
                case FloorKind.Paving: r = Paving(x, z, ground, a, b, c); break;
                case FloorKind.Glass: r = Glass(x, z, ground, a, b, c); break;
                case FloorKind.Tide: r = Tide(x, z, ground, a, b, c); break;
                case FloorKind.Clay: r = Clay(x, z, ground, a, b, c); break;
                case FloorKind.Boardwalk: r = Boardwalk(x, z, ground, a, b, c); break;
                case FloorKind.Shale: r = Shale(x, z, ground, a, b, c); break;
                case FloorKind.Nave: r = Nave(x, z, ground, a, b, c); break;
                case FloorKind.Basalt: { var bs = Basalt(x, z, a, b, c); return Detail ? Detailed(k, x, z, bs, bs, a, b, c) : bs; }   // the whole field, no fade (Wide)
                default: return ground;
            }
            if (Detail) r = Detailed(k, x, z, r, ground, a, b, c);
            return FloorRgb.Lerp(r, ground, Smooth(EdgeIn, EdgeOut, MathF.Max(MathF.Abs(x), MathF.Abs(z))));
        }

        // ---------- stones: keep or drop a whole stone by the fade at its centre ----------
        // stone: the stone's own colour, joint: the joint colour, m: how much of this texel is joint, (cx, cz): the stone's
        // centre, h: the stone's hash (0-1).
        static FloorRgb Place(FloorRgb stone, FloorRgb joint, float m, float cx, float cz, float h, FloorRgb ground)
        {
            float fc = Fade(cx, cz), t = fc * 1.6f - 0.45f;
            if (h <= t) return ground;                                           // gone: the soil shows
            float wear = Smooth(0.1f, 0.7f, fc) * (1 - Smooth(0f, 0.3f, h - t)); // the last stones: sunk, soiled
            stone = FloorRgb.Lerp(stone, ground * 0.95f, wear * 0.6f);
            joint = FloorRgb.Lerp(joint, ground * 0.72f, Smooth(0.1f, 0.55f, fc));    // joints toward the edge are soil, not mortar
            return FloorRgb.Lerp(stone, joint, m);
        }

        // ---------- the Sigil Forge and The Last Pyre: running-bond flagstones with ember joints ----------
        // About 1.1 x 0.8 m, each row shifted and every stone a little skewed; dark mortar with a soft bevel (darker toward the
        // joint, a lit upper-left lip), a tone per stone, mottling, soot blotches, chips, and ember cracks along some joints.
        static FloorRgb Forge(float x, float z, FloorRgb ground, FloorRgb stone, FloorRgb dark)
        {
            const float SW = 1.1f, SH = 0.8f;
            float row = MathF.Floor(z / SH);
            float off = 0.5f * Repeat(row, 2) + 0.18f * (VNoise(row, 3.1f, 211) - 0.5f);
            float sx = x / SW + off;
            float col = MathF.Floor(sx);
            float u = sx - col, v = z / SH - row;
            float skew = (VNoise(col, row, 223) - 0.5f) * 0.12f;
            u = Clamp01(u + skew * (v - 0.5f));
            float edge = MathF.Min(MathF.Min(u, 1 - u) * SW, MathF.Min(v, 1 - v) * SH);
            float jitter = (Fbm(x * 6f, z * 6f, 229, 2) - 0.5f) * 0.02f;
            float mortar = 1 - Smooth(0.018f, 0.04f, edge + jitter);
            float bevel = Smooth(0.03f, 0.12f, edge);
            float tone = 0.82f + 0.32f * VNoise(col * 1.7f, row * 2.3f, 233);
            FloorRgb c = stone * tone;
            c = c * (0.9f + 0.18f * Fbm(x * 1.8f, z * 1.8f, 239, 3));
            c = c * (0.78f + 0.22f * bevel);
            float lip = Smooth(0.02f, 0.05f, edge) * (1 - Smooth(0.05f, 0.09f, edge)) * (u < 0.5f || v > 0.5f ? 1f : 0f);
            c = FloorRgb.Lerp(c, stone * 1.25f, lip * 0.35f);
            float soot = Smooth(0.55f, 0.8f, Fbm(x * 0.32f + 7.3f, z * 0.32f, 241, 3));
            c = FloorRgb.Lerp(c, dark * 0.7f, soot * 0.55f);
            if (Fbm(x * 9f, z * 9f, 251, 2) > 0.78f) c = c * 0.82f;
            float crack = Smooth(0.62f, 0.7f, VNoise(col * 0.6f + 11f, row * 0.9f, 257)) * (1 - Smooth(0.006f, 0.016f, edge));
            FloorRgb joint = FloorRgb.Lerp(dark * 0.45f, Ember, crack * 0.85f);
            return Place(c, joint, mortar, (col + 0.5f - off) * SW, (row + 0.5f) * SH, Hash((int)col, (int)row, 263), ground);
        }

        // ---------- Saltreach Harbor: a cobbled quay, a granite kerb and a plank deck on the water side ----------
        public const float KerbZ0 = 3.3f, KerbZ1 = 3.72f, PlankW = 0.24f, PlankL = 2.4f, KerbL = 0.9f;
        static FloorRgb Quay(float x, float z, FloorRgb ground, FloorRgb cobble, FloorRgb dark, FloorRgb wood)
        {
            if (z >= KerbZ1)
            {
                // planks across the deck: staggered lengths, dark gaps, grain along the board, nail pairs, silvered ends
                float row = MathF.Floor((z - KerbZ1) / PlankW), v = (z - KerbZ1) / PlankW - row;
                float off = Hash((int)row, 5, 271);
                float sx = x / PlankL + off, seg = MathF.Floor(sx), u = sx - seg;
                float gap = MathF.Min(MathF.Min(v, 1 - v) * PlankW, MathF.Min(u, 1 - u) * PlankL);
                float m = 1 - Smooth(0.007f, 0.016f, gap);
                float h = Hash((int)seg, (int)row, 273);
                float grain = Fbm(x * 0.7f + seg * 3.1f, z * 26f, 277, 3);
                FloorRgb c = wood * (0.8f + 0.3f * h) * (0.78f + 0.38f * grain);
                c = FloorRgb.Lerp(c, wood * 1.3f, Smooth(0.12f, 0.0f, MathF.Min(u, 1 - u) * PlankL) * 0.3f);   // the sun-silvered ends
                if (Fbm(x * 3f + row, z * 3f, 279, 2) > 0.74f) c = c * 0.8f;                              // knots and stains
                float nu = MathF.Min(u, 1 - u) * PlankL, nv = MathF.Abs(v - 0.5f) * PlankW;
                float nail = (1 - Smooth(0.008f, 0.014f, MathF.Sqrt((nu - 0.05f) * (nu - 0.05f) + (nv - 0.06f) * (nv - 0.06f))));
                c = FloorRgb.Lerp(c, dark * 0.6f, nail * 0.8f);
                c = c * (0.85f + 0.15f * Smooth(0f, 0.05f, MathF.Min(v, 1 - v) * PlankW));                // board edges a little worn
                return Place(c, dark * 0.35f, m, (seg + 0.5f - off) * PlankL, KerbZ1 + (row + 0.5f) * PlankW, h, ground);
            }
            if (z >= KerbZ0)
            {
                // the kerb: long granite blocks, speckled and lighter, with a darker sea-side lip
                float sx = x / KerbL + 0.37f, seg = MathF.Floor(sx), u = sx - seg, v = (z - KerbZ0) / (KerbZ1 - KerbZ0);
                float gap = MathF.Min(MathF.Min(u, 1 - u) * KerbL, MathF.Min(v, 1 - v) * (KerbZ1 - KerbZ0));
                float m = 1 - Smooth(0.01f, 0.025f, gap);
                float h = Hash((int)seg, 9, 281);
                FloorRgb c = cobble * (1.08f + 0.12f * h) * (0.9f + 0.2f * Fbm(x * 14f, z * 14f, 283, 2));
                c = c * (0.86f + 0.14f * Smooth(1f, 0.6f, v));
                return Place(c, dark * 0.5f, m, (seg + 0.5f - 0.37f) * KerbL, (KerbZ0 + KerbZ1) * 0.5f, h, ground);
            }
            {
                // cobbles: rounded setts, lighter on top, a tone and a cool/warm lean each, dark sandy joints with a little moss
                Cells(x, z, 0.3f, 287, 0.8f, out float f1, out float f2, out int ix, out int iz, out float px, out float pz);
                float edge = (f2 - f1) * 0.5f;
                float m = 1 - Smooth(0.011f, 0.028f, edge);
                float h = Hash(ix, iz, 289), h2 = Hash(ix, iz, 291);
                FloorRgb lean = FloorRgb.Lerp(new FloorRgb(1.04f, 1f, 0.94f), new FloorRgb(0.94f, 0.98f, 1.06f), h2);
                FloorRgb c = cobble * lean * (0.78f + 0.36f * h);
                c = c * (0.72f + 0.34f * Smooth(0f, 0.1f, edge));
                float lit = Clamp01(((px - x) + (z - pz)) / 0.3f + 0.5f);                                    // the upper-left side lit
                c = c * (0.92f + 0.14f * lit) * (0.92f + 0.16f * Fbm(x * 9f, z * 9f, 293, 2));
                FloorRgb joint = FloorRgb.Lerp(dark * 0.55f, dark * new FloorRgb(0.8f, 1.05f, 0.7f), Smooth(0.55f, 0.7f, Fbm(x * 0.8f, z * 0.8f, 295, 2)));
                return Place(c, joint, m, px, pz, h2, ground);
            }
        }

        // ---------- the Storm Coast: wet shingle with flat rock shelves ----------
        static FloorRgb Shingle(float x, float z, FloorRgb ground, FloorRgb pebble, FloorRgb dark, FloorRgb sand)
        {
            Cells(x, z, 1.9f, 301, 0.9f, out float g1, out float g2, out int sx, out int sz, out float spx, out float spz);
            float sh = Hash(sx, sz, 303), sedge = (g2 - g1) * 0.5f;
            if (sh > 0.8f && sedge > 0.03f)
            {
                // a rock shelf: dark wet stone, layered, a pale salt crust in its hollows
                float strata = 0.9f + 0.12f * MathF.Sin((x * 0.8f + z * 0.6f) * 7f + Fbm(x * 0.6f, z * 0.6f, 305, 3) * 5f);
                FloorRgb rc = FloorRgb.Lerp(dark * 1.5f, pebble * 0.85f, 0.6f) * strata * (0.85f + 0.25f * Fbm(x * 2.5f, z * 2.5f, 307, 3));
                rc = FloorRgb.Lerp(rc, sand * 1.15f, Smooth(0.66f, 0.76f, Fbm(x * 1.4f, z * 1.4f, 309, 3)) * 0.5f);
                rc = rc * (0.8f + 0.2f * Smooth(0.04f, 0.2f, sedge));
                return Place(rc, FloorRgb.Lerp(dark * 1.1f, sand * 0.7f, Fbm(x * 18f, z * 18f, 319, 2)), 1 - Smooth(0.04f, 0.11f, sedge + (Fbm(x * 3f, z * 3f, 321, 2) - 0.5f) * 0.06f), spx, spz, Hash(sx, sz, 311), ground);
            }
            // pebbles: round, a size and colour each (light grey, tan, dark slate), a wet highlight toward the key, wet grit between
            Cells(x, z, 0.3f, 313, 0.9f, out float f1, out float f2, out int ix, out int iz, out float px, out float pz);
            float h = Hash(ix, iz, 315), h2 = Hash(ix, iz, 317);
            float r = 0.3f * (0.34f + 0.14f * h);
            float inside = 1 - Smooth(r - 0.012f, r + 0.004f, f1);
            FloorRgb col = h2 < 0.55f ? pebble * (0.85f + 0.3f * h) : h2 < 0.8f ? sand * (0.9f + 0.2f * h) : dark * (1.4f + 0.4f * h);
            float dome = Clamp01(1 - (f1 / r) * (f1 / r));
            FloorRgb c = col * (0.66f + 0.42f * MathF.Sqrt(dome));
            float hx = x - (px - 0.3f * r), hz = z - (pz + 0.3f * r);
            c = c + new FloorRgb(0.18f, 0.19f, 0.2f) * Smooth(0.4f * r, 0.08f * r, MathF.Sqrt(hx * hx + hz * hz)) * pebble.Luma;   // the wet glint
            FloorRgb grit = FloorRgb.Lerp(dark * 1.1f, sand * 0.7f, Fbm(x * 18f, z * 18f, 319, 2));
            return Place(c, grit, 1 - inside, px, pz, h2, ground);
        }

        // ---------- Stormcrown Heights: crag slabs with cracks, strata, lichen and snow in the crevices ----------
        static FloorRgb Crag(float x, float z, FloorRgb ground, FloorRgb slab, FloorRgb dark, FloorRgb snow)
        {
            Cells(x, z, 1.25f, 331, 0.85f, out float f1, out float f2, out int ix, out int iz, out float px, out float pz);
            float edge = (f2 - f1) * 0.5f + (Fbm(x * 5f, z * 5f, 333, 2) - 0.5f) * 0.03f;
            float h = Hash(ix, iz, 335), h2 = Hash(ix, iz, 337);
            float crack = 1 - Smooth(0.018f, 0.045f, edge);
            float ang = h2 * 3.14159f, s = x * MathF.Cos(ang) + z * MathF.Sin(ang);
            FloorRgb c = slab * (0.8f + 0.3f * h) * (0.96f + 0.05f * MathF.Sin(s * 9f + Fbm(x * 0.8f, z * 0.8f, 339, 3) * 4f));
            c = c * (0.9f + 0.18f * Fbm(x * 3f, z * 3f, 341, 3)) * (0.78f + 0.22f * Smooth(0.03f, 0.16f, edge));
            c = FloorRgb.Lerp(c, slab * new FloorRgb(0.82f, 0.92f, 0.58f), Smooth(0.68f, 0.74f, Fbm(x * 1.6f + ix, z * 1.6f, 343, 3)) * 0.7f);   // lichen
            float drift = Smooth(0.55f, 0.66f, Fbm(x * 0.9f, z * 0.9f, 345, 3));
            float inCrevice = Smooth(0.09f, 0.04f, edge) * drift;
            float patch = Smooth(0.64f, 0.7f, Fbm(x * 0.35f + 4f, z * 0.35f, 347, 4));
            FloorRgb sn = snow * (0.92f + 0.08f * Fbm(x * 6f, z * 6f, 349, 2));
            c = FloorRgb.Lerp(c, sn, MathF.Max(inCrevice, patch) * 0.9f);
            FloorRgb joint = FloorRgb.Lerp(dark * 0.55f, sn * 0.9f, drift * 0.6f);
            return Place(c, joint, crack, px, pz, h2, ground);
        }

        // ---------- the Ember Groves: light ash over a crust split by ember cracks, charcoal chunks ----------
        static FloorRgb Ash(float x, float z, FloorRgb ground, FloorRgb ash, FloorRgb dark, FloorRgb warm)
        {
            FloorRgb c = ash * (0.86f + 0.22f * Fbm(x * 0.5f, z * 0.5f, 361, 4)) * (0.93f + 0.12f * Fbm(x * 4f, z * 4f, 363, 2));
            c = FloorRgb.Lerp(c, warm, Smooth(0.6f, 0.75f, Fbm(x * 0.3f + 2f, z * 0.3f, 365, 3)) * 0.35f);       // warm drifts
            Cells(x, z, 1.5f, 367, 0.9f, out float f1, out float f2, out _, out _, out _, out _);
            float edge = (f2 - f1) * 0.5f + (Fbm(x * 4f, z * 4f, 369, 2) - 0.5f) * 0.03f;
            float crack = 1 - Smooth(0.008f, 0.026f, edge), soot = 1 - Smooth(0.02f, 0.09f, edge);
            c = FloorRgb.Lerp(c, dark * 0.9f, soot * 0.45f);
            float hot = Smooth(0.47f, 0.55f, Fbm(x * 0.3f + 5f, z * 0.3f, 371, 3));
            c = FloorRgb.Lerp(c, FloorRgb.Lerp(dark * 0.5f, Ember, hot), crack);
            if (Hash((int)MathF.Floor(x * 14f), (int)MathF.Floor(z * 14f), 373) > 0.996f) c = Ember;          // ember specks
            float cov = 1 - Smooth(0.25f, 0.8f, Fade(x, z) + (Fbm(x * 1.3f, z * 1.3f, 331, 3) - 0.5f) * 0.45f);
            FloorRgb r = FloorRgb.Lerp(ground, c, cov);
            // charcoal chunks, also scattered past the ash
            Cells(x, z, 0.3f, 375, 0.9f, out float k1, out _, out int ix, out int iz, out float px, out float pz);
            float h = Hash(ix, iz, 377), kr = 0.06f + 0.05f * Hash(ix, iz, 379);
            if (h > 0.88f && k1 < kr && h > Fade(px, pz) * 0.6f + 0.6f)
                r = FloorRgb.Lerp(dark * 0.75f, ash * 0.7f, Smooth(kr * 0.6f, kr, k1) * 0.6f);
            return r;
        }

        // ---------- the Black Fens: lit wet mud with moss mats, dark puddles with a bright rim, roots ----------
        static FloorRgb Mire(float x, float z, FloorRgb ground, FloorRgb mud, FloorRgb dark, FloorRgb moss)
        {
            FloorRgb c = mud * (0.82f + 0.28f * Fbm(x * 0.4f, z * 0.4f, 381, 4)) * (0.9f + 0.18f * Fbm(x * 3.5f, z * 3.5f, 383, 2));
            float mm = Smooth(0.5f, 0.62f, Fbm(x * 0.55f + 3f, z * 0.55f, 385, 4));
            FloorRgb ms = moss * (0.78f + 0.36f * Fbm(x * 9f, z * 9f, 387, 2));
            c = FloorRgb.Lerp(c, ms, mm);
            float roots = Smooth(0.55f, 0.62f, Fbm(x * 0.3f, z * 0.3f + 7f, 389, 2)) * (1 - Smooth(0.006f, 0.02f, MathF.Abs(Fbm(x * 0.9f, z * 0.9f, 391, 3) - 0.5f)));
            c = FloorRgb.Lerp(c, dark * 1.4f, roots * 0.85f);
            float pv = Fbm(x * 0.32f, z * 0.32f + 9f, 393, 4);
            float pool = Smooth(0.34f, 0.3f, pv), rim = MathF.Exp(-((pv - 0.345f) / 0.012f) * ((pv - 0.345f) / 0.012f));
            FloorRgb water = FloorRgb.Lerp(dark, new FloorRgb(0.42f, 0.46f, 0.44f) * mud.Luma * 1.4f, 0.25f + 0.2f * Fbm(x * 1.2f, z * 0.4f, 395, 2));
            c = FloorRgb.Lerp(c, water, pool);
            c = c + new FloorRgb(0.08f, 0.09f, 0.08f) * rim * (1 - pool);
            float cov = 1 - Smooth(0.25f, 0.8f, Fade(x, z) + (Fbm(x * 1.3f, z * 1.3f, 397, 3) - 0.5f) * 0.45f);
            return FloorRgb.Lerp(ground, c, cov);
        }

        // ---------- batch 2 (PLAN: the plain campaign biomes; agents' call under the owner's final-say rule) ----------
        // Coverage kinds (Road, Barrow, Glass) fade into the ground like the ash and the mire; Paving drops whole slabs (Place).
        public static bool Coverage(FloorKind k) => k == FloorKind.Ash || k == FloorKind.Mire || k == FloorKind.Road || k == FloorKind.Barrow || k == FloorKind.Glass || k == FloorKind.Tide || k == FloorKind.Clay || k == FloorKind.Boardwalk;
        static float Cover(float x, float z, uint seed) => 1 - Smooth(0.25f, 0.8f, Fade(x, z) + (Fbm(x * 1.3f, z * 1.3f, seed, 3) - 0.5f) * 0.45f);

        // ---------- Thornwick Road (dusk forest): a packed-earth road across the arena with two wagon ruts ----------
        // The road runs along x through the middle of the lane (both teams stand on it), wobbling a little; the ruts hold
        // water in places, a grassy hump runs between them, and fallen leaves gather on the shoulders. ("Follow the wagon
        // tracks", chapter 1's story line.)
        public const float RoadZ = 0.6f, RoadHalf = 3.0f, RutGauge = 0.78f;
        static FloorRgb Road(float x, float z, FloorRgb ground, FloorRgb earth, FloorRgb dark, FloorRgb leaf)
        {
            float zc = RoadZ + 0.45f * MathF.Sin(x * 0.11f + 1.3f) + (Fbm(x * 0.15f, 3f, 601, 2) - 0.5f) * 0.6f;
            float d = z - zc, ad = MathF.Abs(d);
            FloorRgb c = earth * (0.84f + 0.26f * Fbm(x * 0.45f, z * 0.45f, 603, 4)) * (0.92f + 0.14f * Fbm(x * 5f, z * 5f, 605, 2));
            c = FloorRgb.Lerp(c, earth * 1.08f, Smooth(2.6f, 0.4f, ad) * 0.35f);                                    // trodden harder in the middle
            float wob = (Fbm(x * 0.5f, z * 0.9f, 607, 3) - 0.5f) * 0.3f;
            float rw = 0.15f * (0.7f + 0.6f * Fbm(x * 0.6f, z * 0.3f, 627, 2));                                   // the ruts widen and narrow
            float rd = MathF.Abs(ad - RutGauge + wob);
            float rut = MathF.Exp(-(rd / rw) * (rd / rw)), lip = MathF.Exp(-((rd - rw * 1.5f) / 0.06f) * ((rd - rw * 1.5f) / 0.06f));
            c = FloorRgb.Lerp(c, dark * 1.6f, rut * 0.5f);                                                         // the ruts, pressed and damp
            c = c * (1 + 0.1f * lip);                                                                             // the pushed-up lips
            // separate irregular puddles sitting in the ruts: round-ish blobs of a finer noise, gated by nearness to a rut (reviewer:
            // long joined slots with an outline read as stencil cut-outs)
            float blob = Fbm(x * 0.9f, z * 1.4f + 4f, 609, 3) + (Fbm(x * 3f, z * 3f, 611, 2) - 0.5f) * 0.12f;
            float pud = MathF.Exp(-(rd / (rw * 2.6f)) * (rd / (rw * 2.6f))) * Smooth(0.56f, 0.66f, blob);
            float wet = pud;                         // water standing in the ruts: sky-grey, not black
            FloorRgb water = FloorRgb.Lerp(dark * 1.3f, new FloorRgb(0.18f, 0.17f, 0.16f), 0.55f + 0.25f * Fbm(x * 1.5f, z * 0.5f, 629, 2));   // muddy, brown-grey (a sky-blue tint read as a glitch stripe, reviewer)
            c = FloorRgb.Lerp(c, dark * 1.2f, Smooth(0.05f, 0.3f, wet) * 0.45f);                                       // wet mud fading in, no hard rim
            c = FloorRgb.Lerp(c, water, Smooth(0.3f, 0.75f, wet) * 0.9f);
            c = c + new FloorRgb(0.07f, 0.08f, 0.1f) * Smooth(0.55f, 0.9f, wet) * Smooth(0.45f, 0.6f, Fbm(x * 2f, z * 0.6f, 613, 2));   // a little sky in the water
            float hump = Smooth(0.42f, 0.12f, ad) * Smooth(0.45f, 0.62f, Fbm(x * 0.7f, z * 0.7f, 611, 3));        // grass between the ruts
            c = FloorRgb.Lerp(c, ground * (0.95f + 0.2f * Fbm(x * 9f, z * 9f, 613, 2)), hump * 0.8f);
            float m = Bits(x, z, 0.12f, 615, 0.3f, 0.2f, out float t);                                             // grit and small stones
            c = FloorRgb.Lerp(c, earth * (0.7f + 0.6f * t), m * 0.8f);
            float shoulder = Smooth(RoadHalf - 1.4f, RoadHalf, ad);
            c = FloorRgb.Lerp(c, leaf * (0.75f + 0.4f * Fbm(x * 3f, z * 3f, 617, 2)), shoulder * Smooth(0.5f, 0.65f, Fbm(x * 0.8f, z * 0.8f, 619, 3)) * 0.7f);
            // a road, not a clearing: it runs out along x to the square guard instead of ending in the lane's ellipse
            // build 47508590953: tight fades read as a dark mat with straight edges; the verges now break up over 2 m and the
            // road thins out toward the patch ends in ragged tongues
            float cov = (1 - Smooth(RoadHalf - 0.9f, RoadHalf + 1.3f, ad + (Fbm(x * 0.8f, z * 0.8f, 621, 4) - 0.5f) * 2.2f))
                      * (1 - Smooth(SquareIn - 3.2f, SquareIn + 0.3f, MathF.Abs(x) + (Fbm(x * 0.6f, z * 0.6f, 623, 4) - 0.5f) * 3.0f));
            return FloorRgb.Lerp(ground, c, cov);
        }

        // ---------- Wraithmoor Barrows: trodden turf with sunken, lichened grave slabs and frost in the hollows ----------
        static FloorRgb Barrow(float x, float z, FloorRgb ground, FloorRgb slab, FloorRgb dark, FloorRgb turf)
        {
            FloorRgb c = turf * (0.82f + 0.3f * Fbm(x * 0.5f, z * 0.5f, 631, 4)) * (0.9f + 0.18f * Fbm(x * 7f, z * 7f, 633, 2));
            float bare = Smooth(0.55f, 0.68f, Fbm(x * 0.4f + 2f, z * 0.4f, 635, 4));                                // worn to earth
            c = FloorRgb.Lerp(c, dark * 2.4f * (0.85f + 0.3f * Fbm(x * 4f, z * 4f, 637, 2)), bare * 0.6f);
            float cov = Cover(x, z, 639);
            FloorRgb under = FloorRgb.Lerp(ground, c, cov);
            // grave slabs: a rotated rectangle in some cells of a 1.7 m grid, cracked, lichened, sunk with a dark soil seam
            Cells(x, z, 1.7f, 641, 0.6f, out _, out _, out int ix, out int iz, out float px, out float pz);
            float h = Hash(ix, iz, 643);
            if (h > 0.3f || Cover(px, pz, 639) < 0.45f) return under;                                             // slabs only on the trodden ground
            float ang = (Hash(ix, iz, 645) - 0.5f) * 0.7f, ca = MathF.Cos(ang), sa = MathF.Sin(ang);
            float ex = x - px, ez = z - pz, u = ex * ca + ez * sa, v = -ex * sa + ez * ca;
            float hw = 0.5f + 0.2f * Hash(ix, iz, 647), hh = 0.3f + 0.1f * Hash(ix, iz, 649);
            float sd = MathF.Max(MathF.Abs(u) - hw, MathF.Abs(v) - hh) + (Fbm(x * 6f, z * 6f, 651, 2) - 0.5f) * 0.03f;
            if (sd > 0.06f) return under;
            float tone = 0.8f + 0.3f * Hash(ix, iz, 653);
            FloorRgb s = slab * tone * (0.88f + 0.2f * Fbm(x * 3f, z * 3f, 655, 3)) * (0.8f + 0.2f * Smooth(0f, -0.06f, sd));
            s = FloorRgb.Lerp(s, slab * new FloorRgb(0.78f, 0.9f, 0.62f), Smooth(0.6f, 0.7f, Fbm(x * 2f + ix, z * 2f, 657, 3)) * 0.65f);   // lichen
            s = FloorRgb.Lerp(s, dark * 0.6f, Crackle(x, z, 659, 1.8f, 0.01f) * 0.7f);
            s = s * (0.72f + 0.28f * Smooth(-0.01f, -0.09f, sd));                                                    // darker toward the edge: sunk in
            float lipBand = Smooth(-0.07f, -0.02f, sd) * (1 - Smooth(-0.02f, 0f, sd));                                   // a lit edge where the slab meets the soil
            bool far = z > pz;                                                                                        // away from the camera
            s = far ? FloorRgb.Lerp(s, slab * 1.3f, lipBand * 0.5f) : s * (1 - 0.4f * lipBand);                       // lit far wall, shadowed near gap (a lit near edge read as a card on the ground)
            s = FloorRgb.Lerp(s, new FloorRgb(0.62f, 0.68f, 0.76f), Smooth(-0.06f, -0.01f, sd) * Smooth(0.62f, 0.74f, Fbm(x * 3f, z * 3f, 663, 2)) * 0.45f);   // patches of frost rime on the edges (a full rim read as a white frame)
            float seam = Smooth(-0.015f, 0.02f, sd);
            if (sd > 0.02f) return FloorRgb.Lerp(FloorRgb.Lerp(dark * 1.6f, under, 0.4f), under, Smooth(0.02f, 0.07f, sd));   // the sunk seam: soil, soft
            return Place(s, dark * 1.4f, seam * 0.8f, px, pz, Hash(ix, iz, 661), under);
        }

        // ---------- Bellspire Ruins: cracked sandstone flags, grass in the joints, missing slabs, a worn gold-inlay circle ----------
        public const float InlayR0 = 2.15f, InlayR1 = 2.45f;
        static FloorRgb Paving(float x, float z, FloorRgb ground, FloorRgb stone, FloorRgb dark, FloorRgb gold)
        {
            float r = MathF.Sqrt(x * x + (z - 0.6f) * (z - 0.6f));
            if (r > InlayR0 && r < InlayR1)
            {
                // the inlay: a ring of curved gold-stone segments, worn and with pieces missing
                float a = MathF.Atan2(z - 0.6f, x) / (2 * MathF.PI) * 30f, seg = MathF.Floor(a), u = a - seg;
                float h = Hash((int)seg, 3, 671);
                float gap = MathF.Min(MathF.Min(u, 1 - u) * (2 * MathF.PI * r / 30f), MathF.Min(r - InlayR0, InlayR1 - r));
                float m = 1 - Smooth(0.012f, 0.03f, gap);
                if (h < 0.35f) return FloorRgb.Lerp(dark * 0.9f, ground * 0.9f, Smooth(0.4f, 0.6f, Fbm(x * 4f, z * 4f, 673, 2)));   // a lost piece: soil
                FloorRgb g = gold * new FloorRgb(1.05f, 0.92f, 0.62f) * (0.72f + 0.28f * h) * (0.8f + 0.28f * Fbm(x * 6f, z * 6f, 675, 2));   // ochre-gold (reviewer: it read dark brown)   // worn, dull gold: brighter read as a targeting ring (reviewer)
                g = FloorRgb.Lerp(g, stone * 0.85f, Smooth(0.42f, 0.62f, Fbm(x * 1.5f, z * 1.5f, 677, 3)) * 0.85f);   // worn through to stone in long stretches
                g = FloorRgb.Lerp(g, dark * 0.6f, Crackle(x, z, 697, 3f, 0.01f) * 0.7f);
                return FloorRgb.Lerp(g, dark * 0.5f, m);
            }
            const float S = 1.2f;
            float row = MathF.Floor(z / S), off = 0.5f * Repeat(row, 2);
            float sx = x / S + off, col = MathF.Floor(sx), uu = sx - col, vv = z / S - row;
            bool half = Hash((int)col, (int)row, 679) < 0.3f;                                                      // some flags split in two
            if (half) { uu = uu < 0.5f ? uu * 2 : (uu - 0.5f) * 2; }
            float w = half ? S * 0.5f : S;
            float edge = MathF.Min(MathF.Min(uu, 1 - uu) * w, MathF.Min(vv, 1 - vv) * S) + (Fbm(x * 5f, z * 5f, 681, 2) - 0.5f) * 0.03f;
            float mortar = 1 - Smooth(0.02f, 0.045f, edge);
            float hs = Hash((int)(col * 2 + (half && sx - col >= 0.5f ? 1 : 0)), (int)row, 683);
            float cxw = (col + 0.5f - off) * S, czw = (row + 0.5f) * S;
            FloorRgb under = ground * (0.9f + 0.2f * Fbm(x * 8f, z * 8f, 685, 2));
            if (hs < 0.07f && r > InlayR1 + 0.6f && Fade(cxw, czw) < 0.4f) return FloorRgb.Lerp(under, dark * 1.2f, Smooth(0.08f, 0f, edge) * 0.6f);   // a missing flag
            FloorRgb c = stone * (0.82f + 0.3f * hs) * (0.9f + 0.18f * Fbm(x * 2f, z * 2f, 687, 3)) * (0.8f + 0.2f * Smooth(0.03f, 0.14f, edge));
            c = FloorRgb.Lerp(c, stone * 1.2f, Smooth(0.6f, 0.75f, Fbm(x * 0.4f, z * 0.4f, 689, 3)) * 0.3f);          // sun-bleached
            c = FloorRgb.Lerp(c, dark * 0.5f, Crackle(x, z, 691, 1.3f, 0.011f) * 0.75f);
            FloorRgb joint = FloorRgb.Lerp(dark * 0.6f, FloorRgb.Lerp(dark, ground * new FloorRgb(0.7f, 1.08f, 0.55f), 0.75f), Smooth(0.42f, 0.55f, Fbm(x * 1.2f, z * 1.2f, 693, 3)));   // muted moss in the joints (bright read as emissive)
            return Place(c, joint, mortar, cxw, czw, hs, ground);
        }

        // ---------- the Glass Desert: rippled sand with fused glass plates and shards ----------
        static FloorRgb Glass(float x, float z, FloorRgb ground, FloorRgb sand, FloorRgb dark, FloorRgb glass)
        {
            FloorRgb c = sand * (0.88f + 0.18f * Fbm(x * 0.4f, z * 0.4f, 701, 4));
            c = c * (1 + 0.07f * MathF.Sin((x * 0.3f + z) * 6.5f + Fbm(x * 0.5f, z * 0.5f, 703, 3) * 6f));         // wind ripples
            Cells(x, z, 1.8f, 705, 0.85f, out float f1, out float f2, out int ix, out int iz, out float px, out float pz);
            float h = Hash(ix, iz, 707), edge = (f2 - f1) * 0.5f + (Fbm(x * 3f, z * 3f, 711, 2) - 0.5f) * 0.08f;
            float inset = 0.16f + 0.14f * Hash(ix, iz, 709);
            if (h > 0.7f && edge > inset - 0.12f)
            {
                // a fused sheet: the cell's shape inset, sand seen through a pale green-blue, crazed, a soft sheen across
                float a = Smooth(inset - 0.12f, inset, edge);
                float ang = Hash(ix, iz, 719) * 3.14159f, along = (x - px) * MathF.Cos(ang) + (z - pz) * MathF.Sin(ang);
                float rimLit = Smooth(inset + 0.14f, inset - 0.02f, edge);                                                  // near the sheet's edge
                FloorRgb g = FloorRgb.Lerp(FloorRgb.Lerp(dark * 1.05f, glass * 0.55f, 0.4f), new FloorRgb(0.92f, 0.86f, 0.74f) * glass.Luma * 1.6f, rimLit * 0.85f) * (0.9f + 0.16f * Fbm(x * 4f, z * 4f, 713, 2));   // warm pale rim (mint read as slime)   // smoky centre, bright rim (reviewer: matte mint stones)   // build 47508590953: the 38% mix read as grey flagstones in the game light
                g = g * (1 + 0.4f * Smooth(0.45f, 0f, MathF.Abs(along - 0.1f)));                                        // the sheen
                g = FloorRgb.Lerp(g, glass * 1.7f, Crackle(x, z, 715, 3.2f, 0.007f) * 0.7f);                             // crazed: bright fracture lines catch the light
                g = FloorRgb.Lerp(dark * 1.1f, g, Smooth(inset - 0.12f, inset - 0.05f, edge));                            // the fused rim
                c = FloorRgb.Lerp(c, g, a + (1 - a) * Smooth(inset - 0.12f, inset - 0.09f, edge));
            }
            return FloorRgb.Lerp(ground, c, Cover(x, z, 717));
        }

        // ---------- batch 3: the last plain campaign arenas ----------
        // The Drowned Mill (teal shore): wet, packed tidal sand with ripple marks, shallow pools that hold the sky, shell drift.
        static FloorRgb Tide(float x, float z, FloorRgb ground, FloorRgb sand, FloorRgb dark, FloorRgb pool)
        {
            FloorRgb c = sand * (0.86f + 0.2f * Fbm(x * 0.45f, z * 0.45f, 801, 4)) * (0.94f + 0.1f * Fbm(x * 5f, z * 5f, 803, 2));
            c = c * (1 + 0.09f * MathF.Sin((z * 0.9f + x * 0.25f) * 7.5f + Fbm(x * 0.4f, z * 0.4f, 805, 3) * 5f));      // ripple marks
            float pv = Fbm(x * 0.3f, z * 0.3f + 6f, 807, 4);
            float p = Smooth(0.31f, 0.28f, pv), rim = MathF.Exp(-((pv - 0.32f) / 0.012f) * ((pv - 0.32f) / 0.012f));   // a few small pools
            FloorRgb water = FloorRgb.Lerp(FloorRgb.Lerp(sand * 0.6f, pool, 0.55f), pool * 1.15f, 0.3f + 0.4f * Fbm(x * 0.9f, z * 0.3f, 809, 2));   // the sand seen through
            c = FloorRgb.Lerp(c, water, p * 0.85f);
            c = FloorRgb.Lerp(c, dark * 1.6f, rim * (1 - p) * 0.5f);                                               // a wet dark rim
            return FloorRgb.Lerp(ground, c, Cover(x, z, 811));
        }
        // Ashgrave Pass (red badlands): dry red clay split into polygons, curled edges lighter, grit in the cracks.
        static FloorRgb Clay(float x, float z, FloorRgb ground, FloorRgb clay, FloorRgb dark, FloorRgb bone)
        {
            Cells(x, z, 0.9f, 821, 0.85f, out float f1, out float f2, out int ix, out int iz, out _, out _);
            float edge = (f2 - f1) * 0.5f + (Fbm(x * 5f, z * 5f, 823, 2) - 0.5f) * 0.03f;
            FloorRgb c = clay * (0.82f + 0.3f * Hash(ix, iz, 825)) * (0.9f + 0.16f * Fbm(x * 2f, z * 2f, 827, 3));
            c = FloorRgb.Lerp(c, clay * 1.25f, Smooth(0.07f, 0.02f, edge) * 0.4f);                                   // curled, sun-bleached edges
            c = FloorRgb.Lerp(c, dark, 1 - Smooth(0.012f, 0.03f, edge));                                             // the cracks
            c = FloorRgb.Lerp(c, bone * 0.9f, Smooth(0.62f, 0.72f, Fbm(x * 0.5f, z * 0.5f, 829, 3)) * 0.25f);         // pale dust drifts
            return FloorRgb.Lerp(ground, c, Cover(x, z, 831));
        }
        // Saltmarsh Reaches (green marsh): a plank boardwalk across the lane over black mud, gaps between the boards, mud
        // splashed up its edges.
        public const float WalkHalf = 3.3f;
        static FloorRgb Boardwalk(float x, float z, FloorRgb ground, FloorRgb wood, FloorRgb dark, FloorRgb mud)
        {
            FloorRgb m = mud * (0.8f + 0.3f * Fbm(x * 0.5f, z * 0.5f, 841, 4));
            float pv = Fbm(x * 0.4f, z * 0.4f + 3f, 843, 3);
            m = FloorRgb.Lerp(m, dark * 1.2f + new FloorRgb(0.03f, 0.05f, 0.05f), Smooth(0.42f, 0.38f, pv) * 0.8f);   // standing water
            float zc = 0.6f + (Fbm(x * 0.12f, 1f, 845, 2) - 0.5f) * 0.6f, ad = MathF.Abs(z - zc);
            FloorRgb r = m;
            if (ad < WalkHalf)
            {
                const float PW = 0.32f;                                                                                 // boards across x, laid along z
                float u = x / PW, col = MathF.Floor(u), fu = u - col;
                float h = Hash((int)col, 3, 847);
                float gap = MathF.Min(fu, 1 - fu) * PW;
                FloorRgb b = wood * (0.78f + 0.32f * h) * (0.8f + 0.35f * Fbm(x * 30f, z * 0.8f + col, 849, 3));        // grain along the board
                b = b * (0.82f + 0.18f * Smooth(0f, 0.04f, gap));
                b = FloorRgb.Lerp(b, mud * 0.9f, Smooth(WalkHalf - 0.9f, WalkHalf, ad) * Smooth(0.45f, 0.65f, Fbm(x * 1.5f, z * 1.5f, 851, 2)) * 0.8f);   // mud up the edges
                float len = WalkHalf - 0.6f * Hash((int)col, 7, 859);                                                   // ragged board ends
                bool missing = Hash((int)col, 5, 853) < 0.06f && ad > 1.2f || ad > len || MathF.Abs(x) > 4.6f + 1.4f * Hash((int)col, 9, 861);   // rotted ends, broken off toward the patch edge
                if (!missing) r = FloorRgb.Lerp(b, dark * 0.5f, 1 - Smooth(0.01f, 0.022f, gap));
                float rail = MathF.Exp(-((ad - (WalkHalf - 0.12f)) / 0.07f) * ((ad - (WalkHalf - 0.12f)) / 0.07f));   // the edge beams
                r = FloorRgb.Lerp(r, wood * 0.6f, rail * 0.8f);
            }
            float cov = (1 - Smooth(WalkHalf + 0.2f, WalkHalf + 1.8f, ad + (Fbm(x, z, 855, 3) - 0.5f) * 1.2f))
                      * (1 - Smooth(SquareIn - 2.6f, SquareIn + 0.3f, MathF.Abs(x) + (Fbm(x * 0.6f, z * 0.6f, 857, 4) - 0.5f) * 2.4f));
            return FloorRgb.Lerp(ground, ad < WalkHalf ? r : m, MathF.Max(cov, ad < WalkHalf ? cov : 0));
        }
        // Hollow Deep (amethyst badlands): layered violet shale slabs with crystal grit glinting in the seams.
        static FloorRgb Shale(float x, float z, FloorRgb ground, FloorRgb slab, FloorRgb dark, FloorRgb crystal)
        {
            Cells(x, z, 1.4f, 861, 0.8f, out float f1, out float f2, out int ix, out int iz, out float px, out float pz);
            float edge = (f2 - f1) * 0.5f + (Fbm(x * 4f, z * 4f, 863, 2) - 0.5f) * 0.04f;
            float h = Hash(ix, iz, 865), ang = Hash(ix, iz, 867) * 3.14159f, s = x * MathF.Cos(ang) + z * MathF.Sin(ang);
            FloorRgb c = slab * (0.8f + 0.3f * h) * (0.96f + 0.05f * MathF.Sin(s * 9f + Fbm(x, z, 869, 3) * 4f));        // the layers, faint
            c = c * (0.78f + 0.22f * Smooth(0.03f, 0.15f, edge));
            float seam = 1 - Smooth(0.02f, 0.05f, edge);
            FloorRgb joint = FloorRgb.Lerp(dark * 0.6f, crystal, Hash((int)MathF.Floor(x * 20f), (int)MathF.Floor(z * 20f), 871) > 0.86f ? 0.85f : 0f);   // crystal grit
            return Place(c, joint, seam, px, pz, Hash(ix, iz, 873), ground);
        }
        static float moss0(float x, float z) => Smooth(0.52f, 0.64f, Fbm(x * 0.9f, z * 0.9f, 889, 3));
        // The Sunken Cathedral (glow marsh): the nave's big flags under a skin of water, a knotwork border, glowing moss in the joints.
        static FloorRgb Nave(float x, float z, FloorRgb ground, FloorRgb stone, FloorRgb dark, FloorRgb glow)
        {
            const float S = 1.5f;
            float gx = x / S + 0.5f, gz = (z - 0.6f) / S + 0.5f, cx = MathF.Floor(gx), cz = MathF.Floor(gz), u = gx - cx, v = gz - cz;
            float edge = MathF.Min(MathF.Min(u, 1 - u), MathF.Min(v, 1 - v)) * S + (Fbm(x * 4f, z * 4f, 881, 2) - 0.5f) * 0.02f;
            bool light = ((int)cx + (int)cz & 1) == 0;
            FloorRgb c = stone * (light ? 1.12f : 0.78f) * (0.88f + 0.2f * Fbm(x * 1.5f, z * 1.5f, 883, 3));
            c = FloorRgb.Lerp(c, dark * 0.6f, Crackle(x, z, 885, 1.1f, 0.01f) * 0.6f);
            float wet = Smooth(0.38f, 0.52f, Fbm(x * 0.35f, z * 0.35f, 887, 3));                                          // a skin of water over most of the nave
            c = FloorRgb.Lerp(c, c * 0.45f + new FloorRgb(0.03f, 0.07f, 0.08f), wet * 0.85f);                             // murky water over the flags
            float r1 = MathF.Pow(Clamp01(MathF.Sin((x * 0.7f + z * 0.4f) * 3f + Fbm(x * 0.6f, z * 0.6f, 893, 3) * 4f) * 0.5f + 0.5f), 8f);
            float r2 = MathF.Pow(Clamp01(MathF.Sin((x * -0.5f + z * 0.8f) * 3.6f + Fbm(x * 0.5f + 7f, z * 0.5f, 895, 3) * 4f) * 0.5f + 0.5f), 8f);
            c = c + new FloorRgb(0.085f, 0.12f, 0.13f) * (r1 + r2 * 0.8f) * wet;   // stronger: the ripples barely showed at the battle camera                                        // crossing ripples catching the sky
            c = c + new FloorRgb(0.05f, 0.06f, 0.06f) * Smooth(0.4f, 0.36f, MathF.Abs(Fbm(x * 0.35f, z * 0.35f, 887, 3) - 0.38f) * 10f) * 0.6f;   // the wet edge where dry flags break the surface                                                    // light on the ripples (reviewer: it did not read as water)
            float joint = 1 - Smooth(0.02f, 0.05f + 0.04f * moss0(x, z), edge);                                        // moss tufts spill a little onto the flags
            float moss = Smooth(0.56f, 0.68f, Fbm(x * 0.9f, z * 0.9f, 889, 3)) * Smooth(0.35f, 0.55f, Fbm(x * 3.5f, z * 3.5f, 897, 2));   // thinner: the front rows still read as a lit grid   // patchy, broken lengths
            FloorRgb jc = FloorRgb.Lerp(dark * 0.5f, glow * new FloorRgb(0.6f, 0.95f, 0.75f) * 0.95f, moss);   // green-teal moss in about half the joints (an even cyan grid read as sci-fi)
            return Place(c, jc, joint, (cx + 0.5f - 0.5f) * S, (cz + 0.5f - 0.5f) * S + 0.6f, Hash((int)cx, (int)cz, 891), ground);
        }

        // ---------- the Titan caldera: cooled basalt plates split by glowing lava seams, ash dust, the whole field ----------
        // Owner, build 715 review: "a proper volcanic arena floor" (it was a flat grey void). Painted over all 90 m (Wide), so
        // there is no patch and no fade: the high Titan cameras see far past 14 m.
        public static bool Wide(FloorKind k) => k == FloorKind.Basalt;
        // The crater (Client/Scenery Caldera uses these): its centre, the main wall's foot radius and arc (degrees round the
        // centre, 0 = +x), and the lower back wall's foot on the camera side. Near a wall's foot the seams run hot in a ragged
        // band, so the lava meets the rock without a drawn line (build 47464036142: the old glowing foot strip read as a ring).
        public const float CalderaZ = 6f, CalderaFoot = 17f, CalderaFrom = -15f, CalderaTo = 195f, CalderaBackFoot = 30f;
        public static float WallFoot(float x, float z)
        {
            float a = (float)(Math.Atan2(z - CalderaZ, x) * 180 / Math.PI); if (a < -90f) a += 360f;
            return a >= CalderaFrom && a <= CalderaTo ? CalderaFoot : CalderaBackFoot;
        }
        static FloorRgb Basalt(float x, float z, FloorRgb rock, FloorRgb dark, FloorRgb ash)
        {
            Cells(x, z, 1.7f, 421, 0.9f, out float f1, out float f2, out int ix, out int iz, out _, out _);
            float edge = (f2 - f1) * 0.5f + (Fbm(x * 3f, z * 3f, 423, 2) - 0.5f) * 0.05f;
            float h = Hash(ix, iz, 425);
            FloorRgb c = rock * (0.78f + 0.32f * h) * (0.86f + 0.24f * Fbm(x * 1.4f, z * 1.4f, 427, 3));
            if (Fbm(x * 7f, z * 7f, 429, 2) > 0.7f) c = c * 0.8f;                                             // vesicles and pits
            c = c * (0.75f + 0.25f * Smooth(0.04f, 0.25f, edge));                                            // plates dip toward the seams
            c = FloorRgb.Lerp(c, ash, Smooth(0.58f, 0.72f, Fbm(x * 0.25f + 3f, z * 0.25f, 431, 4)) * 0.55f);   // drifts of pale ash
            float hot = Smooth(0.42f, 0.56f, Fbm(x * 0.12f + 9f, z * 0.12f, 433, 3));                         // live seams in broad bands
            float r = (float)Math.Sqrt(x * x + (z - CalderaZ) * (z - CalderaZ)), foot = WallFoot(x, z);
            hot = Math.Max(hot, Smooth(foot - 3.4f, foot - 0.9f, r + (Fbm(x * 0.5f, z * 0.5f, 435, 3) - 0.5f) * 3f));   // hot under the walls
            float seam = 1 - Smooth(0.03f, 0.075f, edge), core = 1 - Smooth(0.008f, 0.03f, edge);
            c = FloorRgb.Lerp(c, dark * 0.6f, seam);                                                          // the cooled lip
            c = FloorRgb.Lerp(c, FloorRgb.Lerp(Ember, new FloorRgb(1f, 0.72f, 0.3f), core * 0.6f), core * hot);   // molten in the hot bands
            return c;
        }

        // ---------- layered ground detail (owner, #118 floor sheet: "Needs more: more detail") ----------
        // Over each floor: wear (cracks, puddles, kelp, twigs, rubble chips); round it, on the ground between the floor and the
        // patch edge: litter (pebbles, shells, moss, roots, pine needles, snow, charred sticks), so no stretch near the lane is
        // plain. The litter thins out before the patch edge (EdgeIn), where the patch must equal the plain field. Detail = false
        // paints the floors as they were (the mockup's "now" column; Tests~ floortex renders both). On: the owner chose "Build" on
        // the mockup sheet (docs/sigilbound/qa/evidence/arena-life-mockup).
        public static bool Detail = true;
        static FloorRgb Detailed(FloorKind k, float x, float z, FloorRgb r, FloorRgb ground, FloorRgb a, FloorRgb b, FloorRgb c)
        {
            bool wide = k == FloorKind.Basalt;
            float on = wide ? 1f : 1 - Fade(x, z);
            float keep = wide ? 1f : 1 - Smooth(EdgeIn - 1.1f, EdgeIn - 0.15f, MathF.Max(MathF.Abs(x), MathF.Abs(z)));
            float off = (1 - on) * keep;
            float t, m;
            switch (k)
            {
                case FloorKind.Forge:
                    r = FloorRgb.Lerp(r, b * 0.42f, Crackle(x, z, 501, 1.1f, 0.012f) * on * 0.8f);                       // hairline cracks in the slabs
                    m = Bits(x, z, 0.32f, 503, 0.2f, 0.24f, out t) * (on * 0.5f + off);                                   // rubble chips
                    r = FloorRgb.Lerp(r, a * (0.75f + 0.45f * t), m);
                    r = FloorRgb.Lerp(r, new FloorRgb(0.46f, 0.43f, 0.41f), Smooth(0.5f, 0.7f, Fbm(x * 0.6f, z * 0.6f, 505, 3)) * off * 0.4f);   // ash dust
                    if (Hash((int)MathF.Floor(x * 16f), (int)MathF.Floor(z * 16f), 507) > 0.9988f - 0.0015f * off) r = Ember * 0.9f;
                    break;
                case FloorKind.Quay:
                    m = Puddle(x, z, 511, 0.3f) * on;                                                                    // rain puddles in the low setts
                    r = FloorRgb.Lerp(r, r * 0.45f + new FloorRgb(0.04f, 0.06f, 0.08f), m * 0.85f);   // wet and dark, the setts still show
                    r = r + new FloorRgb(0.1f, 0.11f, 0.12f) * PuddleRim(x, z, 511, 0.3f) * on;
                    m = Sticks(x, z, 0.9f, 513, 0.35f, 0.5f, 0.022f) * (on * 0.4f + off);                                // kelp strands
                    r = FloorRgb.Lerp(r, new FloorRgb(0.2f, 0.24f, 0.12f), m * 0.85f);
                    m = Bits(x, z, 0.26f, 515, 0.16f, 0.16f, out t) * (on * 0.3f + off);                                  // shells
                    r = FloorRgb.Lerp(r, new FloorRgb(0.86f, 0.8f, 0.7f) * (0.8f + 0.3f * t), m);
                    m = Bits(x, z, 0.22f, 517, 0.35f, 0.2f, out t) * off;                                                // pebbles
                    r = FloorRgb.Lerp(r, a * (0.6f + 0.5f * t), m);
                    break;
                case FloorKind.Shingle:
                    m = Sticks(x, z, 0.8f, 521, 0.45f, 0.6f, 0.025f) * (on * 0.6f + off);                                // wrack: kelp strands
                    r = FloorRgb.Lerp(r, new FloorRgb(0.18f, 0.2f, 0.1f), m * 0.85f);
                    m = Bits(x, z, 0.24f, 523, 0.2f, 0.15f, out t) * (on * 0.4f + off);                                   // shells
                    r = FloorRgb.Lerp(r, new FloorRgb(0.82f, 0.78f, 0.72f) * (0.8f + 0.3f * t), m);
                    r = r * (1 + 0.08f * MathF.Sin((x * 0.35f + z) * 9f + Fbm(x * 0.5f, z * 0.5f, 525, 2) * 6f) * off);  // sand ripples
                    m = Puddle(x, z, 527, 0.28f) * on;
                    r = FloorRgb.Lerp(r, r * 0.5f + new FloorRgb(0.04f, 0.06f, 0.08f), m * 0.75f);
                    break;
                case FloorKind.Crag:
                    r = FloorRgb.Lerp(r, b * 0.5f, Crackle(x, z, 531, 1.4f, 0.01f) * on * 0.7f);
                    m = Bits(x, z, 0.16f, 533, 0.4f, 0.22f, out t) * (on * 0.35f + off);                                  // grit and gravel
                    r = FloorRgb.Lerp(r, a * (0.6f + 0.55f * t), m);
                    r = FloorRgb.Lerp(r, new FloorRgb(0.25f, 0.31f, 0.2f) * (0.8f + 0.4f * Fbm(x * 8f, z * 8f, 535, 2)), Smooth(0.58f, 0.66f, Fbm(x * 0.7f, z * 0.7f, 537, 3)) * off * 0.6f);   // moss cushions
                    m = Sticks(x, z, 0.35f, 539, 0.5f, 0.14f, 0.008f) * off;                                             // pine needles
                    r = FloorRgb.Lerp(r, new FloorRgb(0.36f, 0.26f, 0.16f), m * 0.8f);
                    r = FloorRgb.Lerp(r, c * 0.95f, Smooth(0.66f, 0.72f, Fbm(x * 0.5f + 8f, z * 0.5f, 541, 3)) * off * 0.85f);   // snow patches
                    break;
                case FloorKind.Ash:
                    m = Sticks(x, z, 0.85f, 551, 0.4f, 0.5f, 0.03f) * (on * 0.6f + off);                                 // charred sticks
                    r = FloorRgb.Lerp(r, b * 0.35f, m * 0.9f);
                    r = FloorRgb.Lerp(r, b * 0.55f, Crackle(x, z, 553, 1.6f, 0.008f) * on * 0.6f);
                    m = Bits(x, z, 0.2f, 555, 0.25f, 0.18f, out t) * off;                                                // burnt leaves
                    r = FloorRgb.Lerp(r, new FloorRgb(0.32f, 0.14f, 0.08f) * (0.7f + 0.6f * t), m);
                    r = FloorRgb.Lerp(r, a * 0.8f, Smooth(0.55f, 0.72f, Fbm(x * 0.45f, z * 0.45f, 557, 3)) * off * 0.5f);   // grey ash drifts
                    if (Hash((int)MathF.Floor(x * 18f), (int)MathF.Floor(z * 18f), 559) > 0.9985f - 0.002f * off) r = Ember;
                    break;
                case FloorKind.Mire:
                    m = Sticks(x, z, 0.75f, 561, 0.45f, 0.45f, 0.022f) * (on * 0.6f + off);                              // twigs
                    r = FloorRgb.Lerp(r, b * 0.9f + new FloorRgb(0.06f, 0.04f, 0.02f), m * 0.85f);
                    m = Bits(x, z, 0.18f, 563, 0.3f, 0.25f, out t) * (on * 0.4f + off);                                   // moss tufts
                    r = FloorRgb.Lerp(r, c * (0.7f + 0.5f * t), m);
                    m = Puddle(x, z, 565, 0.32f) * off;                                                                  // small pools past the floor
                    r = FloorRgb.Lerp(r, b * 0.7f + new FloorRgb(0.06f, 0.08f, 0.07f), m * 0.85f);
                    r = r + new FloorRgb(0.07f, 0.08f, 0.07f) * PuddleRim(x, z, 565, 0.32f) * off;
                    r = FloorRgb.Lerp(r, b * 1.3f, Roots(x, z, 567) * off * 0.85f);                                      // roots
                    break;
                case FloorKind.Road:
                    m = Bits(x, z, 0.2f, 721, 0.2f, 0.2f, out t) * (on * 0.3f + off) * 0.75f;                                    // fallen leaves: amber, rust, a little green
                    r = FloorRgb.Lerp(r, (t < 0.4f ? c : t < 0.75f ? c * new FloorRgb(0.85f, 0.6f, 0.5f) : new FloorRgb(0.42f, 0.4f, 0.16f)) * (0.75f + 0.45f * t), m * 0.9f);
                    m = Sticks(x, z, 0.8f, 723, 0.4f, 0.45f, 0.02f) * (on * 0.5f + off);                                 // twigs
                    r = FloorRgb.Lerp(r, b * 1.2f, m * 0.8f);
                    r = FloorRgb.Lerp(r, b * 1.4f, Roots(x, z, 725) * off * 0.7f);                                      // roots at the verges
                    break;
                case FloorKind.Barrow:
                    m = Bits(x, z, 0.22f, 731, 0.08f, 0.22f, out t) * (on * 0.4f + off);                                  // a few pale stones
                    r = FloorRgb.Lerp(r, new FloorRgb(0.58f, 0.56f, 0.52f) * (0.7f + 0.3f * t), m * 0.8f);
                    r = FloorRgb.Lerp(r, new FloorRgb(0.6f, 0.66f, 0.74f) * (0.88f + 0.16f * Fbm(x * 6f, z * 6f, 737, 2)), Smooth(0.62f, 0.7f, Fbm(x * 0.6f, z * 0.6f, 733, 3) + (Fbm(x * 9f, z * 9f, 739, 2) - 0.5f) * 0.12f) * (on * 0.08f + off * 0.55f));   // pale blue-grey rime with crackled edges, mostly off the lane (white paint hid combat text)   // a rime of frost in the hollows
                    m = Sticks(x, z, 0.45f, 735, 0.45f, 0.3f, 0.012f) * off;                                              // dead grass blades
                    r = FloorRgb.Lerp(r, c * 1.3f + new FloorRgb(0.06f, 0.05f, 0.02f), m * 0.8f);
                    break;
                case FloorKind.Paving:
                    m = Bits(x, z, 0.24f, 741, 0.2f, 0.22f, out t) * (on * 0.45f + off);                                  // fallen chips of the flags
                    r = FloorRgb.Lerp(r, a * (0.75f + 0.45f * t), m);
                    r = FloorRgb.Lerp(r, new FloorRgb(0.24f, 0.32f, 0.14f) * (0.8f + 0.4f * Fbm(x * 8f, z * 8f, 743, 2)), Smooth(0.6f, 0.68f, Fbm(x * 0.8f, z * 0.8f, 745, 3)) * (on * 0.08f + off * 0.5f));   // moss, little on the flags (it smeared across them)
                    m = Bits(x, z, 0.22f, 747, 0.18f, 0.2f, out t) * off;                                                // leaves
                    r = FloorRgb.Lerp(r, new FloorRgb(0.5f, 0.36f, 0.14f) * (0.7f + 0.5f * t), m * 0.85f);
                    break;
                case FloorKind.Glass:
                    m = Bits(x, z, 0.14f, 751, 0.22f, 0.18f, out t) * (on * 0.35f + off);                                 // glass shards
                    r = FloorRgb.Lerp(r, c * (0.9f + 0.4f * t), m * 0.85f);
                    m = Bits(x, z, 0.13f, 753, 0.1f, 0.2f, out t) * off;                                                  // dark grit
                    r = FloorRgb.Lerp(r, b * (0.9f + 0.4f * t), m * 0.7f);
                    r = r * (1 + 0.06f * MathF.Sin((x * 0.25f + z) * 10f + Fbm(x * 0.6f, z * 0.6f, 755, 2) * 5f) * off);   // fine ripples past the floor
                    break;
                case FloorKind.Tide:
                    m = Bits(x, z, 0.22f, 901, 0.06f, 0.18f, out t) * (on * 0.35f + off);                                 // a few shells
                    r = FloorRgb.Lerp(r, new FloorRgb(0.84f, 0.8f, 0.72f) * (0.8f + 0.3f * t), m * 0.85f);
                    m = Sticks(x, z, 0.9f, 903, 0.35f, 0.5f, 0.022f) * (on * 0.4f + off);                                 // weed strands
                    r = FloorRgb.Lerp(r, new FloorRgb(0.16f, 0.24f, 0.14f), m * 0.85f);
                    break;
                case FloorKind.Clay:
                    m = Bits(x, z, 0.18f, 911, 0.25f, 0.2f, out t) * (on * 0.4f + off);                                    // grit and pebbles
                    r = FloorRgb.Lerp(r, a * (0.6f + 0.5f * t), m * 0.85f);
                    m = Sticks(x, z, 1.4f, 913, 0.12f, 0.35f, 0.03f) * off;                                               // a bleached bone or two
                    r = FloorRgb.Lerp(r, c * 0.95f, m * 0.9f);
                    break;
                case FloorKind.Boardwalk:
                    m = Sticks(x, z, 0.7f, 921, 0.45f, 0.45f, 0.02f) * off;                                                // reed litter on the mud
                    r = FloorRgb.Lerp(r, new FloorRgb(0.42f, 0.4f, 0.22f), m * 0.8f);
                    r = FloorRgb.Lerp(r, b * 1.3f, Roots(x, z, 923) * off * 0.7f);
                    break;
                case FloorKind.Shale:
                    m = Bits(x, z, 0.2f, 931, 0.3f, 0.2f, out t) * (on * 0.35f + off);                                    // shale chips
                    r = FloorRgb.Lerp(r, a * (0.6f + 0.5f * t), m * 0.85f);
                    if (Hash((int)MathF.Floor(x * 18f), (int)MathF.Floor(z * 18f), 933) > 0.9985f - 0.002f * off) r = c;   // crystal flecks
                    break;
                case FloorKind.Nave:
                    m = Bits(x, z, 0.24f, 941, 0.18f, 0.22f, out t) * (on * 0.3f + off);                                   // fallen masonry chips
                    r = FloorRgb.Lerp(r, a * (0.7f + 0.4f * t), m);
                    r = FloorRgb.Lerp(r, c * 0.6f, Smooth(0.64f, 0.7f, Fbm(x * 0.8f, z * 0.8f, 943, 3)) * off * 0.5f);     // glowing moss past the floor
                    break;
                case FloorKind.Basalt:
                    m = Bits(x, z, 0.4f, 571, 0.12f, 0.2f, out t);                                                       // pumice and spatter
                    r = FloorRgb.Lerp(r, c * (0.7f + 0.4f * t), m * 0.8f);
                    r = FloorRgb.Lerp(r, b * 0.5f, Crackle(x, z, 573, 0.9f, 0.012f) * 0.6f);
                    break;
            }
            return r;
        }
        // A scatter of small round bits (pebbles, shells, chips, leaves): cell size s, share p of the cells, radius rf x s.
        static float Bits(float x, float z, float s, uint seed, float p, float rf, out float tone)
        {
            Cells(x, z, s, seed, 0.9f, out float f1, out _, out int ix, out int iz, out _, out _);
            tone = Hash(ix, iz, seed + 5);
            if (Hash(ix, iz, seed + 3) > p) return 0;
            float rr = s * rf * (0.6f + 0.6f * tone);
            return 1 - Smooth(rr * 0.7f, rr, f1);
        }
        // Thin sticks (twigs, kelp strands, needles): at most one per cell of size s, length up to len, width w (metres).
        static float Sticks(float x, float z, float s, uint seed, float p, float len, float w)
        {
            int ix = (int)MathF.Floor(x / s), iz = (int)MathF.Floor(z / s);
            float best = 1e9f;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int jx = ix + dx, jz = iz + dz;
                    if (Hash(jx, jz, seed) > p) continue;
                    float cx = (jx + Hash(jx, jz, seed + 1)) * s, cz = (jz + Hash(jx, jz, seed + 2)) * s;
                    float ang = Hash(jx, jz, seed + 3) * 3.14159f, hl = len * (0.4f + 0.6f * Hash(jx, jz, seed + 4)) * 0.5f;
                    float ux = MathF.Cos(ang), uz = MathF.Sin(ang), ex = x - cx, ez = z - cz;
                    float along = Math.Clamp(ex * ux + ez * uz, -hl, hl);
                    float bend = 0.12f * hl * (1 - (along / hl) * (along / hl)) * (Hash(jx, jz, seed + 5) - 0.5f) * 2;   // a little curve
                    float qx = ex - along * ux + bend * uz, qz = ez - along * uz - bend * ux;
                    best = MathF.Min(best, MathF.Sqrt(qx * qx + qz * qz));
                }
            return 1 - Smooth(w * 0.45f, w, best);
        }
        // Puddles in the low spots of a slow noise, and their bright wet rim.
        static float Puddle(float x, float z, uint seed, float th) => Smooth(th + 0.015f, th - 0.015f, Fbm(x * 0.55f, z * 0.55f, seed, 3));
        static float PuddleRim(float x, float z, uint seed, float th) { float v = Fbm(x * 0.55f, z * 0.55f, seed, 3) - th - 0.02f; return MathF.Exp(-(v / 0.008f) * (v / 0.008f)); }
        // Hairline cracks: short jagged straight cracks with a branch, in some cells only (noise contours curl into scribbles).
        static float Crackle(float x, float z, uint seed, float f, float w)
        {
            float s = 1f / f;
            float jx = x + (Fbm(x * 7f, z * 7f, seed + 1, 2) - 0.5f) * 0.05f, jz = z + (Fbm(x * 7f + 3f, z * 7f, seed + 2, 2) - 0.5f) * 0.05f;
            return MathF.Max(Sticks(jx, jz, s, seed, 0.45f, s * 0.9f, w * 1.2f), Sticks(jx, jz, s * 0.6f, seed + 9, 0.3f, s * 0.4f, w) * 0.8f);
        }
        // Surface roots: branching dark lines where a broad mask allows.
        static float Roots(float x, float z, uint seed)
        {
            float a = 1 - Smooth(0.004f, 0.016f, MathF.Abs(Fbm(x * 0.8f, z * 0.8f, seed, 3) - 0.5f));
            float b = 1 - Smooth(0.003f, 0.012f, MathF.Abs(Fbm(x * 1.7f + 3f, z * 1.7f, seed + 1, 3) - 0.5f));
            return MathF.Max(a, b * 0.7f) * Smooth(0.5f, 0.6f, Fbm(x * 0.3f, z * 0.3f, seed + 2, 2));
        }

        // ---------- noise (the hash and value noise of Client/SceneryPaint) ----------
        public static float Hash(int ix, int iy, uint seed)
        {
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iy * 668265263u + seed * 1442695041u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
        public static float VNoise(float x, float y, uint seed)
        {
            float fx0 = MathF.Floor(x), fy0 = MathF.Floor(y);
            float fx = x - fx0, fy = y - fy0;
            int ix = (int)fx0, iy = (int)fy0, ix0 = ix & 0xFFFF, iy0 = iy & 0xFFFF, ix1 = (ix + 1) & 0xFFFF, iy1 = (iy + 1) & 0xFFFF;
            float sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
            float a = Hash(ix0, iy0, seed), b = Hash(ix1, iy0, seed), c = Hash(ix0, iy1, seed), d = Hash(ix1, iy1, seed);
            float ab = a + (b - a) * sx, cd = c + (d - c) * sx;
            return ab + (cd - ab) * sy;
        }
        public static float Fbm(float x, float y, uint seed, int octaves = 5)
        {
            float s = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                s += VNoise(x, y, seed + (uint)(o * 17)) * amp; norm += amp;
                float nx = (x * 0.8f - y * 0.6f) * 2.03f; y = (x * 0.6f + y * 0.8f) * 2.03f; x = nx; amp *= 0.5f;
            }
            return s / norm;
        }
        // A jittered grid of cell size s (metres): the nearest and second-nearest feature distances, the nearest cell and its
        // centre in world metres. (f2 - f1) / 2 is about the distance to the cell's border.
        static void Cells(float x, float z, float s, uint seed, float jitter, out float f1, out float f2, out int cx, out int cz, out float px, out float pz)
        {
            float gx = x / s, gz = z / s; int ix = (int)MathF.Floor(gx), iz = (int)MathF.Floor(gz);
            float d1 = 1e9f, d2 = 1e9f; cx = cz = 0; px = pz = 0;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int jx = ix + dx, jz = iz + dz;
                    float fx = jx + 0.5f + (Hash(jx, jz, seed) - 0.5f) * jitter, fz = jz + 0.5f + (Hash(jx, jz, seed + 7) - 0.5f) * jitter;
                    float ex = gx - fx, ez = gz - fz, d = ex * ex + ez * ez;
                    if (d < d1) { d2 = d1; d1 = d; cx = jx; cz = jz; px = fx * s; pz = fz * s; }
                    else if (d < d2) d2 = d;
                }
            f1 = MathF.Sqrt(d1) * s; f2 = MathF.Sqrt(d2) * s;
        }
        public static float Smooth(float a, float b, float x) { float t = Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Repeat(float t, float len) => t - MathF.Floor(t / len) * len;
    }
}
