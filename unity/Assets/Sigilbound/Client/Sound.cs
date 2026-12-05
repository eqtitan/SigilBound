// Sound effects, ambience and music. Effects are true-stereo variant sets (Tools~/audio/make_real.py):
// CC0 recordings (Kenney Impact Sounds / RPG Audio / Sci-fi, sfx-kit; CREDITS.md) layered with modal
// metal synthesis, granular rattles and generated stereo reverbs. sfx_x.ogg, sfx_x_2.ogg ... are loaded
// as variants of one name and rotated without immediate repeats. A hit is two layers: the attacker's
// weapon (hit_<family>) and the defender's armour (armour_<class>, from Core.HeroArmour): plate clangs
// and rattles, mail jingles, leather slaps, cloth thuds. Each sound pans to where it happens on screen
// (PlayAt / PanOf). Each arena family has a quiet ambience bed under the music (amb_*.ogg, streamed).
// Music: the composed CC0 battle theme, generated menu and Titan loops and a victory sting (make_music.py),
// crossfading between screens. Volume sliders stay in the save (settings.sfxVol / musicVol, shared with
// the web save); music plays at 0.55 of its slider, ambience at 0.6 of the effects slider.
// Effects run through buses (Rules: voice and per-beat limits, priorities, pitch and volume jitter, ducking under
// ultimates); the files are levelled to AUDIO_STANDARD by Tools~/audio/sfx_fix.py and measured into
// Tools~/audio/sfx-loudness.csv, which Tests~/SfxLoudnessTests.cs checks.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class Sound : MonoBehaviour
    {
        public static Sound I;
        // Sound name the code plays -> file in Resources/Audio. Tests~ checks every name exists.
        // Legendary and Mythical ultimates: a signature of their own each (Core/UltAudio, Tools~/audio/make_hero_ults.py).
        static Sound() { foreach (var id in UltAudio.Heroes) Files["ult_" + id] = "sfx_ult_" + id; }
        public static readonly Dictionary<string, string> Files = new Dictionary<string, string>
        {
            ["hit"] = "sfx_hit_unarmed", ["crit"] = "sfx_crit", ["kill"] = "sfx_kill", ["swing"] = "sfx_swing_blade", ["cast"] = "sfx_hit_magic",
            ["heal"] = "sfx_heal", ["buff"] = "sfx_buff", ["victory"] = "level_up", ["coin"] = "coin",
            ["tap"] = "sfx_tap", ["confirm"] = "sfx_confirm", ["bigKill"] = "big_kill", ["hurt"] = "hurt", ["downed"] = "sfx_downed",
            ["legendary"] = "sfx_summon_legendary", ["epic"] = "sfx_summon_epic", ["rare"] = "sfx_summon_rare", ["reward"] = "sfx_reward",
            ["debuff"] = "sfx_debuff", ["stun"] = "sfx_stun", ["poison"] = "sfx_poison", ["shield"] = "sfx_shield", ["arrow"] = "sfx_arrow",
            ["titanRoar"] = "sfx_titan_roar", ["titanSlam"] = "sfx_titan_slam", ["earthsplit"] = "sfx_earthsplit", ["meteor"] = "sfx_meteor",
            ["titanStep"] = "sfx_titan_step", ["titanSwing"] = "sfx_titan_swing", ["titanBreath"] = "sfx_titan_breath",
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
            ["hellsPuzzle"] = "sfx_hells_puzzle",   // Hell's Puzzle: the whole 1.5 s unfold on one cue, with a code-made whisper placeholder (Tools~/audio/make_puzzle.py)
        };
        // Ambience beds (amb_*.ogg, loaded when a battle starts) and the bed each arena theme uses
        // (index = GameData.ThemeOf(chapter), the Scenery theme order); the Titan's caldera has its own.
        public static readonly Dictionary<string, string> Beds = new Dictionary<string, string>
        {
            ["forest"] = "amb_forest", ["meadow"] = "amb_meadow", ["shore"] = "amb_shore", ["wind"] = "amb_wind",
            ["marsh"] = "amb_marsh", ["fire"] = "amb_fire", ["storm"] = "amb_storm", ["caldera"] = "amb_caldera",
        };
        public static readonly string[] ThemeBeds =
        {
            "forest", "shore", "wind", "marsh", "meadow", "meadow", "shore", "wind", "marsh", "fire",   // act 1: dusk forest .. burning ruins
            "shore", "marsh", "wind", "fire", "storm",                                                 // act 2: harbor, fens, barrows, ember groves, storm coast
            "wind", "storm",                                                                           // the Glass Wastes' glass desert, Stormcrown Heights' crag
        };
        // Music. menu/titan/victory: make_music.py; boss/act2/map: make_music2.py (stereo, streamed); battle: the CC0 theme cut to a seamless loop (loop_battle.py).
        public static readonly Dictionary<string, string> Tracks = new Dictionary<string, string>
        {
            ["menu"] = "music_menu", ["battle"] = "music_battle", ["titan"] = "music_titan", ["victory"] = "music_victory",
            ["boss"] = "music_boss", ["act2"] = "music_act2", ["map"] = "music_map",
        };
        const float MusicMax = 0.55f, Crossfade = 1.2f, AmbMax = 0.6f, AmbFade = 1.5f;
        const int MaxVariants = 8;
        readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> _last = new Dictionary<string, int>();
        readonly Dictionary<string, AudioClip> _tracks = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> _sfx = new List<AudioSource>();
        AudioSource _a, _b, _sting, _amb, _ambOld; string _track, _bed; Coroutine _fade, _ambFade;
        App _app;
        float SfxVol => (float)(_app?.G?.S.settings.sfxVol ?? 0.8);
        float MusicVol => (float)(_app?.G?.S.settings.musicVol ?? 0.6);
        float MusicLevel => Mathf.Min(1, MusicVol * MusicMax) * MixDuck;
        float AmbLevel => Mathf.Min(1, SfxVol * AmbMax) * MixDuck;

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
        static readonly string[] WarmFirst = { "tap", "confirm", "reward", "coin" };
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
            new BusRule(1f,    4, 2, 8, 0.04f, 0f,    1f),     // Sting: Titan, lair set-pieces, Hell's Puzzle
        };
        public const float BeatSec = 0.04f, DuckAttack = 0.06f, DuckRelease = 0.45f, MusicDuck = 0.4f;   // music and ambience -8 dB under an ultimate
        public static Bus BusOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return Bus.Ui;
            if (name.StartsWith("ult_")) return Bus.Ult;
            if (name.StartsWith("armour_")) return Bus.Armour;
            if (name == "crit") return Bus.Crit;
            if (name == "hit" || name.StartsWith("hit_")) return Bus.Hit;
            if (name.StartsWith("swing") || name == "arrow" || name == "titanSwing") return Bus.Swing;
            if (name.StartsWith("cast")) return Bus.Cast;
            if (name == "kill" || name == "downed" || name == "hurt") return Bus.Death;
            if (name == "heal" || name == "buff" || name == "debuff" || name == "stun" || name == "poison" || name == "shield") return Bus.Status;
            if (name.StartsWith("titan") || name.StartsWith("lair") || name == "earthsplit" || name == "meteor" || name == "hellsPuzzle") return Bus.Sting;
            return Bus.Ui;   // tap, confirm, reward, coin, bigKill, victory, the summon cues
        }
        Bus[] _voiceBus; float[] _voiceAt, _voiceEnd;
        float _duck, _duckUntil;   // 0..1 how far the mix is ducked; held until _duckUntil (unscaled seconds)
        public int Dropped { get; private set; }   // cues the per-beat or priority rules skipped (for the battle log)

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
            src.PlayOneShot(set[i], volume * SfxVol * rule.Gain * vj / Mathf.Sqrt(1 + beat));
            _voiceBus[slot] = bus; _voiceAt[slot] = now; _voiceEnd[slot] = now + set[i].length / Mathf.Max(0.1f, Mathf.Abs(src.pitch));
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
        float MixDuck => Mathf.Lerp(1f, MusicDuck, _duck);
        void UpdateDuck()
        {
            float target = Time.unscaledTime < _duckUntil ? 1f : 0f;
            float rate = Time.unscaledDeltaTime / (target > _duck ? DuckAttack : DuckRelease);
            _duck = Mathf.MoveTowards(_duck, target, rate);
            if (_voiceBus != null)
                for (int v = 0; v < _sfx.Count; v++) _sfx[v].volume = Mathf.Lerp(1f, Rules[(int)_voiceBus[v]].Duck, _duck);
            // the music and the bed follow the duck once their crossfades are done (the fades read MusicLevel / AmbLevel each frame)
            if (_fade == null && _a != null && _a.isPlaying) _a.volume = MusicLevel;
            if (_ambFade == null && _amb != null && _amb.isPlaying) _amb.volume = AmbLevel;
            if (_sting != null) _sting.volume = MixDuck;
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

        // A long cue on a source of its own (Hell's Puzzle's 1.5 s timeline), so its cinematic can hold it with
        // Pause/UnPause while the close-up eases back, without touching the shared effect sources.
        AudioSource _cue;
        public AudioSource PlayCue(string name, Vector3 world, float volume = 1)
        {
            if (SfxVol <= 0 || string.IsNullOrEmpty(name)) return null;
            var set = Clips(name); if (set.Length == 0) return null;
            if (_cue == null) { _cue = gameObject.AddComponent<AudioSource>(); _cue.playOnAwake = false; _cue.loop = false; }
            _cue.Stop(); _cue.clip = set[0]; _cue.pitch = 1; _cue.panStereo = PanOf(world); _cue.volume = volume * SfxVol;
            _cue.Play();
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
        public void Swing(WeaponFamily f, float volume = 0.6f, float pan = 0) => Play(f == WeaponFamily.Caster || f == WeaponFamily.Support ? "hit_magic" : "swing_" + Fam(f), volume, 1, 0.06f, pan);
        public static readonly float[] HitLayer = { 0.6f, 0.75f }, ArmourLayer = { 0.45f, 0.6f };   // { normal, crit }
        public const float CritLayer = 0.4f, UltVolume = 0.7f;
        // A blow landing: the weapon's impact plus the defender's armour answering it. rate < 1 for huge bodies.
        public void Hit(WeaponFamily f, bool crit, ArmourClass armour = ArmourClass.Leather, float pan = 0, float rate = 1)
        {
            // The three layers share one blow's headroom (2026-12-04): at the old 1.0 / 1.0 / 0.6 a heavy crit on plate summed
            // three -1 dBTP transients to about +5 dBFS and clipped on its own (Tools~/audio/sfx_render.py measures the mix).
            Play(f == WeaponFamily.Bow ? "hit_arrow" : "hit_" + Fam(f), crit ? HitLayer[1] : HitLayer[0], rate, 0.06f, pan);
            Play("armour_" + Arm(armour), (crit ? ArmourLayer[1] : ArmourLayer[0]) * ArmourWeight(f), rate, 0.05f, pan);
            if (crit) Play("crit", CritLayer, 1, 0.05f, pan);
        }
        public void Cast(Element el, float volume = 0.6f, float pan = 0) => Play("cast_" + el.ToString().ToLowerInvariant(), volume, 1, 0.06f, pan);
        public void Status(FxType fx, float pan = 0)
        {
            string n = fx == FxType.Stun ? "stun" : fx == FxType.Poison || fx == FxType.Burn ? "poison" : fx == FxType.Shield ? "shield" : FxDef.IsBuff(fx) ? "buff" : "debuff";
            Play(n, 0.4f, 1, 0.06f, pan);
        }

        // ---- ambience: a quiet looping bed per arena, crossfaded; loaded on demand, unloaded after ----
        public void Ambience(int theme, bool titan)
        {
            string bed = titan ? "caldera" : ThemeBeds[Mathf.Clamp(theme, 0, ThemeBeds.Length - 1)];
            if (bed == _bed && _amb.isPlaying) return;
            _bed = bed;
            var clip = Beds.TryGetValue(bed, out var file) ? Resources.Load<AudioClip>("Audio/" + file) : null;
            if (_ambFade != null) StopCoroutine(_ambFade);
            _ambFade = StartCoroutine(AmbTo(clip));
        }
        public void StopAmbience() { if (_bed == null) return; _bed = null; if (_ambFade != null) StopCoroutine(_ambFade); _ambFade = StartCoroutine(AmbTo(null)); }
        IEnumerator AmbTo(AudioClip clip)
        {
            var from = _amb; var to = _ambOld; _amb = to; _ambOld = from;
            to.clip = clip; to.volume = 0; to.panStereo = 0;
            if (clip != null && SfxVol > 0) { to.time = Random.Range(0f, clip.length * 0.9f); to.Play(); }   // start anywhere in the loop
            float v0 = from.volume;
            for (float t = 0; t < AmbFade; t += Time.unscaledDeltaTime)
            {
                float k = t / AmbFade; to.volume = clip != null ? AmbLevel * k : 0; from.volume = v0 * (1 - k);
                yield return null;
            }
            to.volume = clip != null ? AmbLevel : 0;
            var old = from.clip; from.Stop(); from.clip = null; from.volume = 0;
            if (old != null && old != clip) Resources.UnloadAsset(old);
            _ambFade = null;
        }

        // ---- music: crossfade to a named track (menu, battle, titan); a sting over it (victory) ----
        // key null: fade the music out (a boss stage waits in silence for its lair reveal).
        public void Music(string key)
        {
            if (key == _track) return;
            AudioClip clip = null;
            if (key != null && !_tracks.TryGetValue(key, out clip)) return;
            _track = key;
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(CrossTo(clip));
        }
        IEnumerator CrossTo(AudioClip clip)
        {
            var from = _a; var to = _b; _a = to; _b = from;
            to.clip = clip; to.volume = 0; to.time = 0;
            if (MusicVol > 0 && clip != null) to.Play();
            float v0 = from.volume;
            for (float t = 0; t < Crossfade; t += Time.unscaledDeltaTime)
            {
                float k = t / Crossfade; to.volume = clip != null ? MusicLevel * k : 0; from.volume = v0 * (1 - k);
                yield return null;
            }
            to.volume = clip != null ? MusicLevel : 0; from.Stop(); from.volume = 0; _fade = null;
        }
        public void Sting(string key)
        {
            if (MusicVol <= 0 || !_tracks.TryGetValue(key, out var clip)) return;
            _sting.PlayOneShot(clip, Mathf.Min(1, MusicVol * 0.9f));
        }
        // Battles: their track (battle, act2, titan; boss after its lair reveal); back to the menu theme
        // afterwards. Out of battle the campaign map and team select have their own calm theme.
        bool _inBattle;
        public void StartMusic(bool titan = false) => StartMusic(titan ? "titan" : "battle");
        public void StartMusic(string key) { _inBattle = true; Music(key); }
        public void StopMusic() { _inBattle = false; Music(MenuTrack); StopAmbience(); }
        string MenuTrack => _app != null && (_app.Screen == ScreenId.Campaign || _app.Screen == ScreenId.Prep) ? "map" : "menu";
        void Update()
        {
            UpdateDuck();
            if (!_inBattle && _app != null && _app.Screen != ScreenId.Battle && _track != MenuTrack && _track != null) Music(MenuTrack);
        }

        // Volume sliders apply instantly.
        public void ApplyVolumes()
        {
            if (_ambFade == null && _amb.clip != null)
            {
                _amb.volume = AmbLevel;
                if (SfxVol <= 0) _amb.Stop(); else if (!_amb.isPlaying) _amb.Play();
            }
            if (_fade != null) return;
            _a.volume = MusicLevel;
            if (MusicVol <= 0) _a.Stop(); else if (!_a.isPlaying && _a.clip != null) _a.Play();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) { _a.Pause(); _b.Pause(); _amb.Pause(); }
            else
            {
                if (MusicVol > 0 && _a.clip != null) _a.UnPause();
                if (SfxVol > 0 && _amb.clip != null) _amb.UnPause();
            }
        }
    }
}
