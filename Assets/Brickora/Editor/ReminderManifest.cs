#if UNITY_EDITOR && UNITY_ANDROID
using System;
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace Brickora.Editor
{
    // The daily reminder plans its notes again after a phone restart, which
    // needs RECEIVE_BOOT_COMPLETED. Google Mobile Ads removes that permission
    // from every library manifest (tools:node="remove"), the notifications
    // package's included, so the app's own manifest declares it: the app
    // outranks all libraries when the manifests are merged.
    sealed class ReminderManifest : IPostGenerateGradleAndroidProject
    {
        const string Boot = "android.permission.RECEIVE_BOOT_COMPLETED";
        public int callbackOrder => 900;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file = Path.Combine(path, "..", "launcher", "src", "main", "AndroidManifest.xml");
            if (!File.Exists(file)) { Debug.LogWarning("Brickora: no launcher manifest at " + file + "; reminders will not survive a restart."); return; }
            var text = File.ReadAllText(file);
            if (text.Contains(Boot)) return;
            int at = text.IndexOf("<application", StringComparison.Ordinal);
            if (at < 0) { Debug.LogWarning("Brickora: launcher manifest has no <application>; RECEIVE_BOOT_COMPLETED not added."); return; }
            text = text.Insert(at, "<uses-permission android:name=\"" + Boot + "\" tools:node=\"replace\" />\n  ");
            if (!text.Contains("xmlns:tools")) text = text.Replace("<manifest ", "<manifest xmlns:tools=\"http://schemas.android.com/tools\" ");
            File.WriteAllText(file, text);
            Debug.Log("BRICKORA_BOOT_PERMISSION added to the launcher manifest");
        }
    }
}
#endif
