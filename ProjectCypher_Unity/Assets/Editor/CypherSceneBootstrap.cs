using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

namespace ProjectCypher.EditorTools
{
    [InitializeOnLoad]
    public static class CypherSceneBootstrap
    {
        private const string ScenePath = "Assets/Scenes/MainMenu.unity";

        static CypherSceneBootstrap()
        {
            EditorApplication.delayCall += EnsureScene;
        }

        private static void EnsureScene()
        {
            if (!Directory.Exists("Assets/Scenes"))
                Directory.CreateDirectory("Assets/Scenes");

            if (!File.Exists(ScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(
                    NewSceneSetup.DefaultGameObjects,
                    NewSceneMode.Single
                );

                GameObject camera = GameObject.Find("Main Camera");

                if (camera != null)
                    camera.name = "Main Camera";

                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.Refresh();
        }
    }
}
