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
}
