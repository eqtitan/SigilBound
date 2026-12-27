// The opening of a summon stone, from the tap on Summon to the light the heroes step out of (drawn in Client/Motion.Opening.cs,
// its sounds made to the same seconds by Tools~/audio/make_opening.py, which SummonAudioTests holds to these numbers).
//   rise    the stone comes up spinning, light starts to run through its veins
//   beats   one for each step the best hero is above Common: blue, purple, gold, red. So a Legendary shows before its hero does
//   crack   it stops with its face to us and the light breaks out, in six steps that come faster and faster
//   hush    everything holds its breath, dark and silent
//   burst   shards and a shock wave; the cards come up out of the light a moment later
// Plain arithmetic in seconds, checked in Tests~/UiMotionTests.cs. A tap at any moment goes to the result.
using System;

namespace Sigilbound.Core
{
    public static class StoneOpening
    {
        public const float RiseSecs = 0.5f, SpinSecs = 0.45f, BeatSecs = 0.42f, CrackSecs = 0.6f, HushSecs = 0.2f, HushStep = 0.05f, ShowSecs = 0.4f;
        public const float BlastSecs = 1.7f;     // how long pieces and sparks still fly, behind the cards too
        public const int MaxSteps = 4;
        // Colour steps above Common: Rare 1, Epic 2, Legendary 3, Mythical 4.
        public static int Steps(Rarity best) => Math.Max(0, Math.Min(MaxSteps, (int)best));
        public static float BeatAt(int k) => RiseSecs + 0.35f + (k - 1) * BeatSecs;
        public static float CrackAt(int steps) => RiseSecs + SpinSecs + steps * BeatSecs;
        public static float HushAt(int steps) => CrackAt(steps) + CrackSecs;
        public static float BurstAt(int steps) => HushAt(steps) + HushSecs + steps * HushStep;
        // When the dialog comes up out of the light and the cards start to turn.
        public static float OpenAt(int steps) => BurstAt(steps) + ShowSecs;

        // How many beats have struck by t.
        public static int Beats(float t, int steps) { int k = 0; while (k < steps && t >= BeatAt(k + 1)) k++; return k; }

        // ---------- the stone's pictures: Resources/Skin/summon/shard_NAME_open.png, made by Tools~/skin/shard_stones.py --sheet ----------
        // 6 by 6 cells of 340 px in 2048, from the top left: 24 steps of one turn (the first faces us), 6 of the front breaking
        // open, 6 loose shards. shard_NAME_flare.png has the same cells at half the size: the light to lay over them.
        public const int SpinCells = 24, CrackCells = 6, ShardCells = 6, Cols = 6; const float CellUv = 340f / 2048f;
        public static Box Cell(int i) => new Box(i % Cols * CellUv, 1 - (i / Cols + 1) * CellUv, CellUv, CellUv);   // y up, as textures count
        // Where the turn stands, in cells: it starts and ends with the face to us, and the rarer the hero the more it spins.
        public static int Turns(int steps) => 1 + (steps + 1) / 2;
        public static float Turn(float t, int steps) => SpinCells * Turns(steps) * UiMotion.Smooth(t / CrackAt(steps));
        // Which step of the cracks shows: -1 before the first. Each comes sooner after the last.
        public static float CrackStepAt(int i) => CrackSecs * (1 - (1 - i / 6f) * (1 - i / 6f)) * 0.94f;
        public static int CrackStep(float t, int steps)
        {
            float u = t - CrackAt(steps); int k = -1;
            while (k < CrackCells - 1 && u >= CrackStepAt(k + 1)) k++;
            return k;
        }
        // How hard the light in the stone burns, 0 to 1: it climbs with every beat, holds back in the hush, and is all there at the burst.
        public static float Heat(float t, int steps)
        {
            float climb = UiMotion.Clamp01(t / HushAt(steps)), h = 0.15f + 0.85f * climb * climb;
            for (int k = 1; k <= steps; k++) if (t >= BeatAt(k)) h += 0.45f * (1 - UiMotion.Clamp01((t - BeatAt(k)) / 0.35f));
            return Math.Min(1, h) * (1 - 0.45f * Hush(t, steps));
        }
        // How deep the held breath is, 0 to 1.
        public static float Hush(float t, int steps) => t >= BurstAt(steps) ? 0 : UiMotion.Smooth((t - HushAt(steps)) / 0.1f);

        // ---------- the pieces ----------
        public static int Pieces(int steps, bool low) => (low ? 12 : 22) + steps * (low ? 2 : 5);
        public static int Sparks(int steps, bool low) => (low ? 14 : 34) + steps * (low ? 4 : 12);
        // How far a piece has flown after u seconds, in shares of its reach: fast out of the burst, then held back by the air.
        public static float Flight(float u) => 1 - (float)Math.Exp(-3.4f * u);
    }
}
