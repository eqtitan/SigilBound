// Sound effects, ambience and music. Effects are true-stereo variant sets (Tools~/audio/make_real.py):
// CC0 recordings (Kenney Impact Sounds / RPG Audio / Sci-fi, sfx-kit; CREDITS.md) layered with modal
// metal synthesis, granular rattles and generated stereo reverbs. sfx_x.ogg, sfx_x_2.ogg ... are loaded
// as variants of one name and rotated without immediate repeats. A hit is two layers: the attacker's
// weapon (hit_<family>) and the defender's armour (armour_<class>, from Core.HeroArmour): plate clangs
// and rattles, mail jingles, leather slaps, cloth thuds. Each sound pans to where it happens on screen
// (PlayAt / PanOf). Ambience, music, crossfades, the music/ambience duck and positional scene loops live in Sound.Scene.cs.
// Volume sliders stay in the save (settings.sfxVol / musicVol, shared with the web save); music plays at
// 0.55 of its slider, ambience at 0.6 of the effects slider (the shared mixer: docs/sigilbound/audio/MIXER.md).
// Effects run through buses (Rules: voice and per-beat limits, priorities, pitch and volume jitter, the effects duck under
// ultimates); the files are levelled to AUDIO_STANDARD by Tools~/audio/sfx_fix.py and measured into
// Tools~/audio/sfx-loudness.csv, which Tests~/SfxLoudnessTests.cs checks.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class Sound : MonoBehaviour
    {
        public static Sound I;
        // Sound name the code plays -> file in Resources/Audio. Tests~ checks every name exists.
        // Legendary and Mythical ultimates: a signature of their own each (Core/UltAudio, Tools~/audio/make_hero_ults.py).
        static Sound() { foreach (var id in UltAudio.Heroes) Files["ult_" + id] = "sfx_ult_" + id; for (int k = 0; k < 6; k++) { Files["ash_wind_" + k] = "sfx_ash_wind_" + k; Files["ash_land_" + k] = "sfx_ash_land_" + k; } Files["ash_fin_0"] = "sfx_ash_fin_0"; Files["ash_fin_1"] = "sfx_ash_fin_1"; Files["ash_fin_2"] = "sfx_ash_fin_2"; for (int k = 0; k < 4; k++) Files["ash_say_" + k] = "sfx_ash_say_" + k; Files["hit_ash"] = "sfx_ash_hit"; foreach (var id in UltAudio.Transforms) Files["transform_" + id] = "sfx_transform_" + id; }
        public static readonly Dictionary<string, string> Files = new Dictionary<string, string>
        {
            ["hit"] = "sfx_hit_unarmed", ["crit"] = "sfx_crit", ["kill"] = "sfx_kill", ["swing"] = "sfx_swing_blade", ["cast"] = "sfx_hit_magic",
            ["heal"] = "sfx_heal", ["buff"] = "sfx_buff", ["victory"] = "level_up", ["coin"] = "coin",
            ["tap"] = "sfx_tap", ["confirm"] = "sfx_confirm", ["bigKill"] = "big_kill", ["hurt"] = "hurt", ["downed"] = "sfx_downed",
            ["legendary"] = "sfx_summon_legendary", ["epic"] = "sfx_summon_epic", ["rare"] = "sfx_summon_rare", ["reward"] = "sfx_reward",
            // summon reveals by rarity (Core/RevealAudio, Tools~/audio/make_summon.py); Sound.Reveal plays them
            ["reveal_common"] = "sfx_reveal_common", ["reveal_rare"] = "sfx_reveal_rare", ["reveal_epic"] = "sfx_reveal_epic",
            ["reveal_legendary"] = "sfx_reveal_legendary", ["reveal_mythical"] = "sfx_reveal_mythical",
            // the stone breaking open before it (Core/RevealAudio, Tools~/audio/make_opening.py): a build-up a rarity, and two bursts
            ["open_common"] = "sfx_open_common", ["open_rare"] = "sfx_open_rare", ["open_epic"] = "sfx_open_epic",
            ["open_legendary"] = "sfx_open_legendary", ["open_mythical"] = "sfx_open_mythical", ["open_burst"] = "sfx_open_burst", ["open_burst_big"] = "sfx_open_burst_big",
            // arena life (Core/CritterAudio, SceneAudioRules scatter; Tools~/audio/make_life.py)
            ["life_gull"] = "sfx_life_gull", ["life_hawk"] = "sfx_life_hawk", ["life_crab"] = "sfx_life_crab", ["life_frog"] = "sfx_life_frog",
            ["life_salamander"] = "sfx_life_salamander", ["life_crow"] = "sfx_life_crow", ["life_bird"] = "sfx_life_bird", ["life_owl"] = "sfx_life_owl",
            // the UI family (Core/UiAudio, Tools~/audio/make_ui.py): taps, Back, toggles, deny, rewards by size, level and rank up, the login claim
            ["ui_tap"] = "sfx_ui_tap", ["ui_back"] = "sfx_ui_back", ["ui_toggle_on"] = "sfx_ui_toggle_on", ["ui_toggle_off"] = "sfx_ui_toggle_off", ["ui_deny"] = "sfx_ui_deny",
            ["ui_reward_s"] = "sfx_ui_reward_s", ["ui_reward_m"] = "sfx_ui_reward_m", ["ui_reward_l"] = "sfx_ui_reward_l", ["ui_levelup"] = "sfx_ui_levelup",
            ["ui_rankup"] = "sfx_ui_rankup", ["ui_calendar"] = "sfx_ui_calendar", ["ui_calendar_big"] = "sfx_ui_calendar_big",
            ["debuff"] = "sfx_debuff", ["stun"] = "sfx_stun", ["poison"] = "sfx_poison", ["shield"] = "sfx_shield", ["arrow"] = "sfx_arrow",
            ["titanRoar"] = "sfx_titan_roar", ["titanSlam"] = "sfx_titan_slam", ["earthsplit"] = "sfx_earthsplit", ["meteor"] = "sfx_meteor",
            ["titanStep"] = "sfx_titan_step", ["titanSwing"] = "sfx_titan_swing", ["titanBreath"] = "sfx_titan_breath",
            ["titanBolt"] = "sfx_titan_bolt",   // the storm bolt's own crack and impact (Titan fight and storm arenas; Tools~/audio/make_bolt.py)
            ["swing_blade"] = "sfx_swing_blade", ["swing_heavy"] = "sfx_swing_heavy", ["swing_polearm"] = "sfx_swing_polearm", ["swing_daggers"] = "sfx_swing_daggers",
            ["swing_bow"] = "sfx_swing_bow", ["swing_shield"] = "sfx_swing_shield", ["swing_unarmed"] = "sfx_swing_unarmed",
            ["hit_blade"] = "sfx_hit_blade", ["hit_heavy"] = "sfx_hit_heavy", ["hit_polearm"] = "sfx_hit_polearm", ["hit_daggers"] = "sfx_hit_daggers",
            ["hit_arrow"] = "sfx_hit_arrow", ["hit_shield"] = "sfx_hit_shield", ["hit_unarmed"] = "sfx_hit_unarmed", ["hit_magic"] = "sfx_hit_magic",
            ["armour_plate"] = "sfx_armour_plate", ["armour_mail"] = "sfx_armour_mail", ["armour_leather"] = "sfx_armour_leather", ["armour_cloth"] = "sfx_armour_cloth",
            ["cast_flame"] = "sfx_cast_flame", ["cast_gale"] = "sfx_cast_gale", ["cast_tide"] = "sfx_cast_tide", ["cast_light"] = "sfx_cast_light", ["cast_shadow"] = "sfx_cast_shadow",
            // ultimate signatures, one per element (Tools~/audio/sfx_ult.py): a 0.45 s swell, a low bloom, the element's tail
            ["ult_flame"] = "sfx_ult_flame", ["ult_gale"] = "sfx_ult_gale", ["ult_tide"] = "sfx_ult_tide", ["ult_light"] = "sfx_ult_light", ["ult_shadow"] = "sfx_ult_shadow",
            // boss lairs: the landmark set-pieces reacting to the fight (story scenes; Tools~/audio/make_lairs.py)
            ["lairBell"] = "sfx_lair_bell", ["lairWheel"] = "sfx_lair_wheel", ["lairPyre"] = "sfx_lair_pyre", ["lairBeam"] = "sfx_lair_beam",
            ["lairSnuff"] = "sfx_lair_snuff", ["lairThunder"] = "sfx_lair_thunder", ["lairChime"] = "sfx_lair_chime", ["lairDrip"] = "sfx_lair_drip", ["lairShard"] = "sfx_lair_shard",
            ["lairReveal"] = "sfx_lair_reveal",   // the boss-lair camera reveal: sub swell, choir/wind pad, a low boom at ~2.2 s
            ["hellsPuzzle"] = "sfx_hells_puzzle",   // Hell's Puzzle: the whole show on one cue (5.55 s on the close-up's show clock: push-in bed, unfold, hold hum, chains to spent), with a code-made whisper placeholder (Tools~/audio/make_puzzle.py)
        };
        // Ambience beds (amb_*.ogg, streamed, loaded when a scene needs one). Which bed each arena theme, night and Home
        // use: Core/SceneAudioRules (Tools~/audio/scene_audio.py makes them; every biome has its own since 2026-12-04).
        public static readonly Dictionary<string, string> Beds = new Dictionary<string, string>
        {
            ["forest"] = "amb_forest", ["meadow"] = "amb_meadow", ["shore"] = "amb_shore", ["wind"] = "amb_wind",
            ["marsh"] = "amb_marsh", ["fire"] = "amb_fire", ["storm"] = "amb_storm", ["caldera"] = "amb_caldera",
            ["canyon"] = "amb_canyon", ["ruins"] = "amb_ruins", ["crystal"] = "amb_crystal", ["glass"] = "amb_glass",
            ["harbor"] = "amb_harbor", ["moor"] = "amb_moor", ["fen"] = "amb_fen", ["crag"] = "amb_crag",
            ["forest_night"] = "amb_forest_night", ["meadow_night"] = "amb_meadow_night",
            ["home_day"] = "amb_home_day", ["home_dusk"] = "amb_home_dusk", ["home_night"] = "amb_home_night",
        };
        // Positional scene loops (fire bowls, braziers, torches, lanterns; the shoreline): Sound.Scene.cs places them.
        public static readonly Dictionary<string, string> PointLoops = new Dictionary<string, string> { ["fire"] = "amb_pt_fire", ["water"] = "amb_pt_water" };
        // Music. menu/titan/victory: make_music.py; boss/act2/map: make_music2.py (stereo, streamed); battle: the CC0 theme cut to a seamless loop (loop_battle.py).
        public static readonly Dictionary<string, string> Tracks = new Dictionary<string, string>
        {
            ["menu"] = "music_menu", ["battle"] = "music_battle", ["titan"] = "music_titan", ["victory"] = "music_victory",
            ["boss"] = "music_boss", ["act2"] = "music_act2", ["map"] = "music_map",
        };
        const float MusicMax = 0.55f, AmbMax = 0.6f;
        const int MaxVariants = 8;
        readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> _last = new Dictionary<string, int>();
        readonly Dictionary<string, AudioClip> _tracks = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> _sfx = new List<AudioSource>();
        AudioSource _a, _b, _sting, _amb, _ambOld; string _track, _bed; Coroutine _fade, _ambFade;
        App _app;
        float SfxVol => (float)(_app?.G?.S.settings.sfxVol ?? 0.8);
        float MusicVol => (float)(_app?.G?.S.settings.musicVol ?? 0.6);
        float MusicLevel => Mathf.Min(1, MusicVol * MusicMax);
        float AmbLevel => Mathf.Min(1, SfxVol * AmbMax);

        public static Sound Create(App app)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var s = app.gameObject.AddComponent<Sound>();
            s._app = app; I = s;
            // Effects load lazily (performance review #4): loading all 206 clips here decoded about 21 MB of
            // PCM (135 short one-shots, 122 s of stereo) before the first frame. Warm() loads one cue per frame
            // after start-up, the menu taps first, and the import rules decode them off the main thread
            // (AudioImportRules: loadInBackground); a cue played before its turn loads on the spot.
            foreach (var kv in Tracks) { var c = Resources.Load<AudioClip>("Audio/" + kv.Value); if (c != null) s._tracks[kv.Key] = c; }
            AudioSource Src(bool loop) { var a = app.gameObject.AddComponent<AudioSource>(); a.loop = loop; a.playOnAwake = false; return a; }
            s._a = Src(true); s._b = Src(true); s._sting = Src(false); s._amb = Src(true); s._ambOld = Src(true);
            for (int i = 0; i < 16; i++) s._sfx.Add(Src(false));   // hits are two layers (weapon + armour)
            s.InitScene(Src);   // scatter and positional voices (Sound.Scene.cs)
            s.Music("menu");
            s.StartCoroutine(s.Warm());
            Debug.Log($"SBPERF sound: created in {sw.Elapsed.TotalMilliseconds:0.0} ms (effects load after start-up)");
            return s;
        }

        static readonly AudioClip[] NoClips = new AudioClip[0];
        // A cue's clip and its variants (sfx_x, sfx_x_2 ...), loaded the first time the cue is wanted.
        AudioClip[] Clips(string name)
        {
            if (name == null) return NoClips;
            if (_clips.TryGetValue(name, out var set)) return set;
            if (!Files.TryGetValue(name, out var file)) return NoClips;   // unknown cue: silence, and not cached
            var list = new List<AudioClip>();
            var c0 = Resources.Load<AudioClip>("Audio/" + file); if (c0 != null) list.Add(c0);
            for (int v = 2; v <= MaxVariants && c0 != null; v++) { var c = Resources.Load<AudioClip>("Audio/" + file + "_" + v); if (c == null) break; list.Add(c); }
            set = list.Count > 0 ? list.ToArray() : NoClips;
            _clips[name] = set;
            return set;
        }
        static readonly string[] WarmFirst = { "ui_tap", "tap", "confirm", "reward", "coin" };
        // Step 149: each clip file loads with Resources.LoadAsync, one at a time, so no frame waits on a read. A cue used to
        // load all its variants (up to 8 files) synchronously in one frame: run 276 logged a 57 ms frame doing that. The
        // longest main-thread step and its cue go to the SBPERF line. A cue played before its turn still loads on the spot.
        IEnumerator Warm()
        {
            yield return null; // after the first frame
            var sw = new System.Diagnostics.Stopwatch(); double worst = 0, total = 0; int frames = 0, clips = 0; string worstCue = "-";
            foreach (var name in WarmFirst.Concat(Files.Keys))
            {
                if (_clips.ContainsKey(name) || !Files.TryGetValue(name, out var file)) continue;
                var list = new List<AudioClip>();
                for (int v = 1; v <= MaxVariants; v++)
                {
                    sw.Restart();
                    var req = Resources.LoadAsync<AudioClip>("Audio/" + file + (v == 1 ? "" : "_" + v));
                    double ms = sw.Elapsed.TotalMilliseconds;
                    while (!req.isDone) { yield return null; frames++; }
                    sw.Restart(); var c = req.asset as AudioClip; ms += sw.Elapsed.TotalMilliseconds;
                    total += ms; if (ms > worst) { worst = ms; worstCue = name + (v == 1 ? "" : "_" + v); }
                    if (c == null) break;
                    list.Add(c);
                }
                if (!_clips.ContainsKey(name)) { _clips[name] = list.Count > 0 ? list.ToArray() : NoClips; clips += list.Count; }
                yield return null; frames++;
            }
            Debug.Log($"SBPERF sound: {clips} effect clips loaded async over {frames} frames, {total:0} ms main thread in all (longest step {worst:0.0} ms, {worstCue})");
        }

        // ---- the effects mix (combat pass 2026-12-04, owner: fights sounded like "pots and pans banging together") ----
        // Every effect cue belongs to a bus. A bus has a fader, a voice limit (its oldest voice makes room), a per-beat limit
        // (most cues of it started within one 40 ms beat: an area blow on five targets used to start five identical plate
        // clangs, five weapon hits and five crit rings on one frame, 15 metal transients summing past full scale), a
        // priority (who may take one of the 16 voices from whom when all are busy: a swing never steals a crit, a death or an
        // ultimate), a minimum pitch jitter and a volume jitter (so a repeated hit is never the same sound twice), and how far
        // it ducks under an ultimate. Cues starting in the same beat share their level (1/sqrt(n): the power sum stays put).
        // Unity's AudioMixer needs an editor-made asset; this is the same routing in code, testable in Tests~ (SoundTests).
        public enum Bus { Ui, Swing, Hit, Armour, Crit, Cast, Status, Death, Ult, Sting }
        public struct BusRule
        {
            public float Gain, PitchJitter, VolJitter, Duck; public int Voices, PerBeat, Priority;
            public BusRule(float gain, int voices, int perBeat, int priority, float pitchJitter, float volJitter, float duck)
            { Gain = gain; Voices = voices; PerBeat = perBeat; Priority = priority; PitchJitter = pitchJitter; VolJitter = volJitter; Duck = duck; }
        }
        // Indexed by Bus. Duck: the bus's gain under an ultimate (1 = untouched; 0.56 = -5 dB, 0.71 = -3 dB).
        public static readonly BusRule[] Rules =
        {
            new BusRule(1f,    2, 1, 5, 0.02f, 0f,    1f),     // Ui: taps, confirms, rewards, summons
            new BusRule(0.9f,  3, 2, 2, 0.07f, 0.12f, 0.56f),  // Swing: whooshes, the arrow's flight
            new BusRule(1f,    4, 3, 4, 0.06f, 0.12f, 0.71f),  // Hit: the weapon landing
            new BusRule(0.8f,  3, 2, 3, 0.07f, 0.15f, 0.71f),  // Armour: the defender's answer (plate, mail, leather, cloth)
            new BusRule(0.9f,  2, 1, 6, 0.04f, 0.1f,  1f),     // Crit: the accent layer
            new BusRule(1f,    2, 2, 3, 0.05f, 0.1f,  0.56f),  // Cast: casters' wind-ups
            new BusRule(0.9f,  3, 2, 2, 0.06f, 0.12f, 0.56f),  // Status: heal, buff, debuff, stun, poison, shield
            new BusRule(1f,    3, 2, 7, 0.04f, 0.08f, 1f),     // Death: kill, downed
            new BusRule(1f,    2, 1, 9, 0.02f, 0f,    1f),     // Ult: the element signatures
            new BusRule(1f,    4, 2, 8, 0.04f, 0f,    1f),     // Sting: Titan, lair set-pieces, Hell's Puzzle, Ashmira's voice
        };
        public const float BeatSec = 0.04f, DuckAttack = 0.06f, DuckRelease = 0.45f, MusicDuck = 0.4f;   // -8 dB: the listening-clip renderer's music duck (sfx_render.py); in the game the scene mixer's SceneAudioRules.DuckUltDb (-8 dB) does it
        public static Bus BusOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return Bus.Ui;
            if (name.StartsWith("ash_say_")) return Bus.Sting;   // her voice: Ult takes one cue a beat, so "Not again!" muted the rage under it
            if (name.StartsWith("ult_") || name.StartsWith("ash_")) return Bus.Ult;
            if (name.StartsWith("armour_")) return Bus.Armour;
            if (name == "crit") return Bus.Crit;
            if (name == "hit" || name.StartsWith("hit_")) return Bus.Hit;
            if (name.StartsWith("swing") || name == "arrow" || name == "titanSwing") return Bus.Swing;
            if (name.StartsWith("cast")) return Bus.Cast;
            if (name == "kill" || name == "downed" || name == "hurt") return Bus.Death;
            if (name == "heal" || name == "buff" || name == "debuff" || name == "stun" || name == "poison" || name == "shield") return Bus.Status;
            if (name.StartsWith("open_")) return Bus.Sting;      // held to its end: the tap's own click must not take its voice
            if (name.StartsWith("titan") || name.StartsWith("lair") || name == "earthsplit" || name == "meteor" || name == "hellsPuzzle") return Bus.Sting;
            return Bus.Ui;   // tap, confirm, reward, coin, bigKill, victory, the summon cues
        }
        Bus[] _voiceBus; float[] _voiceAt, _voiceEnd; int _voiceLast = -1;
        float _duck, _duckUntil;   // 0..1 how far the mix is ducked; held until _duckUntil (unscaled seconds)
        public int Dropped { get; private set; }   // cues the per-beat or priority rules skipped (for the battle log)
        // Review videos only (ShotsMode.Video.cs StartCues; null in play, so play is untouched): every effect as it starts -
        // its file in Resources/Audio (the variant played), final volume, pitch and pan - for the encoder's offline mix
        // (tools/release/sheet-video.mjs). Every effect goes through Play or PlayCue, so the two calls below see them all.
        public static System.Action<string, float, float, float> CueLog;

        // play(name, { volume, rate, jitter }) from audio.js; pan -1 (left) .. 1 (right). A random variant,
        // never the same one twice running; the bus rules above decide the voice and the level.
        public void Play(string name, float volume = 1, float rate = 1, float jitter = 0.06f, float pan = 0)
        {
            if (SfxVol <= 0 || name == null) return;
            var set = Clips(name); if (set.Length == 0) return;   // unknown cue or missing file: silence
            var bus = BusOf(name); var rule = Rules[(int)bus];
            float now = Time.unscaledTime;
            if (_voiceBus == null || _voiceBus.Length != _sfx.Count) { _voiceBus = new Bus[_sfx.Count]; _voiceAt = new float[_sfx.Count]; _voiceEnd = new float[_sfx.Count]; }
            int live = 0, beat = 0, oldest = -1, idle = -1, weakest = -1;
            for (int v = 0; v < _sfx.Count; v++)
            {
                bool on = now < _voiceEnd[v];
                if (!on) { if (idle < 0) idle = v; continue; }
                if (_voiceBus[v] == bus)
                {
                    live++; if (now - _voiceAt[v] < BeatSec) beat++;
                    if (oldest < 0 || _voiceAt[v] < _voiceAt[oldest]) oldest = v;
                }
                int pv = Rules[(int)_voiceBus[v]].Priority;
                if (pv <= rule.Priority && (weakest < 0 || pv < Rules[(int)_voiceBus[weakest]].Priority
                    || (pv == Rules[(int)_voiceBus[weakest]].Priority && _voiceAt[v] < _voiceAt[weakest]))) weakest = v;
            }
            if (beat >= rule.PerBeat) { Dropped++; return; }   // this beat already has enough of this sound
            int slot = live >= rule.Voices ? oldest : idle >= 0 ? idle : weakest;
            if (slot < 0) { Dropped++; return; }               // every voice is busy with something more important
            int i = 0;
            if (set.Length > 1)
            {
                int last = _last.TryGetValue(name, out var l) ? l : -1;
                i = Random.Range(0, set.Length - (last >= 0 ? 1 : 0));
                if (last >= 0 && i >= last) i++;
            }
            _last[name] = i;
            var src = _sfx[slot];
            src.Stop();   // a stolen voice stops its old cue (it used to play on under the new one)
            float j = jitter > 0 ? Mathf.Max(jitter, rule.PitchJitter) : 0;   // callers that ask for no jitter (roars, taps) keep none
            src.pitch = rate * (1 + Random.Range(-1f, 1f) * j);
            src.panStereo = Mathf.Clamp(pan, -1f, 1f);
            src.volume = Mathf.Lerp(1f, rule.Duck, _duck);
            float vj = rule.VolJitter > 0 ? Random.Range(1f - rule.VolJitter, 1f) : 1f;
            float gain = volume * SfxVol * rule.Gain * vj / Mathf.Sqrt(1 + beat);
            src.PlayOneShot(set[i], gain);
            CueLog?.Invoke(set[i].name, gain * src.volume, src.pitch, src.panStereo);
            _voiceLast = slot; _voiceBus[slot] = bus; _voiceAt[slot] = now; _voiceEnd[slot] = now + set[i].length / Mathf.Max(0.1f, Mathf.Abs(src.pitch));
        }
        // An ultimate: the element's signature, and the rest of the mix steps back under it (music and ambience -8 dB, swings,
        // casts and statuses -5 dB, hits and armour -3 dB; crits, deaths and stings untouched) for most of its length.
        // heroId / form2: a Legendary or Mythical plays its own signature (Core/UltAudio), the others their element's.
        // contactIn: seconds (scaled) until the ultimate's blow (CharacterView.UltContactIn). Every signature blooms at
        // UltAudio.Bloom; when the blow comes later the signature starts later, so the bloom lands on it (at most UltAudio.MaxWait).
        public void Ult(Element el, float pan = 0, string heroId = null, bool form2 = false, float contactIn = 0)
        {
            string name = UltAudio.Key(heroId, form2) ?? "ult_" + el.ToString().ToLowerInvariant();
            var set = Clips(name); if (set.Length == 0) return;
            float wait = UltAudio.Wait(contactIn);
            if (wait > 0.01f) { StartCoroutine(UltLater(wait, name, set[0].length, pan)); return; }
            Duck(set[0].length * 0.6f);
            Play(name, UltVolume, 1, 0.02f, pan * 0.5f);   // big moments sit near the centre; 0.7 leaves the contact's hits room
        }
        IEnumerator UltLater(float wait, string name, float length, float pan)
        {
            yield return new WaitForSeconds(wait);   // scaled, like the blow it waits for
            Duck(length * 0.6f);
            Play(name, UltVolume, 1, 0.02f, pan * 0.5f);
        }
        public void Duck(float seconds) => _duckUntil = Mathf.Max(_duckUntil, Time.unscaledTime + seconds);
        void UpdateDuck()
        {
            float target = Time.unscaledTime < _duckUntil ? 1f : 0f;
            float rate = Time.unscaledDeltaTime / (target > _duck ? DuckAttack : DuckRelease);
            _duck = Mathf.MoveTowards(_duck, target, rate);
            if (_voiceBus != null)
                for (int v = 0; v < _sfx.Count; v++) _sfx[v].volume = Mathf.Lerp(1f, Rules[(int)_voiceBus[v]].Duck, _duck);
            // Music, beds and the sting are ducked by the scene mixer (Sound.Scene.cs LateUpdate: the held Duck(db, s) that
            // BattleController asks for under an ultimate, and the combat-voice duck); this one ducks the effect buses only.
        }
        // Where a sound happens on screen: the camera's view of the point, mapped to a stereo position
        // (kept inside +-0.85 so nothing vanishes from one ear).
        public static float PanOf(Vector3 world)
        {
            var cam = Camera.main;
            if (cam == null) return 0;
            var v = cam.WorldToViewportPoint(world);
            return v.z <= 0 ? 0 : Mathf.Clamp((v.x - 0.5f) * 1.7f, -0.85f, 0.85f);
        }
        // Unknown names (or a missing file) play nothing: Play looks the name up and returns quietly.
        public void PlayAt(string name, Vector3 world, float volume = 1, float rate = 1, float jitter = 0.06f)
        {
            if (string.IsNullOrEmpty(name) || Clips(name).Length == 0) return;
            Play(name, volume, rate, jitter, PanOf(world));
        }

        // A long cue on a source of its own (Hell's Puzzle's timeline, 4.04 s), so its cinematic can move it (seek past its
        // hold section, Pause/UnPause) without touching the shared effect sources.
        AudioSource _cue;
        // Review videos only (ShotsMode.Video.cs CueWatch, read-only): the cue's own source, so the cue sheet follows its seeks
        // and Pause/UnPause, which never pass PlayCue (L409's open point). Nothing in play reads it.
        public AudioSource CueSource => _cue;
        public AudioSource PlayCue(string name, Vector3 world, float volume = 1)
        {
            if (SfxVol <= 0 || string.IsNullOrEmpty(name)) return null;
            var set = Clips(name); if (set.Length == 0) return null;
            if (_cue == null) { _cue = gameObject.AddComponent<AudioSource>(); _cue.playOnAwake = false; _cue.loop = false; }
            _cue.Stop(); _cue.clip = set[0]; _cue.pitch = 1; _cue.panStereo = PanOf(world); _cue.volume = volume * SfxVol;
            _cue.Play();
            CueLog?.Invoke(set[0].name, _cue.volume, _cue.pitch, _cue.panStereo);
            return _cue;
        }

        // ---- per weapon / armour / element / status (each hero sounds like its weapon) ----
        static string Fam(WeaponFamily f) => f switch
        {
            WeaponFamily.Heavy => "heavy", WeaponFamily.Polearm => "polearm", WeaponFamily.Daggers => "daggers", WeaponFamily.Bow => "bow",
            WeaponFamily.Shield => "shield", WeaponFamily.Unarmed => "unarmed", WeaponFamily.Caster or WeaponFamily.Support => "magic", _ => "blade",
        };
        static string Arm(ArmourClass a) => a switch { ArmourClass.Plate => "plate", ArmourClass.Mail => "mail", ArmourClass.Leather => "leather", _ => "cloth" };
        // How much of the armour's own sound a weapon brings out: a hammer rings plate fully, an arrow ticks it, a spell barely.
        static float ArmourWeight(WeaponFamily f) => f switch
        {
            WeaponFamily.Heavy => 1f, WeaponFamily.Shield => 0.95f, WeaponFamily.Blade => 0.9f, WeaponFamily.Polearm => 0.85f,
            WeaponFamily.Unarmed => 0.75f, WeaponFamily.Daggers => 0.7f, WeaponFamily.Bow => 0.6f, _ => 0.35f,
        };
        public static ArmourClass ArmourOf(Unit u) => u == null ? ArmourClass.Leather : u.Titan ? ArmourClass.Plate : HeroArmour.Of(u.Template?.Id, u.Template?.Role ?? Role.Attack);
        // contactIn: seconds (scaled) to the strike's blow (CharacterView.StrikeContactIn / UltContactIn); the whoosh waits so its
        // loudest moment lands just before it (Core/StrikeAudio). 0 = play now (bows, casters, unmeasured clips).
        public void Swing(WeaponFamily f, float volume = 0.6f, float pan = 0, float contactIn = 0)
        {
            string name = f == WeaponFamily.Caster || f == WeaponFamily.Support ? "hit_magic" : "swing_" + Fam(f);
            float wait = StrikeAudio.Wait(f, contactIn);
            if (wait > 0.01f) StartCoroutine(PlayLater(wait, name, volume, pan)); else Play(name, volume, 1, 0.06f, pan);
        }
        IEnumerator PlayLater(float wait, string name, float volume, float pan) { yield return new WaitForSeconds(wait); Play(name, volume, 1, 0.06f, pan); }
        public static readonly float[] HitLayer = { 0.6f, 0.75f }, ArmourLayer = { 0.45f, 0.6f };   // { normal, crit }
        public const float CritLayer = 0.4f, UltVolume = 0.7f;
        // A blow landing: the weapon's impact plus the defender's armour answering it. rate < 1 for huge bodies.
        public void Hit(WeaponFamily f, bool crit, ArmourClass armour = ArmourClass.Leather, float pan = 0, float rate = 1, bool ash = false)
        {
            // The three layers share one blow's headroom (2026-12-04): at the old 1.0 / 1.0 / 0.6 a heavy crit on plate summed
            // three -1 dBTP transients to about +5 dBFS and clipped on its own (Tools~/audio/sfx_render.py measures the mix).
            Play(ash ? "hit_ash" : f == WeaponFamily.Bow ? "hit_arrow" : "hit_" + Fam(f), crit ? HitLayer[1] : HitLayer[0], rate, 0.06f, pan);
            Play("armour_" + Arm(armour), (crit ? ArmourLayer[1] : ArmourLayer[0]) * ArmourWeight(f), rate, 0.05f, pan);
            if (crit) Play("crit", CritLayer, 1, 0.05f, pan);
        }
        public void Cast(Element el, float volume = 0.6f, float pan = 0) => Play("cast_" + el.ToString().ToLowerInvariant(), volume, 1, 0.06f, pan);
        // A Mythical's form change (CharacterView, with the form burst): her own transformation sound, held like a sting.
        public void Transform(string heroId, int toForm, float pan = 0)
        {
            string name = UltAudio.TransformKey(heroId, toForm); if (name == null) return;
            var set = Clips(name); if (set.Length == 0) return;
            Duck(set[0].length * 0.6f); Duck(SceneAudioRules.DuckStingDb, set[0].length * 0.8f);
            Play(name, UltVolume, 1, 0, pan * 0.5f);
        }
        // Ashmira's six spells (SkillFx.AshWind's k): a wind-up timed to swell into the blow, and the blow itself on the contact frame.
        // Her finishing move's words (Tools~/audio): 0 "Not again!", then three whispers.
        public void AshSay(int line) => Play("ash_say_" + line, 1, 1, 0, 0);
        public void AshSpell(int k, float contactIn, float pan = 0)
        {
            float wait = Mathf.Max(0, contactIn - AshSwell[k]);
            if (wait > 0.01f) StartCoroutine(AshLater(wait, "ash_wind_" + k, pan)); else Play("ash_wind_" + k, UltVolume, 1, 0.02f, pan * 0.6f);
        }
        static readonly float[] AshSwell = { 0.8f, 0.8f, 0.85f, 0.55f, 0.85f, 1.0f };   // seconds from each wind-up file's start to its peak (Tools~/audio/make_ashmira.py)
        IEnumerator AshLater(float wait, string name, float pan) { yield return new WaitForSeconds(wait); Play(name, UltVolume, 1, 0.02f, pan * 0.6f); }
        public void AshLand(int k, float pan = 0) => Play("ash_land_" + k, UltVolume, 1, 0.02f, k == 5 ? 0 : pan * 0.3f);
        public void Status(FxType fx, float pan = 0)
        {
            if (fx == FxType.Form) return;   // the form change has its own sound with the burst (Transform), not the buff chime
            string n = fx == FxType.Stun ? "stun" : fx == FxType.Poison || fx == FxType.Burn ? "poison" : fx == FxType.Shield ? "shield" : FxDef.IsBuff(fx) ? "buff" : "debuff";
            Play(n, 0.4f, 1, 0.06f, pan);
        }

        // ---- ambience, music, ducking and positional scene loops: Sound.Scene.cs (the shared mixer layout: docs/sigilbound/audio/MIXER.md) ----
    }
}
