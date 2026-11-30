using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

namespace ProjectCypher.EditorTools
{
    public static class CypherSceneBootstrap
    {
        public static void EnsureScene()
        {
            const string folder = "Assets/Scenes";
            const string path = folder + "/MainScene.unity";

            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            Scene scene;

            if (File.Exists(path))
            {
                scene = EditorSceneManager.OpenScene(
                    path, OpenSceneMode.Single);
            }
            else
            {
                scene = EditorSceneManager.NewScene(
                    NewSceneSetup.DefaultGameObjects,
                    NewSceneMode.Single);

                EditorSceneManager.SaveScene(scene, path);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(path, true)
            };

            AssetDatabase.SaveAssets();

            Debug.Log(
                "[CypherSceneBootstrap] Scene registered: " +
                path + " | Valid: " + scene.IsValid());
        }
    }
}
