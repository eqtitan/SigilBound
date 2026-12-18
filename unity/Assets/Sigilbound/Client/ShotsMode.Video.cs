// Review videos (-sbShots=<dir> -sbShotsVideo; CI: linux-preview's "Review videos" step, run when the dispatch sets
// clip_heroes or capture_scene; docs/sigilbound/studio/PROOFS.md). Owner decision 2026-12-18: a review sheet is a short
// video and GIF from a real build, not a grid of frozen poses. Every clip is real-time playback at a fixed 30 steps per
// game second (Time.captureFramerate, through the trailer's Clip recorder): software GL under xvfb is slow and uneven, so a
// fixed step is the only true pacing (L042). Frames go to <dir>/video-frames/<name>/00000.jpg...; the workflow encodes each
// folder to video/<name>.mp4 and video/<name>.gif (tools/release/sheet-video.mjs encode) and drops the frames.
//   -sbClipHeroes=a,b   per hero (the first VideoHeroMax): <hero>_battle, the hero alone as the team in the look battle
//                       "day" (ClipLookPass's setup: stage 3-2 at New York noon, level 30, 5 stars), a seeded fight with a
//                       staged opening (StageOpening: a foe acts first, then the hero strikes, then its ult) recorded from
//                       HeroLead s for VideoSeconds s (SBVIDEO-COVER says how many strikes, ultimates and hits it held,
//                       L157); and <hero>_turntable, the hero alone in its idle on the same day-lit stage 3-2 arena under
//                       the battle light (TurntableBackdrop), the camera once round.
//   -sbCapture=<items>  named captures (the workflow's capture_scene): items split by ';', each "<id>" or
//                       "<id>:key=value,key=value", looked up in Captures (day, forge, arena for now; the team is the clip
//                       heroes, else the starters), recorded as video-frames/scene_<id>[_<stage>]. A new sheet item (effects,
//                       the Titan, Hell's Puzzle) is one more Captures entry. Common keys: seconds, lead, seed, tier
//                       (Low|Medium|High|Ultra), gif (the GIF width the encoder uses, default 480), name. The screen size is
//                       the player's: CI runs the captures in a second player at the first item's size= (default
//                       1280x720), with -sbVideoNoHeroes so the clip heroes are only their team.
// Sound (phase 3, L409): CI has no audio device and the mixer runs in wall time while the video steps fixed game time, so
// nothing is recorded live. Instead every effect a battle clip plays is logged (Sound.CueLog: file, volume, pitch, pan) at
// its frame, into video-frames/<name>/cues.txt, and the encoder mixes those files from Resources/Audio offline.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        static bool VideoArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsVideo");
        public const int VideoSeconds = 5, VideoHeroMax = 7, VideoSeed = 20261218;
        public const float VideoLead = 4f;
        // The hero clips' lead: the battle loop waits 0.5 s before its first actor, so 0.3 s shows the idle, then the
        // staged foe's wind-up, its hit on the hero, the hero's strike and (time allowing) its ult inside the 5 s.
        public const float HeroLead = 0.3f;   // game seconds into the fight before recording: the battle intro has settled
        const string VideoRoot = "video-frames";

        // A capture: what it records into video-frames/<name>, from its key=value args, with this team (clip heroes or starters).
        delegate IEnumerator Capture(App app, string name, Dictionary<string, string> args, List<string> team);
        // The capture registry (-sbCapture; the workflow's capture_scene). Battle-scenes' later items go here.
        static readonly Dictionary<string, Capture> Captures = new Dictionary<string, Capture>
        {
            ["day"] = (app, name, a, team) => app.VideoBattle(name, team, LookSpec("day"), a),
            ["forge"] = (app, name, a, team) => app.VideoBattle(name, team, LookSpec("forge"), a),
            // arena:stage=04-6[,tier=Low][,seed=N][,lead=1][,reveal=1]: a campaign stop (chapter-stop, 1-based) from the battle
            // camera on its opening wave, recorded from `lead` s (default 1) after the battle starts; reveal=1 plays the lair reveal.
            ["arena"] = (app, name, a, team) =>
            {
                int stage = StageOf(Arg(a, "stage", "01-1"));
                if (stage < 0) { app.ShotLog($"SBVIDEO {name}: stage must be chapter-stop like 04-6"); return Nothing(); }
                if (Arg(a, "reveal", "0") == "1") BattleController.ForgetLairReveals();
                if (!a.ContainsKey("lead")) a["lead"] = "1";
                return app.VideoBattle(name, team, BattleSpec.ForStage(stage), a);
            },
        };
        static IEnumerator Nothing() { yield break; }

        // The cue sheet of the clip being recorded: (frame, file, volume, pitch, pan) per effect, from StartCues to WriteCues.
        List<(int frame, string file, float vol, float pitch, float pan)> _cues;
        int _cueFrame0 = -1;   // Time.frameCount of the clip's frame 0 (set by Clip)
        // Starts logging every effect (Sound.CueLog). Call it before the action starts, so a cue that begins before the
        // clip's first frame is kept with a negative time (the encoder starts it part-way through).
        void StartCues()
        {
            _cues = new List<(int, string, float, float, float)>(); _cueFrame0 = -1;
            Sound.CueLog = (file, vol, pitch, pan) => _cues?.Add((Time.frameCount, file, vol, pitch, pan));
        }
        // Stops logging and writes video-frames/<name>/cues.txt: "time file volume pitch pan" per line, time in seconds of
        // fixed game time from the clip's frame 0 (frame N = N / TrailerFps). Music and ambience beds are not in it.
        void WriteCues(string name, float seconds)
        {
            Sound.CueLog = null;
            var cues = _cues; _cues = null;
            if (cues == null) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new List<string> { $"# review-video cue sheet (ShotsMode.Video.cs): time_s file volume pitch pan; fps={TrailerFps} seconds={seconds.ToString("0.###", inv)} frame0={_cueFrame0} audio=Resources/Audio/<file>.ogg" };
            foreach (var c in cues)
                lines.Add(string.Join("\t", ((c.frame - _cueFrame0) / (float)TrailerFps).ToString("0.000", inv), c.file, c.vol.ToString("0.0000", inv), c.pitch.ToString("0.0000", inv), c.pan.ToString("0.000", inv)));
            try { System.IO.File.WriteAllLines(System.IO.Path.Combine(_shotDir, VideoRoot, name, "cues.txt"), lines); } catch (Exception) { }
            ShotLog($"SBVIDEO-CUES {name} {cues.Count} effects ({cues.Count(c => c.frame < _cueFrame0)} before frame 0)");
        }
        static string Arg(Dictionary<string, string> a, string key, string fallback) => a.TryGetValue(key, out var v) && v.Length > 0 ? v : fallback;
        static float ArgF(Dictionary<string, string> a, string key, float fallback) => float.TryParse(Arg(a, key, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : fallback;
        // "04-6" -> chapter 4, stop 6 -> stage index 23; -1 when it is not a campaign stop.
        public static int StageOf(string id)
        {
            var p = id.Split('-');
            if (p.Length != 2 || !int.TryParse(p[0], out int ch) || !int.TryParse(p[1], out int stop)) return -1;
            int s = (ch - 1) * GameData.StagesPerChapter + stop - 1;
            return ch >= 1 && stop >= 1 && stop <= GameData.StagesPerChapter && s < GameData.TotalStages ? s : -1;
        }
        // "arena:stage=04-6,tier=Low;day" -> [("arena", {stage, tier}), ("day", {})].
        public static List<(string id, Dictionary<string, string> args)> ParseCaptures(string spec)
        {
            var list = new List<(string, Dictionary<string, string>)>();
            foreach (var item in (spec ?? "").Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                int c = item.IndexOf(':');
                var args = new Dictionary<string, string>();
                if (c > 0)
                    foreach (var kv in item.Substring(c + 1).Split(',').Where(x => x.Contains('=')))
                        args[kv.Substring(0, kv.IndexOf('=')).Trim()] = kv.Substring(kv.IndexOf('=') + 1).Trim();
                list.Add((c > 0 ? item.Substring(0, c) : item, args));
            }
            return list;
        }

        static List<string> VideoArgList(string prefix) => Environment.GetCommandLineArgs().Where(a => a.StartsWith(prefix, StringComparison.Ordinal))
            .SelectMany(a => a.Substring(prefix.Length).Split(',')).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();

        IEnumerator VideoTour()
        {
            float t0 = Time.realtimeSinceStartup;
            var known = VideoArgList("-sbClipHeroes=").Where(id => id != "titan" && GameData.Hero(id) != null).ToList();
            // Capped so the videos stay under about 10 minutes of the proof: proof run 50386323860 (leofric, ilsabet; staged fight,
            // day turntable, sound) measured about 68 s a hero with its encode after an 18 s player start, so 7 heroes are about
            // 8 minutes; the rest are logged.
            var heroes = known.Take(VideoHeroMax).ToList();
            if (known.Count > heroes.Count) ShotLog($"SBVIDEO skipped (over the {VideoHeroMax}-hero video cap): {string.Join(",", known.Skip(VideoHeroMax))}");
            var captures = ParseCaptures(Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("-sbCapture=", StringComparison.Ordinal))?.Substring(11));
            ShotLog($"SBVIDEO heroes={string.Join(",", heroes)} captures={string.Join(";", captures.Select(c => c.id))} fps={TrailerFps} seconds={VideoSeconds} lead={VideoLead:0.0} screen={UnityEngine.Screen.width}x{UnityEngine.Screen.height}");
            FixLookSky();
            int clips = 0;
            // -sbVideoNoHeroes: the clip heroes are only the captures' team (CI's second run, at the captures' screen size)
            bool heroClips = !Environment.GetCommandLineArgs().Contains("-sbVideoNoHeroes");
            foreach (var id in heroClips ? heroes : new List<string>())
            {
                yield return VideoBattle($"{id}_battle", new List<string> { id }, LookSpec("day"), new Dictionary<string, string> { ["staged"] = "1", ["lead"] = HeroLead.ToString(System.Globalization.CultureInfo.InvariantCulture) }); clips++;
                yield return VideoTurntable(id); clips++;
                ShotLog($"SBVIDEO {id} done at {Time.realtimeSinceStartup - t0:0} s");
            }
            var team = heroes.Take(4).ToList();
            var names = new HashSet<string>();
            foreach (var (cid, args) in captures)
            {
                if (!Captures.TryGetValue(cid, out var capture)) { ShotLog($"SBVIDEO capture {cid}: unknown (known: {string.Join(", ", Captures.Keys)})"); continue; }
                string name = "scene_" + Arg(args, "name", cid + (args.TryGetValue("stage", out var st) ? "_" + st : ""));
                for (int n = 2; !names.Add(name); n++) name = $"{name}_{n}";
                string tier = Arg(args, "tier", "");
                if (tier.Length > 0 && Array.IndexOf(Quality.Tiers, tier) < 0) { ShotLog($"SBVIDEO {name}: tier {tier} is not one of {string.Join("|", Quality.Tiers)}; kept the tour's"); tier = ""; }
                if (tier.Length > 0) PinTier(tier, $"capture {name}");
                yield return capture(this, name, args, team); clips++;
                if (tier.Length > 0) PinTier(TierArg("High"), "captures");
            }
            UnfixLookSky();
            ShotLog($"SBVIDEO-DONE clips={clips} took {Time.realtimeSinceStartup - t0:0} s");
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // One battle from the battle camera with its UI: a warm-up fight loads every model, then the same seeded fight starts
        // again at fixed game time from its first frame (BeatSegment's way), so main and a branch play the same fight.
        // Keys: seconds (default VideoSeconds), lead (game seconds before recording, default VideoLead), seed, gif, reveal,
        // staged (1 = StageOpening on the recorded fight).
        IEnumerator VideoBattle(string name, List<string> team, BattleSpec spec, Dictionary<string, string> args)
        {
            args ??= new Dictionary<string, string>();
            float seconds = ArgF(args, "seconds", VideoSeconds), lead = ArgF(args, "lead", VideoLead);
            int seed = int.TryParse(Arg(args, "seed", ""), out var sd) ? sd : VideoSeed;
            ShotLog($"SBVIDEO {name} seconds={seconds:0.0} lead={lead:0.0} seed={seed} team={string.Join(",", team)}");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: never inherit a running battle
            Game Fresh()
            {
                var g = new Game(new SaveData(), seed: seed);
                g.StartWith(GameData.Starters[0]);
                LookTeam(g, team.Count > 0 ? team : g.S.team.Select(uid => g.S.heroes.First(h => h.uid == uid).id).ToList());
                return g;
            }
            G = Fresh(); CloseModal(); Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1f);
            if (spec.Mode == BattleMode.Stage) HeroModels.Preload(Game.StageWaves(spec.Stage).SelectMany(w => w).Select(e => (e.Template.Id, e.El, false, true)).ToList());
            Battle.Begin(spec);
            if (!Battle.InProgress) { ShotLog($"SBVIDEO {name}: the battle did not start"); yield break; }
            float wait = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < wait && !(Battle.Views.Any() && Battle.Views.All(v => v == null || v.Hero != null))) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            Battle.End(ScreenId.Home);
            yield return null;
            G = Fresh(); CloseModal(); Go(ScreenId.Home);
            yield return null;
            var beats = new List<string>();
            UnityEngine.Random.InitState(seed);
            BattleController.Beat = s => beats.Add(s);
            Time.captureFramerate = TrailerFps;
            // reveal=1: the warm-up fight played the lair reveal; the recorded one plays it again
            if (Arg(args, "reveal", "0") == "1") BattleController.ForgetLairReveals();
            StartCues();
            try
            {
                Battle.Begin(spec);
                // before the battle loop's first actor (it waits 0.5 s after Begin), so the staged order is the one played
                if (Arg(args, "staged", "0") == "1") ShotLog($"SBVIDEO {name} {StageOpening(Battle.Engine)}");
                for (int f = 0; f < lead * TrailerFps && Battle.InProgress; f++) yield return null;
                beats.Clear();
                yield return Clip(name, seconds, null, VideoRoot);
                WriteCues(name, seconds);
                EncodeHints(name, args);
            }
            finally
            {
                Sound.CueLog = null; _cues = null;
                BattleController.Beat = null; Time.captureFramerate = 0;
                if (Battle.InProgress) Battle.End(ScreenId.Home);
            }
            // What the clip held, per team hero (L157: a recording states what it must cover): strike = its own blow,
            // ult = its ultimate, hit = a blow landing on it. A clip missing one is marked PARTIAL, not failed.
            foreach (var id in G.S.team.Select(uid => G.S.heroes.First(h => h.uid == uid).id))
            {
                int strike = beats.Count(b => b.StartsWith($"contact {id} ", StringComparison.Ordinal) && b.Contains(" ult=0"));
                int ult = beats.Count(b => b.StartsWith($"contact {id} ", StringComparison.Ordinal) && b.Contains(" ult=1"));
                int hit = beats.Count(b => b.StartsWith($"cue {id} ", StringComparison.Ordinal));
                ShotLog($"SBVIDEO-COVER {name} {id} strike={strike} ult={ult} hit={hit}{(strike == 0 || ult == 0 || hit == 0 ? " PARTIAL" : "")}");
            }
        }

        // A staged opening for a one-hero review clip (capture-only: the engine's units for this fight, no game rule changed).
        // Turn order is by turn meter (Core Battle.NextActor: the fullest meter over TmFull acts; acting sets it to 0), so:
        // the first foe of the opening wave starts over full and acts first (a hit taken), the hero starts just under it
        // and acts second; its skills 2 and 3 wait (cooldowns tick at the start of its turn), so that turn is its basic
        // strike and its next one can be the ult. The foes are slowed to a third of the hero's speed (a weak, slow group),
        // so the hero's second turn comes before theirs. Same seed, same order in every build.
        static string StageOpening(Sigilbound.Core.Battle b)
        {
            var hero = b?.Allies.FirstOrDefault(u => u.Alive);
            var foes = b?.Enemies.Where(u => u.Alive).ToList();
            if (hero == null || foes == null || foes.Count == 0) return "staged: no hero or no foes (left as played)";
            foreach (var u in b.Units) u.Tm = 0;
            foes[0].Tm = Sigilbound.Core.Battle.TmFull + 200;
            hero.Tm = Sigilbound.Core.Battle.TmFull + 100;
            for (int i = 1; i < hero.Cds.Length; i++) hero.Cds[i] = i == 2 ? 2 : 3;
            foreach (var f in foes) f.Spd = Math.Min(f.Spd, hero.Spd / 3);
            return $"staged: first {foes[0].Template.Id}, then {hero.Template.Id} (basic, then ult); {foes.Count} foes at spd<={hero.Spd / 3:0.#}";
        }

        // The turntable's backdrop: the arena the day look battle builds (BattleController.Begin's Build + BrightenBattle for
        // LookSpec("day")), called directly with nothing changed in them. Returns the battle field's centre.
        static int TurntableStage => 2 * GameData.StagesPerChapter + 1;
        Vector3 TurntableBackdrop()
        {
            int st = TurntableStage;
            Arena.Build(Mathf.Min(Game.ChapterOf(st), GameData.Chapters.Length - 1), false, Game.IsBossStage(st), st % GameData.StagesPerChapter, false);
            Arena.BrightenBattle(false);
            return Arena.ToUnity(BattleLayout.Centre);
        }

        // What the CI encoder should do with this clip (tools/release/sheet-video.mjs reads video-frames/<name>/encode.json).
        void EncodeHints(string name, Dictionary<string, string> args)
        {
            if (args == null || !args.TryGetValue("gif", out var gif) || !int.TryParse(gif, out int w) || w < 64) return;
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(_shotDir, VideoRoot, name, "encode.json"), $"{{\"gifWidth\": {w}}}"); } catch (Exception) { }
        }

        // The hero alone (no UI) playing its idle in real time while the camera goes once round it at the clip check's height
        // and distance, on the day look battle's own arena: stage 3-2 at New York noon (FixLookSky) under the battle light
        // (Arena.BrightenBattle), exactly as that fight is lit in play, so colours read true. The Home backdrop it used
        // before was the last chapter's (LookTeam clears every stage), moonlit and dark (proof run 50370600082).
        IEnumerator VideoTurntable(string id)
        {
            var def = GameData.Hero(id);
            string name = $"{id}_turntable";
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            CloseModal();
            _shotLineup = new List<string>(); _shotNoUi = true; _lineupKey = "";
            Go(ScreenId.Home);
            var centre = TurntableBackdrop();
            ShotLog($"SBVIDEO {name} backdrop=day-look stage {TurntableStage / GameData.StagesPerChapter + 1}-{TurntableStage % GameData.StagesPerChapter + 1} arena, sky {SkySun.FixedName ?? "live"}, battle light, mood={Arena.Light?.Mood} sun={(Arena.Sun != null ? Arena.Sun.intensity : 0):0.00} amb={RenderSettings.ambientLight.grayscale:0.000}");
            yield return new WaitForSecondsRealtime(0.5f);
            var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, centre, 0f, 1f);
            float wait = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
            if (v == null || v.Hero == null) { ShotLog($"SBVIDEO {name}: model did not load"); if (v) Destroy(v.gameObject); yield break; }
            var m = v.Hero;
            var idle = m.Style.Idle ?? m.Style.Ready;
            if (idle != null) m.Play(idle, loop: true);
            yield return new WaitForSecondsRealtime(0.5f);
            const float H = 2.3f;
            var look = centre + new Vector3(0, H * 0.45f, 0);
            float dist = H * 1.9f, el = 18f * Mathf.Deg2Rad, frames = VideoSeconds * TrailerFps;
            yield return Clip(name, VideoSeconds, null, VideoRoot, i =>
            {
                float az = (55f + 360f * i / frames) * Mathf.Deg2Rad;   // from the clip check's front (55 degrees round)
                Arena.Override(look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist, look, 34f, 1f);
            });
            Arena.ClearOverride();
            Arena.RestoreLight();
            Destroy(v.gameObject);
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }
    }
}
