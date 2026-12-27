// Physical blows (Core/Kit/Blows.cs): claw rakes, dust, stone chips and cracked ground in place of an element's magic. Same pools
// and primitives as SkillFx.cs. Blow stands in for the element when the effects are drawn, never in the battle's rules.
using System.Collections;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        public const Element Blow = (Element)100;
        public static Element LookOf(string heroId, Element el) => Blows.Is(heroId) ? Blow : el;
        public static Element LookOf(Unit u) => u.Titan ? u.El : LookOf(u.Template?.Id, u.El);

        // Pale dust and stone: the first film (run 52063617901) lost mid-brown dust on a red floor and drew the stones as black specks.
        static readonly Color PALE = new Color(0.92f, 0.80f, 0.66f, 1), CHIP = new Color(1.5f, 1.32f, 1.12f, 1);
        Color DustCol(float a) { var c = PALE * Random.Range(0.88f, 1.08f); c.a = a; return c; }

        // A physical hit: a short flash, hard sparks, chips and dust. No rings in the air: they read as a spell.
        void BlowImpact(Vector3 pos, bool crit)
        {
            var P = Of(Blow); float s = crit ? 1.4f : 1f, fl = Mathf.Max(0.25f, Access.FlashScale);
            GroundFx(_burst, pos, 0.4f * s, 1.3f * s, OnBody(P.Core, 0.7f * fl), 0.7f * fl, 0.16f, 0, 0, true);
            Sparks(pos, N(crit ? 22 : 14), P.Core, crit ? 6f : 4.2f, 0.11f, 0.35f);
            Rubble(pos, 0.9f * s);
        }

        // A weakening effect a physical hero's blow leaves (ATK down, slow): dust shaken off the target in place of the curse's purple.
        public void Stagger(Vector3 feet)
        {
            for (int i = 0; i < N(5); i++)
            { var o = Random.insideUnitCircle * 0.45f; Puff(feet + new Vector3(o.x, Random.Range(0.9f, 1.5f), o.y), new Vector3(o.x * 0.4f, -Random.Range(0.5f, 0.9f), o.y * 0.4f), DustCol(0.35f), Random.Range(0.35f, 0.55f), Random.Range(0.5f, 0.7f)); }
        }

        // Dust and stone chips knocked off by a hit (a physical hero's Detail and Signature).
        void Rubble(Vector3 p, float s)
        {
            for (int i = 0; i < N(3 * s); i++)
                Puff(p + Random.insideUnitSphere * 0.2f * s, Random.insideUnitSphere * 0.7f * s + Vector3.up * 0.4f, DustCol(0.5f), Random.Range(0.6f, 1.0f) * s, Random.Range(0.5f, 0.8f));
            Debris(p, N(4 * s), 1.5f * s, 2.8f * s, 0.12f * s, CHIP);
        }

        // Three parallel claw marks raked across the target.
        IEnumerator ClawRoutine(Vector3 pos, Vector3 dir)
        {
            var P = Palettes["physical"]; const int K = 12; const float dur = 0.38f;
            // He is far broader than his target and stands between it and the battle camera (run 52070853720: his back hid the rake),
            // so the marks tear out past his shoulder, on the side he struck toward and a little nearer the camera.
            if (_cam != null)
            {
                var cam = _cam.transform; float to = Vector3.Dot(dir, cam.right) < 0 ? -1f : 1f;
                pos += cam.right * to * 0.55f + Vector3.up * 0.45f + (cam.position - pos).normalized * 0.9f;
                for (int i = 0; i < N(6); i++) Puff(pos + Random.insideUnitSphere * 0.3f, cam.right * to * Random.Range(0.6f, 1.6f) + Vector3.up * Random.Range(0.2f, 0.9f), DustCol(0.5f), Random.Range(0.5f, 0.8f), Random.Range(0.4f, 0.7f));
                Debris(pos, N(5), 1.6f, 2.4f, 0.13f, CHIP);
            }
            var w = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.6f, 1), new Keyframe(1, 0));
            var side = Vector3.Cross(Vector3.up, dir.sqrMagnitude > 0.01f ? dir.normalized : _cam.transform.forward).normalized;
            float flip = Random.value < 0.5f ? -1f : 1f;
            var along = (side * flip * 0.8f - Vector3.up).normalized; var across = Vector3.Cross(along, dir.sqrMagnitude > 0.01f ? dir.normalized : _cam.transform.forward).normalized;
            var lines = new LineRenderer[3];
            for (int k = 0; k < 3; k++) { lines[k] = TakeLine(K, 0.15f, Grad(Hdr(P.Core, 1.1f), Hdr(P.Main, 0.8f))); lines[k].widthCurve = w; }
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float u = t / dur, head = Mathf.Clamp01(u * 4f), tail = Mathf.Clamp01((u - 0.3f) * 1.2f);
                for (int k = 0; k < 3; k++)
                {
                    var o = pos + across * (k - 1) * 0.24f;
                    for (int i = 0; i < K; i++)
                    {
                        float a = Mathf.Lerp(Mathf.Min(tail, head), head, i / (float)(K - 1)) * 2f - 1f;
                        lines[k].SetPosition(i, o + along * a * (k == 1 ? 0.95f : 0.8f) + across * (1 - a * a) * 0.12f);
                    }
                    lines[k].widthMultiplier = 0.15f * (1 - u * u);
                }
                yield return null;
            }
            foreach (var l in lines) ReleaseLine(l);
        }

        // Two fists into the ground: a dark crack, a wave of dust and stones thrown up. big: the ultimate.
        public void GroundSlam(Vector3 feet, bool big)
        {
            float r = big ? 2.4f : 1.6f;
            GroundFxA(_crack, Ground(feet, 0.025f), r * 0.5f, r * 1.1f, new Color(0.03f, 0.025f, 0.02f, 0.95f), big ? 2.2f : 1.4f);
            GroundFx(_shock, Ground(feet), 0.4f, r * 1.6f, Of(Blow).Main, 0.4f, 0.4f);
            int n = N(big ? 16 : 11);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2 + Random.Range(-0.2f, 0.2f); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Puff(new Vector3(feet.x, feet.y + 0.25f, feet.z) + d * r * 0.25f, d * r * Random.Range(0.6f, 1.0f) + Vector3.up * Random.Range(0.3f, 0.7f), DustCol(0.6f), Random.Range(0.9f, 1.3f) * (big ? 1.2f : 0.9f), Random.Range(0.7f, 1.1f));
            }
            Debris(feet, N(big ? 14 : 8), r * 0.7f, big ? 4.6f : 2.6f, big ? 0.24f : 0.14f, CHIP);
        }

        // The ground breaking open in a line from the fists to a foe's feet.
        public IEnumerator Rupture(Vector3 from, Vector3 to)
        {
            from.y = to.y; const int steps = 5; var dir = (to - from).normalized; float t0 = Time.time;
            for (int i = 1; i <= steps; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)steps - 0.08f);
                GroundFxA(_crack, Ground(p, 0.025f), 0.8f, 1.6f, new Color(0.03f, 0.025f, 0.02f, 0.95f), 1.6f);
                Debris(p, N(4), 0.7f, 3.4f, 0.17f, CHIP);
                for (int k = 0; k < N(3); k++) Puff(p + Vector3.up * 0.25f, dir * 1.0f + Vector3.up * Random.Range(0.9f, 1.7f), DustCol(0.6f), Random.Range(0.8f, 1.2f), Random.Range(0.6f, 0.9f));
                // Against the clock, not a wait per step: each wait rounds up to a frame, 0.4 s instead of 0.22 at 30 fps (run 52070853720).
                while (Time.time - t0 < (float)Blows.RuptureSeconds * i / steps) yield return null;
            }
        }

        // An ultimate's blow reaching one foe: the ground heaves under it.
        void BlowHit(Vector3 chest, Vector3 feet, bool crowd)
        {
            var g = Ground(feet); var P = Of(Blow);
            if (FreshGround(_hitGround, g)) GroundFx(_shock, g, 0.4f, (float)BattleFx.UltRing, P.Main, 0.25f, (float)BattleFx.UltLife * 0.6f);
            Debris(feet, N(crowd ? 6 : 9), 1.1f, 4.4f, 0.2f, CHIP);
            for (int i = 0; i < N(crowd ? 5 : 8); i++)
            { var o = Random.insideUnitCircle * 0.5f; Puff(feet + new Vector3(o.x, 0.2f, o.y), new Vector3(o.x, Random.Range(1.2f, 2.2f), o.y), DustCol(0.58f), Random.Range(0.9f, 1.4f), Random.Range(0.6f, 0.9f)); }
            Rubble(chest, 0.9f);
        }
    }
}
