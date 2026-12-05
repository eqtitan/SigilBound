// Android builds ask Google's mirror of Maven Central first (Core/GradleMirror.cs, L179): Maven Central's
// "429 Too Many Requests" failed the APK job and its retry on GitHub's runners (runs 47503583797 and 47513203114).
// After Unity generates the Gradle project, every .gradle file in its root and its module folders (settings.gradle,
// build.gradle, launcher/, unityLibrary/) gets the mirror as the first repository. The tester APK and the store bundle
// both go through here; the bytes fetched are the same files Maven Central serves.
#if UNITY_ANDROID
using System.IO;
using System.Linq;
using Sigilbound.Core;
using UnityEditor.Android;

namespace Sigilbound.EditorTools
{
    public sealed class AndroidMavenMirror : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 20;

        // path is the unityLibrary module; the Gradle project root is its parent.
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var root = Directory.GetParent(path)?.FullName ?? path;
            int files = 0, total = 0;
            var dirs = new[] { root }.Concat(Directory.GetDirectories(root));
            foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*.gradle")))
            {
                var text = File.ReadAllText(file);
                var patched = GradleMirror.Patch(text, out int blocks);
                if (blocks == 0) continue;
                File.WriteAllText(file, patched);
                files++; total += blocks;
            }
            if (total == 0) UnityEngine.Debug.LogWarning("Sigilbound: no repositories block found under " + root + "; Gradle will use Maven Central directly");
            else UnityEngine.Debug.Log($"Sigilbound: Maven Central mirror first in {total} repositories blocks of {files} Gradle files ({GradleMirror.Url})");
        }
    }
}
#endif
