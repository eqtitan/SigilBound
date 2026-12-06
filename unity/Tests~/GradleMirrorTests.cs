// The Maven Central mirror in Android builds (Editor/GradleMirror.cs, Editor/AndroidMavenMirror.cs; L213): the mirror goes
// first in every repositories block of the Gradle files Unity 6 generates, nothing else changes, and a second pass is a no-op.
#if SB_GRADLE_MIRROR   // CoreTests.csproj defines it when Editor/GradleMirror.cs is checked out (not in the sims job)
using System;
using System.IO;
using System.Linq;
using Sigilbound.EditorTools;

static class GradleMirrorTests
{
    // The shape of Unity 6's settingsTemplate.gradle after its placeholders are filled in.
    const string Settings = @"pluginManagement {
    repositories {
        gradlePluginPortal()
        google()
        mavenCentral()
    }
}

include ':launcher', ':unityLibrary'

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.PREFER_SETTINGS)
    repositories {
        google()
        mavenCentral()
        flatDir {
            dirs ""${project(':unityLibrary').projectDir}/libs""
        }
    }
}
";

    public static void Run(Action<bool, string> check)
    {
        string unix = Settings.Replace("\r\n", "\n");
        string p = GradleMirror.Patch(unix, out int blocks);
        string line = "maven { url \"" + GradleMirror.Url + "\" }";
        var lines = p.Split('\n');
        int[] at = Enumerable.Range(0, lines.Length).Where(i => lines[i].Trim() == line).ToArray();
        check(blocks == 2 && at.Length == 2 && at.All(i => lines[i - 1].TrimEnd().EndsWith("repositories {")) && lines[at[0] + 1].Trim() == "gradlePluginPortal()" && lines[at[1] + 1].Trim() == "google()",
            "gradle mirror: Google's Maven Central mirror is the first repository of both blocks in settings.gradle");
        check(lines[at[0]].StartsWith("        maven") && p.Replace("        " + line + "\n", "") == unix,
            "gradle mirror: only the mirror lines are added, indented like the block's entries");
        check(GradleMirror.Patch(p, out int again) == p && again == 0, "gradle mirror: a second pass changes nothing");
        string win = unix.Replace("\n", "\r\n"), pw = GradleMirror.Patch(win, out int wb);
        check(wb == 2 && !pw.Replace("\r\n", "").Contains("\n") && !pw.Replace("\r\n", "").Contains("\r") && pw.Replace("\r\n", "\n") == p,
            "gradle mirror: Windows line endings are kept");
        check(GradleMirror.Patch("android {\n    namespace 'x'\n}\n", out int none) == "android {\n    namespace 'x'\n}\n" && none == 0 && GradleMirror.Patch("", out _) == "" && GradleMirror.Patch(null, out _) == null,
            "gradle mirror: a file without a repositories block is left alone");
        check(GradleMirror.Url.StartsWith("https://") && GradleMirror.Url.EndsWith("/maven2/"), "gradle mirror: the mirror is an https Maven 2 repository");

        // The build hook is there, runs for both Android builds (no SB_STORE condition) and patches the project root and its modules.
        string dir = AppContext.BaseDirectory, repo = null;
        for (int i = 0; i < 9 && dir != null && repo == null; i++, dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, ".github", "workflows", "sigilbound-unity.yml"))) repo = dir;
        if (repo == null) { check(true, "gradle mirror: repo not here (hook check skipped)"); return; }
        string hook = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Editor", "AndroidMavenMirror.cs"));
        check(hook.Contains(": IPostGenerateGradleAndroidProject") && hook.Contains("GradleMirror.Patch(") && hook.Contains("Directory.GetParent(path)") && hook.Contains("\"*.gradle\"") && !hook.Contains("SB_STORE")
            && !Directory.GetFiles(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Core"), "*Gradle*", SearchOption.AllDirectories).Any(),
            "gradle mirror: the Android build hook patches every .gradle file of the generated project, tester and store builds alike, and lives in the editor code only");
    }
}
#endif
