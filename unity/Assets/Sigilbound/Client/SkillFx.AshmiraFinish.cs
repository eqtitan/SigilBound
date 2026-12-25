// Ashmira's finishing move (owner, 2026-12-24: 1 in 10 attacks, kills for good; Core/Battle.Act, HeroDef.Finisher). Rage builds ("Not again!"),
// she leaps over the foe, and the rage turns to charm in the air: everything falls quiet, she walks slowly round the foe with her eyes on
// it, and her kiss turns it to petals. Presentation only: the kill is already decided, and its events show when the foe comes apart.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        public const float FinRage = 1.1f, FinLeap = 0.75f, FinWalk = 4.2f, FinLean = 0.7f, FinKiss = 0.8f;   // seconds; Tools~/audio/make_ashmira.py fin0..fin2 keep the same beats

        // The rage: cracks run out from her feet, fire circles in faster and faster, and the scene goes dark behind her.
        public IEnumerator AshRage(Transform body, Transform hand)
        {
            AshPrepare(); int run = ++_ashRun; _ashDimWant = 0.62f; var feet = body.position;
            AshSeal(feet, 3.6f, FinRage + 0.5f, ASH_FIRE, 1.1f); AshScorch(feet, 3f, FinRage + 0.8f); StartCoroutine(AshGather(5, run, body, hand));
            float next = 0, beat = 0;
            for (float t = 0; t < FinRage && body != null; t += Time.deltaTime)
            {
                float k = t / FinRage;
                if (t >= next)
                {
                    next += Mathf.Lerp(0.14f, 0.05f, k) / Mathf.Max(0.5f, _mult);
                    for (int i = 0; i < 2; i++) { float a = t * (5 + 7 * k) + i * Mathf.PI; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); AshFlame(feet + d * Mathf.Lerp(1.7f, 0.75f, k), Mathf.Lerp(0.5f, 1.5f, k) * (Vector3.Dot(d, _cam.transform.forward) < 0 ? 0.6f : 1f), 0.45f, 0.6f, 0.4f); }
                    Streak(feet + Random.insideUnitSphere * 0.7f, Vector3.up * Random.Range(2f, 5f), Hdr(ASH_FIRE.Core, 1.4f), 0.05f, 0.6f);
                }
                if (t >= beat) { beat += Mathf.Lerp(0.5f, 0.2f, k); AshRing(feet, 0.4f, 1.6f + 2f * k, ASH_FIRE, 0.35f, 0.5f + 0.5f * k); AshLight(feet + Vector3.up, new Color(1, 0.35f, 0.1f), 4 + 7 * k, 7, 0.4f); }
                yield return null;
            }
            _ashRun++;
            AshBurst(feet + Vector3.up * 0.7f, 2.6f, 0.6f, 0.4f); AshEmbers(feet + Vector3.up, 34, 6f, 2.5f, 0.8f); Vfx.I?.Shake(0.25f);
        }

        // The charm: the fire goes out, the scene turns rose and still, and petals drift in a slow ring round the two of them. Runs until AshKiss.
        public IEnumerator AshCharm(Transform her, Vector3 foe, float reach)
        {
            int run = ++_ashRun; foe = Ground(foe, 0.02f); _ashDimWant = 0.34f; AshRing(foe, 0.5f, 4.5f, ASH_ROSE, 0.9f, 0.8f); AshPetals(foe + Vector3.up * 1.4f, 26, 1.1f, Vector3.up * 0.9f, 1.6f, 2.4f);
            float next = 0, light = 0, step = 0.25f;
            for (float t = 0; run == _ashRun && her != null && t < 12f; t += Time.deltaTime)
            {
                if (t >= next)
                {
                    next += 0.09f / Mathf.Max(0.5f, _mult); float a = t * 0.9f + Random.Range(0, 6.28f); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var round = Vector3.Cross(Vector3.up, d);
                    AshPetals(foe + d * reach * Random.Range(0.9f, 1.9f) + Vector3.up * Random.Range(0.1f, 2f), 1, 0.1f, round * 0.7f + Vector3.up * 0.25f, 0.25f, 2.2f, 0.13f);
                    Spark(_over, her.position + Vector3.up * Random.Range(0.3f, 1.7f) + Random.insideUnitSphere * 0.35f, Vector3.up * 0.35f, Hdr(ASH_ROSE.Core, 0.5f), Random.Range(0.03f, 0.06f), 0.9f);
                }
                if (t >= light) { light += 0.5f; AshLight(her.position + Vector3.up * 1.5f, new Color(1f, 0.42f, 0.45f), 7f, 6, 1.1f); }
                if (t >= step && t < FinWalk) { step += 0.5f; AshRing(her.position, 0.1f, 0.9f, ASH_ROSE, 0.6f, 0.45f); }   // a soft ring where each foot falls
                yield return null;
            }
        }

        // The kiss: one small light where the faces meet, the petals fall still; then the foe comes apart into petals and embers (onEnd), from the lips outward.
        public IEnumerator AshKiss(Vector3 lips, Vector3 feet, float tall, System.Action onEnd)
        {
            _ashRun++; feet = Ground(feet, 0.02f); _ashDimWant = 0.5f; float next = 0;
            for (float t = 0; t < FinKiss; t += Time.deltaTime)
            {
                float u = t / FinKiss; Spark(_over, lips, Vector3.zero, Hdr(ASH_ROSE.Main, 0.2f + 0.35f * u * u), 0.2f + 0.35f * u, Hold);
                if (t >= next) { next += 0.07f / Mathf.Max(0.5f, _mult); var p = Vector3.Lerp(lips, feet + Vector3.up * 0.1f, Random.value * u) + Random.insideUnitSphere * 0.3f; AshPetals(p, 2, 0.12f, Vector3.up * 0.7f, 0.5f, 1.3f, 0.12f); Streak(p, Vector3.up * Random.Range(0.6f, 1.6f), Hdr(ASH_FIRE.Core, 1.2f), 0.035f, 0.6f); }
                yield return null;
            }
            onEnd?.Invoke(); var mid = feet + Vector3.up * tall * 0.5f; Vfx.I?.Shake(0.2f); AshLight(mid + Vector3.up * 0.4f, new Color(1, 0.72f, 0.38f), 15, 11, 1.9f); StartCoroutine(AshBliss(feet, tall));
            for (int i = 0; i < 9; i++)   // the body's own shape for a moment, all petals, then the wind has it
            {
                var p = feet + Vector3.up * tall * (i + 0.5f) / 9f; AshPetals(p, 18, 0.28f, Vector3.up * (0.8f + 0.16f * i), 1.5f, 2.3f, 0.19f); AshEmbers(p, 5, 2.2f, 2.6f, 1.1f, i % 2 == 0 ? ASH_ROSE : ASH_GOLD);
            }
            AshRays(mid, 3.6f, 0.7f, ASH_GOLD, 0.8f); AshRing(feet, 0.4f, 6f, ASH_ROSE, 0.8f, 1.1f); AshSeal(feet, 3.6f, 1.8f, ASH_ROSE, 0.9f); AshScorch(feet, 1.9f, 2.6f);
            yield return new WaitForSeconds(1.7f); _ashDimWant = 0;
        }
        // Its last thought is bliss: no pain in it, a warm gold light where it stood, rising and thinning out with the petals.
        IEnumerator AshBliss(Vector3 feet, float tall)
        {
            float next = 0;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                float u = t / 1.5f, k = Mathf.Clamp01(u / 0.12f) * (1 - u); Spark(_over, feet + Vector3.up * tall * (0.55f + 0.35f * u), Vector3.zero, Hdr(ASH_GOLD.Main, 0.65f * k * Mathf.Max(0.35f, Access.FlashScale)), Mathf.Min(tall, 2f) * (1.1f + 0.5f * u), Hold);
                if (t >= next) { next += 0.05f / Mathf.Max(0.5f, _mult); var p = feet + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.1f, 1f) * tall, Random.Range(-0.35f, 0.35f)); Spark(_over, p, Vector3.up * Random.Range(0.6f, 1.3f), Hdr(ASH_GOLD.Core, 0.9f * (1 - u)), Random.Range(0.05f, 0.1f), 1.2f); }
                yield return null;
            }
        }
        public void AshFinishStop() { _ashRun++; _ashDimWant = 0; }
    }

    // Eyes on someone: turns the head (and a little of the upper back) toward a point after the clips have posed the body, before hair and cape follow (SpringBones, 200).
    [DefaultExecutionOrder(150)]
    public sealed class AshGaze : MonoBehaviour
    {
        public Transform Head, Chest; public Vector3 At; public float Want, Lean; float _k, _lean;
        void LateUpdate()
        {
            _k = Mathf.MoveTowards(_k, Want, Time.deltaTime * 2.2f); _lean = Mathf.MoveTowards(_lean, Lean, Time.deltaTime * 30f);
            if (_k <= 0 && _lean <= 0) { if (Want <= 0 && Lean <= 0) enabled = false; return; }
            float k = Mathf.SmoothStep(0, 1, _k);
            if (Chest != null) { Turn(Chest, 22f * k); Chest.rotation = Quaternion.AngleAxis(_lean, transform.right) * Chest.rotation; }
            if (Head != null) Turn(Head, 62f * k);
        }
        // yaw only as far as a neck goes, measured from where the body faces now
        void Turn(Transform b, float max)
        {
            var d = At - b.position; var flat = new Vector3(d.x, 0, d.z); if (flat.sqrMagnitude < 0.01f) return;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(transform.forward, flat, Vector3.up), -max, max);
            b.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * b.rotation;
        }
    }

    // The strut home: a stage walk laid over the shared Walk_Loop after the clip has posed the body. The hips swing out over the foot she
    // stands on and lead each step, the shoulders answer the other way, the head stays level, and each foot lands across the middle line.
    // The legs are solved to the clip's own footfalls (moved only sideways), so nothing slides. Any body on the shared skeleton can wear it.
    [DefaultExecutionOrder(110)]
    public sealed class AshStrut : MonoBehaviour
    {
        public float Want; float _k; HeroModel _m; Transform _pelvis, _head; Transform[] _spine, _l, _r;
        public void Find(HeroModel m)
        {
            _m = m; Transform B(string n) => BodyShaper.Find(m.Root.transform, n);
            _pelvis = B("pelvis"); _head = B("Head"); _spine = new[] { B("spine_01"), B("spine_02"), B("spine_03") }; _l = new[] { B("thigh_l"), B("calf_l"), B("foot_l") }; _r = new[] { B("thigh_r"), B("calf_r"), B("foot_r") };
        }
        void LateUpdate()
        {
            _k = Mathf.MoveTowards(_k, Want, Time.deltaTime * 2.5f); if (_k <= 0) { if (Want <= 0) enabled = false; return; }
            float at = _m == null ? -1 : _m.StateTime("Walk_Loop"), len = _m == null ? 0 : _m.Length("Walk_Loop");
            if (at < 0 || len <= 0 || _pelvis == null || _head == null || System.Array.IndexOf(_spine, null) >= 0 || System.Array.IndexOf(_l, null) >= 0 || System.Array.IndexOf(_r, null) >= 0) return;
            // Walk_Loop: the left foot is farthest ahead at 0 and she stands on it for the first half.
            float k = Mathf.SmoothStep(0, 1, _k), ph = at / len * 2 * Mathf.PI, stand = Mathf.Sin(ph) * k, step = Mathf.Cos(ph) * k;
            Vector3 up = Vector3.up, fwd = transform.forward, left = -transform.right; float leg = Vector3.Distance(_l[0].position, _l[1].position) + Vector3.Distance(_l[1].position, _l[2].position);
            Vector3 fl = _l[2].position, fr = _r[2].position; Quaternion ql = _l[2].rotation, qr = _r[2].rotation, qh = _head.rotation;
            float yaw = 15f * step, roll = -12f * stand;
            _pelvis.position += left * (0.085f * leg * stand) - up * (0.015f * leg * k);
            _pelvis.rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(roll, fwd) * _pelvis.rotation;
            foreach (var b in _spine) b.rotation = Quaternion.AngleAxis(-yaw * 0.62f, up) * Quaternion.AngleAxis(-roll * 0.47f, fwd) * Quaternion.AngleAxis(-1.8f * k, transform.right) * b.rotation;
            _head.rotation = Quaternion.Slerp(_head.rotation, Quaternion.AngleAxis(roll * 0.3f, fwd) * qh, k);
            Foot(_l, fl, ql, left, stand, leg, k); Foot(_r, fr, qr, -left, -stand, leg, k);
        }
        // side: outward for this leg; stand: 1 while she stands on it, -1 while it swings past the other (out, so the calves miss each other).
        void Foot(Transform[] b, Vector3 to, Quaternion q, Vector3 side, float stand, float leg, float k)
        {
            float now = Vector3.Dot(to - transform.position, side), want = leg * (-0.03f + 0.13f * Mathf.Max(0, -stand)); to += side * ((want - now) * k);
            Vector3 hip = b[0].position, knee = b[1].position, ankle = b[2].position; float a = Vector3.Distance(hip, knee), c = Vector3.Distance(knee, ankle);
            var line = to - hip; float d = Mathf.Clamp(line.magnitude, Mathf.Abs(a - c) + 0.01f, (a + c) * 0.999f); line.Normalize();
            var bend = Vector3.ProjectOnPlane(knee - hip, line); if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(transform.forward, line); bend.Normalize();
            float x = (a * a - c * c + d * d) / (2 * d), y = Mathf.Sqrt(Mathf.Max(0, a * a - x * x)); var knee2 = hip + line * x + bend * y;
            b[0].rotation = Quaternion.FromToRotation(knee - hip, knee2 - hip) * b[0].rotation;
            b[1].rotation = Quaternion.FromToRotation(b[2].position - b[1].position, hip + line * d - b[1].position) * b[1].rotation;
            b[2].rotation = q;
        }
    }
}
