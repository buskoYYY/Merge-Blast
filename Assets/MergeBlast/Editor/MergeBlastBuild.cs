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
            ApplyIcons();
            Debug.Log("[MergeBlast] Android settings applied (portrait, IL2CPP, ARM64, icons).");
        }

        const string IconDir = "Assets/MergeBlast/Icon";
        const string IconPath = IconDir + "/icon.jpg";
        const string AdaptiveFgPath = IconDir + "/adaptive_fg.png";
        const string AdaptiveBgPath = IconDir + "/adaptive_bg.png";

        [MenuItem("MergeBlast/Apply Icons")]
        public static void ApplyIcons()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null)
            {
                Debug.LogWarning($"[MergeBlast] Icon not found at {IconPath}");
                return;
            }
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

#if UNITY_ANDROID
            GenerateAdaptiveLayers();
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveFgPath);
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveBgPath);
            var target = NamedBuildTarget.Android;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var pi in icons)
                {
                    // Adaptive icons take [background, foreground]; legacy/round take the full artwork.
                    if (pi.maxLayerCount >= 2) pi.SetTextures(bg, fg);
                    else pi.SetTextures(icon);
                }
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
#endif
        }

#if UNITY_ANDROID
        /// <summary>
        /// Launchers mask adaptive icons to the central ~61% circle, which would cut off the "8" balls.
        /// Foreground = artwork shrunk with a soft round edge; background = flat colour from the artwork's border.
        /// </summary>
        static void GenerateAdaptiveLayers()
        {
            if (File.Exists(AdaptiveFgPath) && File.Exists(AdaptiveBgPath)) return;

            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(IconPath));

            Color border = Color.clear;
            int samples = 0;
            for (int i = 0; i < src.width; i += 8)
            {
                border += src.GetPixel(i, 4) + src.GetPixel(i, src.height - 5) + src.GetPixel(4, i) + src.GetPixel(src.width - 5, i);
                samples += 4;
            }
            border /= samples;
            border.a = 1f;

            const int size = 432;
            const float scale = 0.6f;
            const float fadeFrom = 0.27f, fadeTo = 0.33f;
            var fg = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var bg = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var fgPx = new Color[size * size];
            var bgPx = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size - 0.5f, ny = (y + 0.5f) / size - 0.5f;
                float u = nx / scale + 0.5f, v = ny / scale + 0.5f;
                Color c = Color.clear;
                if (u >= 0f && u <= 1f && v >= 0f && v <= 1f)
                {
                    c = src.GetPixelBilinear(u, v);
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    c.a = 1f - Mathf.Clamp01((d - fadeFrom) / (fadeTo - fadeFrom));
                }
                fgPx[y * size + x] = c;
                bgPx[y * size + x] = border;
            }
            fg.SetPixels(fgPx);
            bg.SetPixels(bgPx);
            File.WriteAllBytes(AdaptiveFgPath, fg.EncodeToPNG());
            File.WriteAllBytes(AdaptiveBgPath, bg.EncodeToPNG());
            AssetDatabase.ImportAsset(AdaptiveFgPath);
            AssetDatabase.ImportAsset(AdaptiveBgPath);
        }
#endif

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
