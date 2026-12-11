// Where the model loader finds content delivered after install (Core/ContentPack.cs has the rules; plan in APK_SIZE.md).
// Step 1: the tester build's download folder, persistentDataPath/packs/hd, read only when its manifest was made for this
// exact build. Nothing downloads into it yet, so today every read still comes from StreamingAssets. The store build will
// add Play's fast-follow pack path (AndroidAssetPacks.GetAssetPackPath("hd")) here; it never gets a downloader (SB_STORE).
using System;
using System.IO;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class ContentPacks
    {
        static bool _loaded;
        static PackManifest _hd;
        static string _hdRoot;
        static int _build;

        public static string HdRoot => Path.Combine(Application.persistentDataPath, "packs", ContentPack.Hd);

        // The full path of the pack's copy of a StreamingAssets/Models file, or null to read the APK's copy.
        public static string Find(string modelsFile)
        {
            if (!_loaded) Load();
            if (_hd == null) return null;
            return ContentPack.Serves(_hd, _build, modelsFile, Size) ? Path.Combine(_hdRoot, ContentPack.Key(modelsFile)) : null;
        }

        static long Size(string key)
        {
            try { var fi = new FileInfo(Path.Combine(_hdRoot, key)); return fi.Exists ? fi.Length : -1; }
            catch (Exception) { return -1; }
        }

        // Once per run (a pack that lands mid-run is picked up after a restart in step 1; the live swap comes with the
        // downloader). Any problem means "no pack": the APK copy is always there.
        static void Load()
        {
            _loaded = true;
            try
            {
                var info = Resources.Load<TextAsset>("BuildInfo"); // written by BuildScript at build time
                if (info == null || !int.TryParse(info.text.Trim(), out _build) || _build <= 0) return;
                _hdRoot = HdRoot;
                var mf = Path.Combine(_hdRoot, ContentPack.ManifestName);
                if (!File.Exists(mf)) return;
                var m = PackManifest.Parse(File.ReadAllText(mf));
                if (m.Build != _build) { Debug.Log($"SBPACK hd: manifest is for build {m.Build}, this is {_build}: ignored"); return; }
                _hd = m;
                Debug.Log($"SBPACK hd: {m.Files.Count} files, {m.TotalBytes / 1e6:0.0} MB for build {_build}");
            }
            catch (Exception e) { Debug.LogWarning("SBPACK hd: manifest unreadable, using the APK copies: " + e.Message); _hd = null; }
        }
    }
}
