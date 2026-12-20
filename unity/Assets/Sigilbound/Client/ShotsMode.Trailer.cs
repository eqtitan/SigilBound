// The trailer clips (-sbShots=<dir> -sbShotsTrailer): the raw footage for the 30 s Google Play trailer, shot by shot
// as docs/sigilbound/store/TRAILER.md lists it (clip names T2..T7 match its storyboard; T1 and T8 are stills). Run in the store-look Windows
// player on a real GPU (tools/store-shots.ps1 -Trailer). Each clip is a numbered JPEG sequence at a fixed 30 fps
// (Time.captureFramerate: game time advances exactly 1/30 s per captured frame, so playback is smooth however slow
// the capture), in <dir>/clips/<name>/00000.jpg..., plus a small preview. No sound is captured: the edit lays the
// game's own music under it (TRAILER.md, music cues). Same seeded late-game save and hidden hints as the store tour.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        static bool TrailerArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsTrailer");
        public const int TrailerFps = 30;

        IEnumerator TrailerTour()
        {
            PinTier(TierArg("Ultra"), "trailer clips");
            var team = StoreSetup();
            // Summon reveal: only these heroes may be the Legendary the clip shows (-sbStoreApproved=a,b,...; empty = any,
            // and the clip is marked for review in shots.log).
            var approved = (ArgValue("-sbStoreApproved=") ?? "").Split(',').Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).ToArray();

            Go(ScreenId.Intro);
            yield return new WaitForSecondsRealtime(8f);   // models, arena and fonts settle

            // T1 (title card) and T8 (end card) are stills made in the edit from the feature graphic (TRAILER.md).

            // T2 A lair reveal fly-in: the Leaning Bell Tower, from the first frame of the battle.
            BattleController.ForgetLairReveals();
            Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            G.S.settings.auto = true; G.S.settings.speed = 1;   // auto: the fight is moving when the reveal settles
            yield return Clip("T2-lair", 6f, () => Battle.Begin(BattleSpec.ForStage(4 * GameData.StagesPerChapter + GameData.StagesPerChapter - 1)));
            Battle.End(ScreenId.Home);

            // T3 Battle beats: the Crown boss stage on auto (element hits, WEAK/CRIT numbers, an ultimate, a Break).
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(BattleSpec.ForStage(6 * GameData.StagesPerChapter + 5));
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Clip("T3-battle", 12f);
            if (Battle.InProgress) Battle.End(ScreenId.Home);

            // T4 The summon reveal: one Radiant shard with the pity at 9, so the pull is a Legendary.
            CloseModal(); Go(ScreenId.Summon); yield return new WaitForSecondsRealtime(1.5f);
            for (int attempt = 1; attempt <= 6; attempt++)
            {
                G.S.shardRadiant = Math.Max(G.S.shardRadiant, 1); G.S.pityRadiant = GameData.ShardPity(GameData.Shard.Radiant) - 1;
                int before = G.S.heroes.Count;
                string name = attempt == 1 ? "T4-summon" : $"T4-summon-try{attempt}";
                yield return Clip(name, 4f, () => DoSummon(GameData.Shard.Radiant, 1));
                var got = G.S.heroes.Count > before ? G.S.heroes[G.S.heroes.Count - 1].id : null;
                bool ok = approved.Length == 0 || (got != null && approved.Contains(got));
                ShotLog($"SBTRAILER {name}: summoned {got ?? "nothing"}{(approved.Length == 0 ? " (no approved list: review it)" : ok ? " (approved)" : " (not approved: retrying)")}");
                CloseModal();
                if (got != null && !team.Contains(got)) G.S.heroes.RemoveAll(h => h.id == got && !G.S.team.Contains(h.uid));
                if (ok) break;
                yield return new WaitForSecondsRealtime(0.5f);
            }

            // T5 The Titan: the knuckle-walk arrival, then its first moves (practice: no rewards).
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            G.S.settings.auto = true; G.S.settings.speed = 1;
            yield return Clip("T5-titan", 14f, () => Battle.Begin(BattleSpec.TitanPractice()));
            if (Battle.InProgress) Battle.End(ScreenId.Home);

            // T6 Hard mode by night (b-roll).
            SkySun.FixedUtc = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc); SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "trailer-night";
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            Battle.Begin(BattleSpec.ForHard(HardNightStage));
            yield return new WaitForSecondsRealtime(3.5f);
            yield return Clip("T6-night", 5f);
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null;

            // T7 Victory with "New best!": 1-1 at 3x, then the result screen as it opens.
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            G.S.settings.auto = true; G.S.settings.speed = 3;
            Battle.Begin(BattleSpec.ForStage(0));
            float until = Time.realtimeSinceStartup + 120f;
            while (Battle.InProgress && Time.realtimeSinceStartup < until) yield return null;
            yield return Clip("T7-victory", 4f);
            CloseModal(); G.S.settings.speed = 1;

            ShotNoHints = false;
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // Records `seconds` of game time as a JPEG sequence at TrailerFps; `start` runs on the clip's first frame. The review
        // videos (ShotsMode.Video.cs) record into their own folder (`root`) and move the camera before each frame (`each`).
        IEnumerator Clip(string name, float seconds, Action start = null, string root = "clips", Action<int> each = null)
        {
            var dir = Path.Combine(_shotDir, root, name);
            Directory.CreateDirectory(dir);
            int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * TrailerFps));
            int keepCapture = Time.captureFramerate;
            Time.captureFramerate = TrailerFps;
            ShotLog($"SBTRAILER clip {name} {frames} frames at {TrailerFps} fps");
            try { start?.Invoke(); }
            catch (Exception e) { ShotLog($"SBTRAILER {name} start failed: {e.Message}"); }
            for (int i = 0; i < frames; i++)
            {
                each?.Invoke(i);
                yield return null;
                yield return new WaitForEndOfFrame();
                if (i == 0) _cueFrame0 = Time.frameCount;   // time 0 of a review video's cue sheet (ShotsMode.Video.cs)
                MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();   // never counted by SBBUDGET (L412)
                try { File.WriteAllBytes(Path.Combine(dir, $"{i:00000}.jpg"), tex.EncodeToJPG(92)); }
                finally { Destroy(tex); }
            }
            Time.captureFramerate = keepCapture;
            _shotCount++;
            ShotLog($"saved clip {dir}");
        }
    }
}
