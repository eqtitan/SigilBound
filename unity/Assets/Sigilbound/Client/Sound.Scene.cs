// Scene audio (owner feedback 2026-12-04: the audio sounded harsh; scene ambience and music improved): ambience beds per
// biome with night variants and a Home bed that follows the player's real time of day, scatter cues over the beds so a
// 24 s loop never repeats the same way, equal-power crossfades between screens and battles (the menu theme waits for the
// victory sting and resumes where it left off), a code mixer that ducks music and beds under combat and ultimates, and
// positional loops for fire bowls, braziers, torches, lanterns and the shoreline. Rules and numbers: Core/SceneAudioRules;
// the shared bus layout both audio branches keep to: docs/sigilbound/audio/MIXER.md. Files: Tools~/audio/scene_audio.py.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;
using R = Sigilbound.Core.SceneAudioRules;

namespace Sigilbound.Client
{
    public sealed partial class Sound
    {
        // ---------------- the mixer: music bus = MusicLevel x fade x duck; ambience bus = AmbLevel x fade x duck share ----------------
        float _aFade, _bFade, _ambIn, _ambOut;          // fades of _a (current music), _b (outgoing), _amb (current bed), _ambOld
        float _duckDb, _holdDb, _holdUntil;
        AudioSource _scatter; float _nextScatter;
        static float Db(float db) => Mathf.Pow(10f, db / 20f);

        // A held duck (ultimates, stings, set-pieces): the music bus drops by db (negative) for seconds, the beds by half.
        // The deepest request wins while it holds. Combat voices duck on their own (LateUpdate counts them).
        public void Duck(float db, float seconds)
        {
            float now = Time.unscaledTime;
            if (now > _holdUntil || db < _holdDb) _holdDb = now > _holdUntil ? db : Mathf.Min(_holdDb, db);
            _holdUntil = Mathf.Max(_holdUntil, now + seconds);
        }

        // A summon reveal: the rarity's fanfare on the tap's frame (no jitter: it is a composed cue), and the music held
        // down under the bigger ones while they ring (Core/RevealAudio).
        public void Reveal(Rarity r)
        {
            Play(RevealAudio.Key(r), 1, 1, 0);
            if (RevealAudio.Duck(r) < 0) Duck(RevealAudio.Duck(r), RevealAudio.Hold(r));
        }

        // The stone breaking open (Core/StoneOpening): its build-up from the tap, silent for the held breath, with the music out of the
        // way until the pieces have flown; then the burst, on the frame it is seen. A skip stops the build-up.
        int _openVoice = -1; float _openAt;
        public void Opening(Rarity best)
        {
            StopOpening(); _voiceLast = -1; Play(RevealAudio.OpenKey(best), 1, 1, 0);
            _openVoice = _voiceLast; if (_openVoice >= 0) _openAt = _voiceAt[_openVoice];
            Duck(RevealAudio.OpenDuckDb, StoneOpening.BurstAt(StoneOpening.Steps(best)) + 0.3f);
        }
        public void StoneBurst(int steps) => Play(RevealAudio.BurstKey(steps), 1, 1, 0);
        public void StopOpening()
        {
            if (_openVoice < 0) return;
            if (_openVoice < _sfx.Count && _voiceAt[_openVoice] == _openAt && Time.unscaledTime < _voiceEnd[_openVoice]) { _sfx[_openVoice].Stop(); _voiceEnd[_openVoice] = 0; _holdUntil = 0; }
            _openVoice = -1;
        }

        void InitScene(System.Func<bool, AudioSource> src)
        {
            _scatter = src(false); _critter = src(false);
            for (int i = 0; i < R.PointVoices; i++) _pt.Add(new PointVoice { S = src(true) });
            _nextScatter = Time.unscaledTime + R.ScatterMinGap;
        }

        void LateUpdate()
        {
            int voices = 0; foreach (var a in _sfx) if (a.isPlaying) voices++;
            float target = R.CombatDuckDb(voices);
            if (Time.unscaledTime < _holdUntil) target = Mathf.Min(target, _holdDb);
            _duckDb = R.Step(_duckDb, target, Time.unscaledDeltaTime);
            float mus = MusicLevel * Db(_duckDb), amb = AmbLevel * Db(_duckDb * R.AmbDuckShare);
            _a.volume = mus * _aFade; _b.volume = mus * _bFade;
            _amb.volume = amb * _ambIn; _ambOld.volume = amb * _ambOut;
            Scatter(amb);
            Critters(amb);
            Points(amb);
        }

        // ---------------- ambience ----------------
        public void Ambience(int theme, bool titan)
        {
            bool night = _app != null && _app.Arena != null && _app.Arena.Layout != null && _app.Arena.Layout.Light != null && _app.Arena.Layout.Light.Night;
            AmbienceBed(R.BedFor(theme, titan, night));
        }
        void AmbienceBed(string bed)
        {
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
            float f0 = _ambIn; _ambOut = f0; _ambIn = 0;
            to.clip = clip; to.panStereo = 0;
            if (clip != null && SfxVol > 0) { to.time = Random.Range(0f, clip.length * 0.9f); to.Play(); }   // start anywhere in the loop
            for (float t = 0; t < R.AmbFade; t += Time.unscaledDeltaTime)
            {
                float k = t / R.AmbFade; _ambIn = clip != null ? R.FadeIn(k) : 0; _ambOut = f0 * R.FadeOut(k);
                yield return null;
            }
            _ambIn = clip != null ? 1 : 0; _ambOut = 0;
            var old = from.clip; from.Stop(); from.clip = null;
            if (old != null && old != clip) Resources.UnloadAsset(old);
            _ambFade = null;
        }
        // A one-shot laid over the bed now and then (thunder over the storm, a drip in the fen, a far bell in the ruins).
        void Scatter(float amb)
        {
            if (_bed == null || amb <= 0 || Time.unscaledTime < _nextScatter) return;
            _nextScatter = Time.unscaledTime + Random.Range(R.ScatterMinGap, R.ScatterMaxGap);
            if (!R.ScatterOf.TryGetValue(_bed, out var s)) return;
            var set = Clips(s.Cue); if (set.Length == 0) return;
            _scatter.pitch = Random.Range(s.RateMin, s.RateMax); _scatter.panStereo = Random.Range(-0.7f, 0.7f);
            _scatter.PlayOneShot(set[Random.Range(0, set.Length)], s.Volume * amb);
        }

        // The arena's creatures call now and then from where they are (Core/CritterAudio): each kind on its own clock, and
        // never two calls on top of each other. None on Low, which has no creatures.
        AudioSource _critter; float _critterAny;
        readonly Dictionary<CritterKind, float> _critterNext = new Dictionary<CritterKind, float>();
        void Critters(float amb)
        {
            float now = Time.unscaledTime;
            if (amb <= 0 || _bed == null || _critter == null || ArenaLifeView.Count == 0 || now < _critterAny) return;
            _critterAny = now + 0.25f;   // look four times a second, not every frame
            int n = 0, pickAt = Random.Range(0, ArenaLifeView.Count);
            foreach (var c in ArenaLifeView.Now)
            {
                if (n++ != pickAt) continue;
                var v = CritterAudio.Of(c.Kind); if (v == null) return;
                if (!_critterNext.TryGetValue(c.Kind, out var next)) { _critterNext[c.Kind] = now + Random.Range(1f, v.Value.GapMin); return; }
                if (now < next) return;
                _critterNext[c.Kind] = now + Random.Range(v.Value.GapMin, v.Value.GapMax);
                var set = Clips(v.Value.Cue); if (set.Length == 0) return;
                _critterAny = now + CritterAudio.AnyGap;
                _critter.pitch = Random.Range(0.94f, 1.06f); _critter.panStereo = PanOf(c.At);
                _critter.PlayOneShot(set[Random.Range(0, set.Length)], v.Value.Gain * amb);
                return;
            }
        }

        // ---------------- music: equal-power crossfades; a sting over it (victory) ----------------
        // key null: fade the music out (a boss stage waits in silence for its lair reveal).
        readonly Dictionary<string, float> _resume = new Dictionary<string, float>();
        float _stingUntil;
        public void Music(string key) => Music(key, R.FadeScreenIn, R.FadeScreenOut);
        public void Music(string key, float fadeIn, float fadeOut)
        {
            if (key == _track) return;
            AudioClip clip = null;
            if (key != null && !_tracks.TryGetValue(key, out clip)) return;
            // the calm themes pick up where they left off (back from a battle, Home -> map -> Home)
            if ((_track == "menu" || _track == "map") && _a.clip != null && _a.isPlaying) _resume[_track] = _a.time;
            _track = key;
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(CrossTo(clip, key, fadeIn, fadeOut));
        }
        IEnumerator CrossTo(AudioClip clip, string key, float fadeIn, float fadeOut)
        {
            var from = _a; var to = _b; _a = to; _b = from;
            float f0 = _aFade; _bFade = f0; _aFade = 0;
            yield return null;   // a sting asked for in the same frame (a battle's end) sets _stingUntil first
            float delay = Mathf.Max(0, _stingUntil - Time.unscaledTime - R.StingTail);
            to.clip = clip;
            to.time = clip != null && key != null && _resume.TryGetValue(key, out var at) && at < clip.length ? at : 0;
            bool started = false;
            for (float t = 0; ; t += Time.unscaledDeltaTime)
            {
                _bFade = f0 * R.FadeOut(t / Mathf.Max(0.01f, fadeOut));
                float ti = t - delay;
                if (ti >= 0 && !started) { started = true; if (MusicVol > 0 && clip != null) to.Play(); }
                _aFade = clip != null && ti > 0 ? R.FadeIn(ti / Mathf.Max(0.01f, fadeIn)) : 0;
                if (t >= fadeOut && ti >= fadeIn) break;
                yield return null;
            }
            _aFade = clip != null ? 1 : 0; _bFade = 0; from.Stop(); _fade = null;
        }
        public void Sting(string key)
        {
            if (MusicVol <= 0 || !_tracks.TryGetValue(key, out var clip)) return;
            _sting.PlayOneShot(clip, Mathf.Min(1, MusicVol * 0.9f));
            _stingUntil = Time.unscaledTime + clip.length;
            Duck(R.DuckStingDb, clip.length * 0.8f);   // the beds step back under it too
        }
        // Battles: their track (battle, act2, titan; boss after its lair reveal); back to the menu theme
        // afterwards. Out of battle the campaign map and team select have their own calm theme.
        bool _inBattle;
        public void StartMusic(bool titan = false) => StartMusic(titan ? "titan" : "battle");
        public void StartMusic(string key) { _inBattle = true; Music(key, R.FadeBattleIn, R.FadeBattleOut); }
        public void StopMusic() { _inBattle = false; Music(MenuTrack, R.FadeAfterIn, R.FadeAfterOut); StopAmbience(); }
        string MenuTrack => _app != null && LoadCue(_app.EventCue) ? _app.EventCue : _app != null && (_app.Screen == ScreenId.Campaign || _app.Screen == ScreenId.Prep) ? "map" : "menu";
        // Event music (live ops LO1; audio director: a short layer over a theme, keys music_event_*): loaded the first time a
        // screen asks for it, and skipped for good when its file is not in the build (the normal track plays). Not in Tracks,
        // whose every key must have a file (SoundTests).
        readonly HashSet<string> _missingCues = new HashSet<string>();
        bool LoadCue(string cue)
        {
            if (string.IsNullOrEmpty(cue) || _missingCues.Contains(cue)) return false;
            if (_tracks.ContainsKey(cue)) return true;
            var c = Resources.Load<AudioClip>("Audio/" + cue);
            if (c == null) { _missingCues.Add(cue); return false; }
            _tracks[cue] = c; return true;
        }
        float _nextHome;
        void Update()
        {
            UpdateDuck();   // the effect buses' duck under an ultimate (Sound.cs Rules)
            if (!_inBattle && _app != null && _app.Screen != ScreenId.Battle && _track != MenuTrack && _track != null) Music(MenuTrack);
            // Home's bed follows the real time of day (re-checked every 10 s); other menus are quiet under their music
            if (_inBattle || _app == null || Time.unscaledTime < _nextHome) return;
            _nextHome = Time.unscaledTime + 10f;
            if (_app.Screen == ScreenId.Home) AmbienceBed(R.HomeBed(SkyClock.Current?.Band, System.DateTime.Now.Hour));
            else if (_bed != null && _bed.StartsWith("home_")) StopAmbience();
        }

        // Volume sliders apply at once (LateUpdate sets the levels; this starts or stops the sources).
        public void ApplyVolumes()
        {
            if (_amb.clip != null) { if (SfxVol <= 0) _amb.Stop(); else if (!_amb.isPlaying) _amb.Play(); }
            if (_fade != null) return;
            if (MusicVol <= 0) _a.Stop(); else if (!_a.isPlaying && _a.clip != null) _a.Play();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) { _a.Pause(); _b.Pause(); _amb.Pause(); foreach (var v in _pt) v.S.Pause(); }
            else
            {
                if (MusicVol > 0 && _a.clip != null) _a.UnPause();
                if (SfxVol > 0 && _amb.clip != null) _amb.UnPause();
                foreach (var v in _pt) if (v.S.clip != null) v.S.UnPause();
            }
        }

        // ---------------- positional scene loops ----------------
        // Fire props register as SceneryKit places them; the shoreline when Scenery lays the water. The nearest few (by
        // gain x distance roll-off) get a voice each, panned to where they stand on screen; voices fade, never cut.
        sealed class Point { public Transform T; public string Kind; public float Gain; public Vector3 Local; public float HalfWidth; }
        sealed class PointVoice { public AudioSource S; public Point P; public float Fade; }
        static readonly List<Point> _points = new List<Point>();
        readonly List<PointVoice> _pt = new List<PointVoice>();
        readonly Dictionary<string, AudioClip> _ptClips = new Dictionary<string, AudioClip>();

        // Build 47479345512 (smoke tour): a voice still fading out read the Transform of a prop that the scene change had
        // destroyed (NullReferenceException in Transform.get_position from Where). Points are now dropped three ways: the
        // prop's own OnDestroy (PointTag), every scene unload, and a Unity null check (destroyed objects compare == null)
        // before anything reads a point, including the voice that holds it. Hidden props (inactive) just fade out.
        public static void RegisterPoint(Transform t, string mesh)
        {
            float g = R.PointGain(mesh);
            if (t != null && g > 0) Add(new Point { T = t, Kind = "fire", Gain = g });
        }
        // The water's edge: a line along local x through `local` (half width in metres), heard from its nearest point.
        public static void RegisterWater(Transform t, Vector3 local, float halfWidth)
        {
            if (t != null) Add(new Point { T = t, Kind = "water", Gain = 0.8f, Local = local, HalfWidth = halfWidth });
        }
        static bool _unloadHooked;
        static void Add(Point p)
        {
            if (!_unloadHooked) { _unloadHooked = true; UnityEngine.SceneManagement.SceneManager.sceneUnloaded += _ => ClearPoints(); }
            _points.Add(p);
            if (p.T.GetComponent<PointTag>() == null) p.T.gameObject.AddComponent<PointTag>();
        }
        public static void Unregister(Transform t) => _points.RemoveAll(p => p.T == null || p.T == t);
        public static void ClearPoints() => _points.Clear();
        public static int PointCount => _points.Count;
        static bool Gone(Point p) => p == null || p.T == null;   // Unity's overloaded == : true for a destroyed object

        // Removes its prop's points when the prop is destroyed (scenery rebuilt, scene changed).
        sealed class PointTag : MonoBehaviour { void OnDestroy() => Unregister(transform); }

        static Vector3 Where(Point p, Vector3 ear)
        {
            if (Gone(p)) return ear + Vector3.up * 1000f;   // never read a destroyed transform; this distance rolls off to silence
            if (p.HalfWidth <= 0) return p.T.position;
            var a = p.T.TransformPoint(p.Local - Vector3.right * p.HalfWidth); var b = p.T.TransformPoint(p.Local + Vector3.right * p.HalfWidth);
            var ab = b - a; float k = Mathf.Clamp01(Vector3.Dot(ear - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return a + ab * k;
        }
        float Score(Point p, Vector3 ear) => p.Gain * R.Rolloff(Vector3.Distance(Where(p, ear), ear));

        readonly List<Point> _best = new List<Point>();
        void Points(float amb)
        {
            _points.RemoveAll(Gone);
            foreach (var v in _pt)   // a voice whose prop was destroyed stops now: there is nothing left to place it at
                if (v.P != null && Gone(v.P)) { v.P = null; v.Fade = 0; v.S.Stop(); v.S.volume = 0; }
            var cam = Camera.main;
            _best.Clear();
            if (cam != null && amb > 0)
            {
                var ear = cam.transform.position;
                foreach (var p in _points)
                {
                    if (!p.T.gameObject.activeInHierarchy || Score(p, ear) <= 0.01f) continue;
                    _best.Add(p);
                }
                _best.Sort((x, y) => Score(y, ear).CompareTo(Score(x, ear)));
                if (_best.Count > _pt.Count) _best.RemoveRange(_pt.Count, _best.Count - _pt.Count);
            }
            float dt = Time.unscaledDeltaTime;
            foreach (var v in _pt)
            {
                bool keep = v.P != null && _best.Contains(v.P);
                if (keep) _best.Remove(v.P);
                v.Fade = Mathf.MoveTowards(v.Fade, keep ? 1 : 0, dt / 0.4f);
                if (!keep && v.Fade <= 0) { v.P = null; if (v.S.isPlaying) v.S.Stop(); }
            }
            foreach (var v in _pt)   // free voices take the loudest unvoiced points
            {
                if (v.P != null || _best.Count == 0) continue;
                v.P = _best[0]; _best.RemoveAt(0);
                var clip = PointClip(v.P.Kind); if (clip == null) { v.P = null; continue; }
                v.S.clip = clip; v.S.time = Random.Range(0f, clip.length * 0.9f); v.S.pitch = Random.Range(0.94f, 1.06f); v.S.volume = 0; v.S.Play();
            }
            foreach (var v in _pt)
            {
                if (v.P == null || cam == null) continue;
                if (Gone(v.P)) { v.P = null; v.S.Stop(); continue; }
                var at = Where(v.P, cam.transform.position);
                v.S.volume = amb * v.P.Gain * R.Rolloff(Vector3.Distance(at, cam.transform.position)) * v.Fade;
                v.S.panStereo = PanOf(at) * (v.P.HalfWidth > 0 ? 0.5f : 1f);
            }
        }
        AudioClip PointClip(string kind)
        {
            if (_ptClips.TryGetValue(kind, out var c)) return c;
            c = PointLoops.TryGetValue(kind, out var file) ? Resources.Load<AudioClip>("Audio/" + file) : null;
            _ptClips[kind] = c;
            return c;
        }
    }
}
