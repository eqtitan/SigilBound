// Face expressions for heroes with a face rig (PLAN step 154 tool 2; MODEL_STANDARD section 9 "Face"; the animation
// standard's 2.6). Tools~/models/face-rig.mjs adds four blend shapes to a hero's GLB: Blink, JawOpen, Smile, Frown.
// This is the engine-free part: what each expression sets and when the idle blinks fall, so the timing is testable.
// Client/FaceRig.cs applies the weights to the hero's SkinnedMeshRenderer (and does nothing for a hero without a rig).
//   Neutral  idle blinks every 3-6 s (a 0.18 s blink: 0.06 s closing, 0.03 s shut, 0.09 s opening)
//   Pain     on a hit: frown, eyes squeezed half shut, jaw a little open; 0.45 s, then back to neutral
//   Cheer    on victory: smile, jaw open; held
//   Dead     on death: eyes closed, jaw slack; held, no blinks
using System;

namespace Sigilbound.Core
{
    public enum FaceExpression { Neutral, Pain, Cheer, Dead }

    public sealed class FaceExpressions
    {
        public static readonly string[] Shapes = { "Blink", "JawOpen", "Smile", "Frown" };
        public const float BlinkMin = 3f, BlinkMax = 6f, BlinkClose = 0.06f, BlinkShut = 0.03f, BlinkOpen = 0.09f;
        public const float PainSeconds = 0.45f, Fade = 0.08f;

        // Shape weights (0..1, order of Shapes) of each expression without a blink.
        public static float[] Target(FaceExpression e)
        {
            switch (e)
            {
                case FaceExpression.Pain: return new[] { 0.55f, 0.25f, 0f, 0.85f };
                case FaceExpression.Cheer: return new[] { 0f, 0.45f, 1f, 0f };
                case FaceExpression.Dead: return new[] { 1f, 0.15f, 0f, 0f };
                default: return new[] { 0f, 0f, 0f, 0f };
            }
        }

        readonly Random _rng;
        FaceExpression _expr = FaceExpression.Neutral, _from = FaceExpression.Neutral;
        float _t, _exprAt, _exprUntil = -1f, _blinkAt;
        public FaceExpression Current => _expr;
        public float NextBlinkAt => _blinkAt;
        public float Time => _t;

        public FaceExpressions(int seed)
        {
            _rng = new Random(seed);
            _blinkAt = NextInterval();
        }

        float NextInterval() => BlinkMin + (float)_rng.NextDouble() * (BlinkMax - BlinkMin);

        // seconds <= 0: held until the next Set. Dead is always held.
        public void Set(FaceExpression e, float seconds = 0f)
        {
            _from = _expr; _expr = e; _exprAt = _t;
            _exprUntil = e == FaceExpression.Dead || seconds <= 0f ? -1f : _t + seconds;
        }

        // Advances the clock and writes the four weights (0..1) into w.
        public void Step(float dt, float[] w)
        {
            _t += Math.Max(0f, dt);
            if (_exprUntil >= 0f && _t >= _exprUntil) Set(FaceExpression.Neutral);
            float k = Math.Min(1f, (_t - _exprAt) / Fade);
            var a = Target(_from); var b = Target(_expr);
            for (int i = 0; i < 4; i++) w[i] = a[i] + (b[i] - a[i]) * k;
            if (_expr == FaceExpression.Dead) return;
            // idle blink (also in Pain/Cheer: it adds to the squeeze, capped at fully shut)
            if (_t >= _blinkAt + BlinkClose + BlinkShut + BlinkOpen) _blinkAt = _t + NextInterval();
            float bt = _t - _blinkAt, blink = 0f;
            if (bt >= 0f)
            {
                if (bt < BlinkClose) blink = bt / BlinkClose;
                else if (bt < BlinkClose + BlinkShut) blink = 1f;
                else blink = Math.Max(0f, 1f - (bt - BlinkClose - BlinkShut) / BlinkOpen);
            }
            w[0] = Math.Min(1f, Math.Max(w[0], blink));
        }
    }
}
