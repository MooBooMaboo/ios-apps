using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Duskline.Setup
{
    /// The Duskline menu. From a command line: Unity -batchmode -quit -projectPath . -executeMethod Duskline.Setup.Builds.QuestFromCommandLine
    public static class Builds
    {
        [MenuItem("Duskline/Build Quest APK", priority = 1)] static void Quest() => Build(BuildTarget.Android, "Builds/Duskline.apk", BuildOptions.None);
        [MenuItem("Duskline/Build and run on the headset", priority = 2)] static void Run() => Build(BuildTarget.Android, "Builds/Duskline.apk", BuildOptions.AutoRunPlayer);
        [MenuItem("Duskline/Build for this PC", priority = 20)] static void Pc() => Build(BuildTarget.StandaloneWindows64, "Builds/PC/Duskline.exe", BuildOptions.None);

        public static void QuestFromCommandLine()
        {
            SetUp.Everything();
            if (!Build(BuildTarget.Android, "Builds/Duskline.apk", BuildOptions.None)) EditorApplication.Exit(1);
        }

        public static void WindowsFromCommandLine()
        {
            SetUp.Everything();
            if (!Build(BuildTarget.StandaloneWindows64, "Builds/PC/Duskline.exe", BuildOptions.None)) EditorApplication.Exit(1);
        }

        static bool Build(BuildTarget target, string to, BuildOptions options)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Tell("Unity cannot build for " + target + " yet. In Unity Hub: Installs > the gear by this version > Add modules > " + (target == BuildTarget.Android ? "Android Build Support, with both boxes under it." : "Windows Build Support."));
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = false;
            BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { SetUp.Scene }, locationPathName = to, target = target, targetGroup = group, options = options });
            if (r.summary.result != BuildResult.Succeeded) { Tell("The build stopped with " + r.summary.totalErrors + " error(s). The Console window has the details."); return false; }
            Debug.Log("Duskline: built " + Path.GetFullPath(to) + ", " + (r.summary.totalSize / 1048576) + " MB");
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(to);
            return true;
        }

        static void Tell(string text) { Debug.LogError("Duskline: " + text); if (!Application.isBatchMode) EditorUtility.DisplayDialog("Duskline", text, "OK"); }
    }

    /// With Quest Pro on the list, Unity's OpenXR package makes every headset ask for eye tracking and marks it as required.
    /// The game never looks at your eyes and Quest 3 has no eye tracking, so both lines go. Runs after the package has written its manifest.
    class NoEyeTracking : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1000;
        const string ANDROID = "http://schemas.android.com/apk/res/android";

        public void OnPostGenerateGradleAndroidProject(string library)
        {
            if (Link.READY) Ask(Path.Combine(library, "src", "main", "AndroidManifest.xml"), "android.permission.CHANGE_WIFI_MULTICAST_STATE");       // friends on the same Wi-Fi: see Main.Ears
            string path = Path.Combine(library, "xrmanifest.androidlib", "AndroidManifest.xml");
            if (!File.Exists(path)) return;
            var doc = new System.Xml.XmlDocument(); doc.Load(path);
            var gone = new System.Collections.Generic.List<System.Xml.XmlNode>();
            foreach (System.Xml.XmlNode n in doc.DocumentElement.ChildNodes)
                if (n is System.Xml.XmlElement e && e.GetAttribute("name", ANDROID).IndexOf("eye_tracking", StringComparison.OrdinalIgnoreCase) >= 0) gone.Add(e);
            foreach (System.Xml.XmlNode n in gone) doc.DocumentElement.RemoveChild(n);
            if (gone.Count > 0) doc.Save(path);
        }

        static void Ask(string path, string permission)
        {
            var doc = new System.Xml.XmlDocument(); doc.Load(path);
            foreach (System.Xml.XmlNode n in doc.DocumentElement.ChildNodes) if (n is System.Xml.XmlElement e && e.GetAttribute("name", ANDROID) == permission) return;
            System.Xml.XmlElement ask = doc.CreateElement("uses-permission"); ask.SetAttribute("name", ANDROID, permission);
            doc.DocumentElement.AppendChild(ask); doc.Save(path);
        }
    }
}
