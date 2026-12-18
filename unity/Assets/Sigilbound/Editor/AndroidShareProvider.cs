// Declares the feedback-screenshot provider (Plugins/Android/SigilboundShareProvider.java) in the Android manifest, in
// both the tester APK and the Play Store bundle: Send feedback > Share shares the picture from the game's own cache
// through a content:// URI, so nothing is written to the phone's Pictures folder (privacy review, stages 17+18).
// Not exported; grantUriPermissions so the share intent can hand the receiving app read access to that one URI.
// It adds NO permission (StoreBuildTests / TelemetryTests check this file).
#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Sigilbound.EditorTools
{
    public sealed class AndroidShareProvider : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        public const string Provider = "com.sigilbound.feedback.SigilboundShareProvider";
        public int callbackOrder => 12;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) { UnityEngine.Debug.LogWarning("Sigilbound: no manifest at " + manifest); return; }
            var doc = new XmlDocument();
            doc.Load(manifest);
            var app = doc.DocumentElement.SelectSingleNode("application") as XmlElement;
            if (app == null) { UnityEngine.Debug.LogWarning("Sigilbound: no <application> in " + manifest); return; }
            foreach (XmlNode n in app.SelectNodes("provider"))
                if (n.Attributes?["android:name"]?.Value == Provider) return;
            // ${applicationId} is filled in by the manifest merger; Client/Feedback.cs builds the same authority.
            var p = doc.CreateElement("provider");
            p.SetAttribute("name", Android, Provider);
            p.SetAttribute("authorities", Android, "${applicationId}.sbshare");
            p.SetAttribute("exported", Android, "false");
            p.SetAttribute("grantUriPermissions", Android, "true");
            app.AppendChild(p);
            doc.Save(manifest);
            UnityEngine.Debug.Log("Sigilbound: feedback share provider is in the manifest (no permission)");
        }
    }
}
#endif
