// Android builds: put Google's mirror of Maven Central first in every repositories block of the generated Gradle
// project (AndroidMavenMirror.cs calls this after Unity writes the project). Editor-only: build tooling is not part of the
// game (and never goes through il2cpp). Plain C# with no Unity types, so Tests~ compiles this one file and checks it.
// Why (L213): Gradle fetches the Android build tools' own dependencies (kotlin-stdlib, asm, bouncycastle...) from
// repo.maven.apache.org on every CI build, and Maven Central answers GitHub's shared runner addresses with
// "429 Too Many Requests" in bursts that outlast a retry three minutes later. The mirror is Google's public copy of
// Maven Central (the one Maven's own documentation points to); a repository listed first is asked first, and anything
// it does not have (the Android Gradle plugin, Unity's own artifacts) falls through to the repositories Unity wrote.
using System.Text.RegularExpressions;

namespace Sigilbound.EditorTools
{
    public static class GradleMirror
    {
        public const string Url = "https://maven-central.storage-download.googleapis.com/maven2/";
        static readonly Regex Repositories = new Regex(@"^([ \t]*)repositories[ \t]*\{[ \t]*\r?$", RegexOptions.Multiline);

        // The text of a .gradle file with the mirror as the first entry of each "repositories {" block that opens on its
        // own line (the form Unity's templates use). blocks = how many were changed; 0 and the same text when the file
        // has none or already names the mirror (the callback can run twice on one project).
        public static string Patch(string gradle, out int blocks)
        {
            blocks = 0;
            if (string.IsNullOrEmpty(gradle) || gradle.Contains(Url)) return gradle;
            int n = 0;
            string eol = gradle.Contains("\r\n") ? "\r\n" : "\n";
            string patched = Repositories.Replace(gradle, m =>
            {
                n++;
                return m.Value.TrimEnd('\r') + eol + m.Groups[1].Value + "    maven { url \"" + Url + "\" }" + (m.Value.EndsWith("\r") ? "\r" : "");
            });
            blocks = n;
            return patched;
        }
    }
}
