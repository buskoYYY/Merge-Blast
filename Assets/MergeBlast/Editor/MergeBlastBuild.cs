using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MergeBlast.EditorTools
{
    public static class MergeBlastBuild
    {
        const string ApkPath = "Builds/MergeBlast.apk";

        [MenuItem("MergeBlast/Apply Android Settings")]
        public static void ApplySettings()
        {
            PlayerSettings.companyName = "MergeBlast";
            PlayerSettings.productName = "Merge Blast";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mergeblast.prototype");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
            Debug.Log("[MergeBlast] Android settings applied (portrait, IL2CPP, ARM64).");
        }

        [MenuItem("MergeBlast/Reset Progress (PlayerPrefs)")]
        public static void ResetProgress()
        {
            PlayerPrefs.DeleteAll();
            Debug.Log("[MergeBlast] Progress reset.");
        }

        [MenuItem("MergeBlast/Build Android APK")]
        public static void BuildApk()
        {
            ApplySettings();
            Directory.CreateDirectory("Builds");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[MergeBlast] APK built: {Path.GetFullPath(ApkPath)} ({report.summary.totalSize / (1024 * 1024)} MB)");
                EditorUtility.RevealInFinder(ApkPath);
            }
            else
            {
                Debug.LogError($"[MergeBlast] Build failed: {report.summary.result}, errors: {report.summary.totalErrors}");
            }
        }
    }
}
