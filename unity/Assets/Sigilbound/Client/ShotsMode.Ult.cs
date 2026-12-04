// The ultimates and effects tour (stage C and F, owner review 2026-12-02), part of the main screenshot tour unless
// -sbShotsNoUlt is given. Every case is played twice in this same build, first with FxLook.Before (the pre-stage-C/F Hollows
// and effects) and then with the new look, from the same seed at a fixed 30 steps per game second, so the two recordings are
// frame-matched before/after (L096). Throwaway saves, nothing written.
//   - each hero below leads a solo team into stage 1-2 (Hollow enemies) and casts its ultimate on its first ready turn
//     (BattleController.ForceUlt). The fight runs at 3x until that turn starts, then at 1x (the same in both looks, so the
//     frames still match); every 3rd frame from that turn to 3.4 s later: ults/<hero>-<look>/f-<n>.jpg (640x360), and full-size
//     ults/<hero>-<look>-start.jpg (the Hollows before the cast), -contact.jpg (3 frames after the contact), -late.jpg (36
//     frames after: the burst gone) and -gone.jpg (66 frames after: a killed Hollow has faded away, nothing lying about)
//   - two warm-up fights first (all the cases' heroes, ultimates cast, not recorded): build 47252136329's "before" runs came
//     first for each hero and its ultimate clip was not loaded yet (it played Spell_Simple_Idle_Loop), so the pair's frames
//     did not match; now both looks play the same clips
//   - the Titan practice fight at the same 30 steps per game second, both looks: ults/titan-<look>.jpg, shot TitanShotAfter
//     game frames after the fight's first turn starts. Build 47267153080 shot 180 frames after Begin, but the Titan's intro
//     cinematic runs on real time (unscaledDeltaTime), so the two looks were at different camera moments (the face in one,
//     the sky in the other). The first turn only starts once the intro is over, so from there the frames match.
// Log lines: "SBULT <frame> act|contact|ultfx|cue ..." (BattleController.Beat) and "SBULT-CASE hero=.. look=.. el=.. act=..
// contact=.. ultfx=.. first=.." per case; tools/unity-smoke-check.sh fails an "after" case whose burst lands more than one
// frame after its contact, or that shows no burst at all.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        public const int UltFps = 30, UltSeed = 20261203, TitanShotAfter = 20;
        // The four ultimates the owner saw nothing of, one more per element, and a support ultimate (no contact, onFoe off).
        public static readonly string[] UltCases = { "lumen", "vex", "ulfgar", "morwenna", "ignis", "azura", "seraphine" };
        static bool NoUltArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsNoUlt");

        IEnumerator UltTour()
        {
            var real = G; var keepSpeed = real.S.settings.speed; var keepAuto = real.S.settings.auto; bool keepNoSave = NoSave;
            string dir = Path.Combine(_shotDir, "ults"); Directory.CreateDirectory(dir);
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: a running fight's loop would act in ours too
            int stage = 1;
            Game Fresh(string hero)
            {
                var g = new Game(new SaveData(), seed: UltSeed);
                g.StartWith(GameData.Starters[0]);
                g.S.team.Clear();
                var h = g.AddHero(hero); h.level = 40; h.stars = 4; g.S.team.Add(h.uid);
                g.S.settings.auto = true; g.S.settings.speed = 3; g.S.settings.autoReplay = false;   // 3x until the ultimate's turn
                return g;
            }
            NoSave = true; _shotLineup = null; _shotNoUi = false;
            // Load every model once (the cases' heroes and the stage's Hollows), so no case waits on a load mid-recording.
            HeroModels.Preload(UltCases.Select(id => (id, GameData.Hero(id).Element, false, false))
                .Concat(Game.StageWaves(stage).SelectMany(w => w).Select(e => (e.Template.Id, e.El, false, true))).ToList());
            yield return new WaitForSecondsRealtime(8f);
            var small = new Texture2D(640, 360, TextureFormat.RGB24, false);
            try
            {
                // Warm-up: every case hero fights once with its ultimate (AiChoose casts it first), so models and clips are cached.
                for (int b = 0; b < UltCases.Length; b += 4)
                {
                    var g = Fresh(UltCases[b]); g.S.team.Clear();
                    foreach (var id in UltCases.Skip(b).Take(4)) { var h = g.AddHero(id); h.level = 40; h.stars = 4; g.S.team.Add(h.uid); }
                    G = g; _lineupKey = ""; CloseModal(); Go(ScreenId.Home);
                    yield return null;
                    Battle.Begin(BattleSpec.ForStage(stage));
                    float until = Time.realtimeSinceStartup + 40f;
                    while (Time.realtimeSinceStartup < until && !(Battle.Views.Any() && Battle.Views.All(v => v == null || v.Hero != null))) yield return null;
                    until = Time.realtimeSinceStartup + 8f;
                    while (Time.realtimeSinceStartup < until && Battle.InProgress) yield return null;
                    if (Battle.InProgress) Battle.End(ScreenId.Home);
                    yield return null;
                }
                ShotLog("SBULT warm-up done");
                foreach (var hero in UltCases)
                    foreach (bool before in new[] { true, false })
                    {
                        string look = before ? "before" : "after", tag = $"{hero}-{look}";
                        FxLook.Set(before);
                        G = Fresh(hero); _lineupKey = ""; CloseModal(); Go(ScreenId.Home);
                        yield return null;
                        string caseDir = Path.Combine(dir, tag); Directory.CreateDirectory(caseDir);
                        int frame0 = 0, act = -1, contact = -1, firstFx = -1, nFx = 0; var lines = new List<string>();
                        Action<string> log = s =>
                        {
                            int f = Time.frameCount - frame0; string line = $"SBULT {f} {s}"; lines.Add(line); ShotLog(line);
                            var w = s.Split(' ');
                            if (w.Length > 1 && w[1] == hero)
                            {
                                if (w[0] == "act" && act < 0 && s.Contains("skill=2")) { act = f; G.S.settings.speed = 1; Time.timeScale = 1; }   // the cast at 1x
                                else if (w[0] == "contact" && contact < 0 && act >= 0) contact = f;
                            }
                            if (w[0] == "ultfx" && s.Contains("from=" + hero)) { nFx++; if (firstFx < 0) firstFx = f; }
                        };
                        UnityEngine.Random.InitState(UltSeed);
                        Time.captureFramerate = UltFps;
                        BattleController.Beat = log; BattleController.ForceUlt = hero;
                        frame0 = Time.frameCount;
                        Battle.Begin(BattleSpec.ForStage(stage));
                        // Wait (in game frames) for the hero's ultimate turn, at most 30 game seconds.
                        for (int f = 0; f < UltFps * 30 && act < 0 && Battle.InProgress; f++) yield return null;
                        if (act < 0) ShotLog($"SBULT-CASE hero={hero} look={look} no ultimate cast (battle {(Battle.InProgress ? "running" : "over")})");
                        else
                        {
                            for (int f = 0; f < UltFps * 34 / 10 && Battle.InProgress; f++)
                            {
                                yield return new WaitForEndOfFrame();
                                int now = Time.frameCount - frame0;
                                string full = f == 0 ? "start" : contact < 0 ? null : now == contact + 3 ? "contact" : now == contact + 36 ? "late" : now == contact + 66 ? "gone" : null;
                                if (full == null && f % 3 != 0) { yield return null; continue; }   // every 3rd frame (10 a second) plus the four stills
                                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                                try
                                {
                                    if (full != null) File.WriteAllBytes(Path.Combine(dir, $"{tag}-{full}.jpg"), tex.EncodeToJPG(90));
                                    var rt = RenderTexture.GetTemporary(640, 360, 0);
                                    Graphics.Blit(tex, rt);
                                    var prev = RenderTexture.active; RenderTexture.active = rt;
                                    small.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); small.Apply(false);
                                    RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                    File.WriteAllBytes(Path.Combine(caseDir, $"f-{f:000}.jpg"), small.EncodeToJPG(85));
                                }
                                finally { Destroy(tex); }
                                yield return null;
                            }
                        }
                        ShotLog($"SBULT-CASE hero={hero} look={look} el={GameData.Hero(hero).Element} act={act} contact={contact} ultfx={nFx} first={firstFx} tier={Quality.I?.TierName}");
                        try { File.WriteAllLines(Path.Combine(caseDir, "ult.log"), lines); } catch (Exception) { }
                        BattleController.Beat = null; BattleController.ForceUlt = null; Time.captureFramerate = 0;
                        if (Battle.InProgress) Battle.End(ScreenId.Home);
                        yield return null;
                    }
                // The Titan's cracks, both looks (the shader reads the same switch).
                foreach (bool before in new[] { true, false })
                {
                    FxLook.Set(before);
                    G = Fresh(UltCases[0]); _lineupKey = ""; CloseModal(); Go(ScreenId.Home);
                    yield return new WaitForSecondsRealtime(1f);
                    UnityEngine.Random.InitState(UltSeed); Time.captureFramerate = UltFps;
                    int turn = -1, tf0 = Time.frameCount;
                    BattleController.Beat = s => { if (turn < 0 && s.StartsWith("act ")) turn = Time.frameCount; };
                    Battle.Begin(BattleSpec.TitanPractice());
                    // the intro (real time) is over when the first turn starts; then the same game frame in both looks
                    float until = Time.realtimeSinceStartup + 40f;
                    while (turn < 0 && Battle.InProgress && Time.realtimeSinceStartup < until) yield return null;
                    for (int f = 0; f < TitanShotAfter && Battle.InProgress; f++) yield return null;
                    BattleController.Beat = null;
                    ShotLog($"SBULT titan {(before ? "before" : "after")} turn={(turn < 0 ? -1 : turn - tf0)} shot={Time.frameCount - tf0}");
                    yield return new WaitForEndOfFrame();
                    Time.captureFramerate = 0;
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(dir, $"titan-{(before ? "before" : "after")}.jpg"), tex.EncodeToJPG(90)); } finally { Destroy(tex); }
                    ShotLog($"SBULT titan {(before ? "before" : "after")} shot");
                    if (Battle.InProgress) Battle.End(ScreenId.Home);
                }
            }
            finally
            {
                FxLook.Set(false);
                BattleController.Beat = null; BattleController.ForceUlt = null; Time.captureFramerate = 0; Destroy(small);
                if (Battle.InProgress) Battle.End(ScreenId.Home);
                G = real; real.S.settings.speed = keepSpeed; real.S.settings.auto = keepAuto; NoSave = keepNoSave; _lineupKey = "";
                CloseModal(); Go(ScreenId.Home);
            }
            ShotLog($"SBULT-DONE bursts={SkillFx.UltHits}");
        }
    }
}
