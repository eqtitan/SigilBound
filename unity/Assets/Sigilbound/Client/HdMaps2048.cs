// Sharper hero art as a download after install (technical artist, 2026-12-05; owner decision 2026-12-04).
// The APK keeps every hero's 1024 px maps. After the Home screen has settled, and never during a battle, this fetches a
// small manifest from the public "hero-hd-2048" GitHub pre-release (anonymous, like the Updater; no key anywhere) and
// then the 2048 px albedo and normal maps it lists, one file at a time, into persistentDataPath/hd2048. Every file is
// checked against the manifest (size, KTX2 header, 2048 x 2048, sha256) before it is kept, and again before it is shown.
// The maps are used on the hero page only (High and Ultra): battles keep 1024, where a hero is 100-250 px tall.
// Anything missing, wrong or failed falls back to the 1024 maps silently (one SBHD2048 log line).
// Settings > Graphics > "Sharper hero art": Wi-Fi only (default) / Always / Off. Rules and formats: Core/Hd2048.cs.
// Play Store builds leave this file out (SB_STORE): they will get the same files as an on-demand Play asset pack.
#if !SB_STORE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class HdMaps2048 : MonoBehaviour
    {
        const string Base = "https://github.com/eqtitan/SigilBound/releases/download/hero-hd-2048/";
        const string ManifestName = "hd2048.txt", KMode = "sb.hd2048.mode", KChecked = "sb.hd2048.checked";
        const float PollSeconds = 20f, RecheckHours = 24f, RetrySeconds = 600f;
        public static bool Available => true;

        static HdMaps2048 _i;
        App _app;
        List<Hd2048File> _files = new List<Hd2048File>();
        readonly HashSet<string> _have = new HashSet<string>();   // files on disk that passed the full check this session
        float _retryAt;
        CharacterView _shown;

        public static Hd2048Mode Mode
        {
            get => (Hd2048Mode)Mathf.Clamp(PlayerPrefs.GetInt(KMode, 0), 0, 2);
            set { PlayerPrefs.SetInt(KMode, (int)value); PlayerPrefs.Save(); }
        }
        public static string Dir => Path.Combine(Application.persistentDataPath, "hd2048");
        // For Settings: how much is on the device.
        public static string Status => _i == null || _i._files.Count == 0 ? "" : $"{_i._have.Count} of {_i._files.Count} files on this device";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            return;
#else
            if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.WindowsPlayer) return;
            var go = new GameObject("Sigilbound Hd2048");
            DontDestroyOnLoad(go);
            _i = go.AddComponent<HdMaps2048>();
#endif
        }

        static int Tier => Quality.I != null ? Quality.I.Tier : 2;
        bool Busy => _app == null || _app.Screen != ScreenId.Home || (_app.Battle != null && _app.Battle.InProgress) || HeroModels.Loading;

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(8f);   // let the first Home screen load its team first
            ReadCachedManifest();
            while (true)
            {
                if (_app == null) _app = FindFirstObjectByType<App>();
                bool online = Application.internetReachability != NetworkReachability.NotReachable;
                bool wifi = Application.internetReachability == NetworkReachability.ReachableViaLocalAreaNetwork;
                if (Time.realtimeSinceStartup >= _retryAt && Hd2048.MayDownload(Mode, wifi, online, Tier, Busy))
                    yield return Sync();
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
        }

        void ReadCachedManifest()
        {
            try
            {
                string p = Path.Combine(Dir, ManifestName);
                if (File.Exists(p)) _files = Hd2048.Parse(File.ReadAllText(p));
            }
            catch (Exception e) { Debug.Log("SBHD2048 cached manifest not read: " + e.Message); }
        }

        // One step: refresh the manifest when it is a day old, then fetch at most one missing file.
        IEnumerator Sync()
        {
            double now = (DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalHours;
            double.TryParse(PlayerPrefs.GetString(KChecked, "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double last);
            if (_files.Count == 0 || now - last > RecheckHours)
            {
                byte[] body = null;
                yield return Get(Base + ManifestName, 64 * 1024, b => body = b);
                if (body == null) { _retryAt = Time.realtimeSinceStartup + RetrySeconds; yield break; }
                var errors = new List<string>();
                var parsed = Hd2048.Parse(System.Text.Encoding.UTF8.GetString(body), errors);
                if (errors.Count > 0) { Debug.Log("SBHD2048 manifest rejected: " + errors[0]); _retryAt = Time.realtimeSinceStartup + RetrySeconds; yield break; }
                _files = parsed;
                try { Directory.CreateDirectory(Dir); File.WriteAllBytes(Path.Combine(Dir, ManifestName), body); } catch (Exception) { }
                PlayerPrefs.SetString(KChecked, now.ToString(System.Globalization.CultureInfo.InvariantCulture)); PlayerPrefs.Save();
                RemoveStale();
            }
            foreach (var f in _files)
            {
                if (_have.Contains(f.File)) continue;
                string path = Path.Combine(Dir, f.File);
                if (File.Exists(path))
                {
                    bool ok = false;
                    yield return Check(path, f, r => ok = r);
                    if (ok) { _have.Add(f.File); continue; }
                    try { File.Delete(path); } catch (Exception) { }
                }
                if (Busy) yield break;   // the player moved on: carry on next time
                byte[] data = null;
                yield return Get(Base + f.File, Hd2048.MaxFileBytes, b => data = b);
                if (data == null) { _retryAt = Time.realtimeSinceStartup + RetrySeconds; yield break; }
                string why = null; bool good = false;
                var t = Task.Run(() => good = Hd2048.Verify(data, f, out why));
                while (!t.IsCompleted) yield return null;
                if (!good) { Debug.Log($"SBHD2048 {f.File} rejected: {why}"); _retryAt = Time.realtimeSinceStartup + RetrySeconds; yield break; }
                try
                {
                    Directory.CreateDirectory(Dir);
                    string tmp = path + ".part";
                    File.WriteAllBytes(tmp, data);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
                    _have.Add(f.File);
                    Debug.Log($"SBHD2048 {f.File} downloaded ({data.Length / 1048576.0:0.0} MB), {_have.Count} of {_files.Count}");
                }
                catch (Exception e) { Debug.Log("SBHD2048 could not save " + f.File + ": " + e.Message); _retryAt = Time.realtimeSinceStartup + RetrySeconds; }
                yield break;   // one file per step: the next poll takes the next one
            }
        }

        // Files the manifest no longer lists (a re-baked hero) are removed, so the folder never grows without bound.
        void RemoveStale()
        {
            try
            {
                if (!Directory.Exists(Dir)) return;
                var keep = new HashSet<string> { ManifestName };
                foreach (var f in _files) keep.Add(f.File);
                foreach (var p in Directory.GetFiles(Dir)) if (!keep.Contains(Path.GetFileName(p))) File.Delete(p);
                _have.RemoveWhere(n => !keep.Contains(n));
            }
            catch (Exception) { }
        }

        static IEnumerator Get(string url, long maxBytes, Action<byte[]> done)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 120;
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    if ((long)req.downloadedBytes > maxBytes) { req.Abort(); break; }   // never more than one of our files
                    yield return null;
                }
                done(req.result == UnityWebRequest.Result.Success && req.downloadHandler.data != null && req.downloadHandler.data.LongLength <= maxBytes ? req.downloadHandler.data : null);
            }
        }

        static IEnumerator Check(string path, Hd2048File f, Action<bool> done, Action<byte[]> bytesOut = null)
        {
            byte[] data = null; bool ok = false;
            var t = Task.Run(() =>
            {
                try { data = File.ReadAllBytes(path); ok = Hd2048.Verify(data, f, out _); } catch (Exception) { ok = false; }
            });
            while (!t.IsCompleted) yield return null;
            bytesOut?.Invoke(ok ? data : null);
            done(ok);
        }

        // ---------- showing the maps: the hero page ----------
        void Update()
        {
            if (_app == null || _files.Count == 0) return;
            var v = _app.HeroPageView;
            if (v == _shown) return;
            _shown = v;
            if (v != null && Hd2048.MayUse(Mode, Tier)) StartCoroutine(Show(v));
        }

        IEnumerator Show(CharacterView v)
        {
            float until = Time.realtimeSinceStartup + 20f;
            while (v != null && v.Hero == null && Time.realtimeSinceStartup < until) yield return null;   // the model is still loading
            if (v == null || v.Hero == null || v.Unit == null || v.Unit.Template == null) yield break;
            string id = v.Unit.Template.Id;
            Hd2048File alb = _files.Find(f => f.Hero == id && f.Map == "albedo"), nrm = _files.Find(f => f.Hero == id && f.Map == "normal");
            if (alb == null) yield break;
            byte[] albBytes = null, nrmBytes = null; bool ok = false;
            yield return Check(Path.Combine(Dir, alb.File), alb, r => ok = r, b => albBytes = b);
            if (!ok) yield break;   // not downloaded yet, or damaged: the 1024 map stays
            if (nrm != null) yield return Check(Path.Combine(Dir, nrm.File), nrm, r => { }, b => nrmBytes = b);
            Texture2D albTex = null, nrmTex = null;
            yield return HeroModels.LoadKtxMap(albBytes, false, t => albTex = t);
            if (nrmBytes != null) yield return HeroModels.LoadKtxMap(nrmBytes, true, t => nrmTex = t);
            if (albTex == null || v == null || v != _shown) { if (albTex) Destroy(albTex); if (nrmTex) Destroy(nrmTex); yield break; }
            var applied = v.gameObject.AddComponent<Hd2048Applied>();
            applied.Apply(v, albTex, nrmTex);
            Debug.Log($"SBHD2048 {id}: hero page uses the downloaded 2048 maps (albedo{(nrmTex != null ? " + normal" : "")}, dl)");
        }
    }

    // Lives on the hero page's figure: its renderers draw a copy of the hero material with the 2048 maps, and the copy and
    // the textures are freed with the figure (the shared 1024 material and its cache are never touched).
    public sealed class Hd2048Applied : MonoBehaviour
    {
        readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>();
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BumpMap = Shader.PropertyToID("_BumpMap");

        public void Apply(CharacterView v, Texture2D albedo, Texture2D normal)
        {
            _own.Add(albedo); if (normal != null) _own.Add(normal);
            albedo.filterMode = FilterMode.Trilinear; albedo.anisoLevel = 4;
            if (normal != null) normal.filterMode = FilterMode.Trilinear;
            var copies = new Dictionary<Material, Material>();
            foreach (var r in v.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty(BaseMap) || !m.HasProperty("_BumpScale") || m.name.EndsWith("_Hollow", StringComparison.Ordinal)) continue;
                if (!copies.TryGetValue(m, out var c))
                {
                    c = new Material(m) { name = m.name + "_2048" };
                    c.SetTexture(BaseMap, albedo); c.mainTexture = albedo;
                    if (normal != null && m.GetTexture(BumpMap) != null) c.SetTexture(BumpMap, normal);
                    copies[m] = c; _own.Add(c);
                }
                r.sharedMaterial = c;
            }
        }

        void OnDestroy() { foreach (var o in _own) if (o != null) Destroy(o); }
    }
}
#else
namespace Sigilbound.Client
{
    // Play Store builds: no download from GitHub (the store build will use an on-demand Play asset pack instead).
    public static class HdMaps2048
    {
        public static bool Available => false;
        public static Sigilbound.Core.Hd2048Mode Mode { get => Sigilbound.Core.Hd2048Mode.Off; set { } }
        public static string Status => "";
    }
}
#endif
