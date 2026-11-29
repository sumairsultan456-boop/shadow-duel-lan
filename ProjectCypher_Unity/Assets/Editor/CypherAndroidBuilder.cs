#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectCypher.EditorTools
{
    /// <summary>
    /// One-click and CLI batchmode Android APK build automation for Project Cypher.
    /// Configures package name, IL2CPP, ARM64 + ARMv7, Landscape orientation, generates
    /// MainScene.unity if missing, and compiles the release APK (compatible with both
    /// local Unity Editor builds and GameCI unity-builder BUILD_PATH).
    ///
    /// CLI usage:
    /// unity -batchmode -nographics -quit -projectPath . -executeMethod ProjectCypher.EditorTools.CypherAndroidBuilder.BuildAndroidApkCli
    /// </summary>
    public static class CypherAndroidBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainScene.unity";
        private const string DefaultOutputApkPath = "Builds/Android/ProjectCypher_ShadowDuel_LAN.apk";

        [MenuItem("Project Cypher/1. Configure Android Settings (IL2CPP + ARM64)")]
        public static void ConfigureAndroidSettings()
        {
            PlayerSettings.companyName = "CypherGhostStudios";
            PlayerSettings.productName = "Shadow Duel LAN";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.cypher.shadowduel.lan");
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.forceInternetPermission = true;
            EditorUserBuildSettings.buildAppBundle = false;

            EnsureShaderIncluded("Sprites/Default");
            EnsureShaderIncluded("Unlit/Color");
            EnsureShaderIncluded("Hidden/Internal-Colored");
            EnsureMainSceneExists();
            AssetDatabase.SaveAssets();
            Debug.Log("[CypherAndroidBuilder] Android PlayerSettings configured for com.cypher.shadowduel.lan.");
        }

        private static void EnsureShaderIncluded(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) return;

            var graphicsSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettings == null) return;

            var so = new SerializedObject(graphicsSettings);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null || !prop.isArray) return;

            for (int i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    return;
            }

            int idx = prop.arraySize;
            prop.InsertArrayElementAtIndex(idx);
            prop.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Project Cypher/2. Build Android APK (Release)")]
        public static void BuildAndroidApkMenu()
        {
            BuildAndroidApkInternal(false);
        }

        public static void BuildAndroidApkCli()
        {
            CypherSceneBootstrap.EnsureScene();
            bool ok = BuildAndroidApkInternal(true);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static string ResolveOutputApkPath()
        {
            string ciBuildPath = Environment.GetEnvironmentVariable("BUILD_PATH");
            if (!string.IsNullOrEmpty(ciBuildPath))
            {
                if (ciBuildPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                    return ciBuildPath;
                return Path.Combine(ciBuildPath, "ProjectCypher_ShadowDuel_LAN.apk");
            }
            return DefaultOutputApkPath;
        }

        private static bool BuildAndroidApkInternal(bool isCli)
        {
            ConfigureAndroidSettings();

            string outputApkPath = ResolveOutputApkPath();
            string outDir = Path.GetDirectoryName(outputApkPath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
                Directory.CreateDirectory(outDir);

            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4HC
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[CypherAndroidBuilder] APK build SUCCEEDED: {outputApkPath} ({summary.totalSize} bytes)");

                // Mirror to default local Builds/Android folder if CI built into BUILD_PATH
                if (isCli && !string.Equals(Path.GetFullPath(outputApkPath), Path.GetFullPath(DefaultOutputApkPath), StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        string localDir = Path.GetDirectoryName(DefaultOutputApkPath);
                        if (!string.IsNullOrEmpty(localDir) && !Directory.Exists(localDir))
                            Directory.CreateDirectory(localDir);
                        if (File.Exists(outputApkPath))
                            File.Copy(outputApkPath, DefaultOutputApkPath, true);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[CypherAndroidBuilder] Mirror copy to {DefaultOutputApkPath} skipped: {ex.Message}");
                    }
                }
                return true;
            }

            Debug.LogError($"[CypherAndroidBuilder] APK build FAILED: {summary.result} (Errors: {summary.totalErrors})");
            return false;
        }

        private static void EnsureMainSceneExists()
        {
            if (!Directory.Exists("Assets/Scenes"))
                Directory.CreateDirectory("Assets/Scenes");

            if (!File.Exists(ScenePath))
            {
                Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var rootGo = new GameObject("ProjectCypher_Root");
                rootGo.AddComponent<GameBootstrap>();
                EditorSceneManager.SaveScene(newScene, ScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }
    }
}
#endif
