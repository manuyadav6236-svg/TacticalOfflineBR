#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TacticalBR.EditorTools
{
    /// <summary>
    /// Headless CLI & menu-bar Android APK builder optimized for low-end ARM64 phones (IL2CPP + OpenGLES3).
    /// CLI example: -executeMethod TacticalBR.EditorTools.BuildAndroidAPK.Build
    /// </summary>
    public static class BuildAndroidAPK
    {
        private const string DefaultScenePath = "Assets/_Game/Scenes/Maps/SmokeTest_Arena.unity";
        private const string DefaultOutputPath = "Builds/Android/TacticalOfflineBR.apk";

        [MenuItem("Tools/TacticalBR/Build Android APK")]
        public static void Build()
        {
            string outputPath = GetArgValue("-customBuildPath", GetArgValue("-buildPath", DefaultOutputPath));
            if (string.IsNullOrWhiteSpace(outputPath))
                outputPath = DefaultOutputPath;
            if (!outputPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                outputPath = Path.Combine(outputPath, "TacticalOfflineBR.apk");

            string outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            // Guarantee a playable wired scene exists even on a fresh CI checkout
            if (!File.Exists(DefaultScenePath))
            {
                Debug.Log("[BuildAndroidAPK] Scene missing, running TacticalBRSceneBuilder.BuildSmokeTestScene()...");
                TacticalBRSceneBuilder.BuildSmokeTestScene();
            }

            ConfigureAndroidPlayerSettings();

            string[] scenes = { DefaultScenePath };
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[BuildAndroidAPK] Building Android APK -> {outputPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildAndroidAPK] SUCCEEDED ({summary.totalSize / (1024f * 1024f):F1} MB) in {summary.totalTime.TotalSeconds:F1}s");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[BuildAndroidAPK] FAILED: {summary.result} ({summary.totalErrors} errors)");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static void ConfigureAndroidPlayerSettings()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false; // Direct installable .apk

            PlayerSettings.companyName = "TacticalOfflineBR";
            PlayerSettings.productName = "TacticalBR Offline";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.tacticalbr.offline");

            // IL2CPP + ARM64 for smooth 60 FPS mobile performance
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            // Landscape gaming orientation
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Low-end mobile friendly graphics API (broad compatibility across budget GPUs)
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

            // Strip unused engine code aggressively for compact offline APK size
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Medium);
        }

        private static string GetArgValue(string argName, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], argName, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return fallback;
        }
    }
}
#endif
