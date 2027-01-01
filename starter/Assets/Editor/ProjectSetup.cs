using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Marble.EditorTools
{
    /// <summary>One-shot project generation: art, audio, main scene and player settings.</summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        public static void Run()
        {
            ArtGenerator.Generate();

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera") { tag = "MainCamera" };
            var view = camera.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.16f, 0.1f, 0.16f);
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.AddComponent<AudioListener>();
            new GameObject("GameApp").AddComponent<GameApp>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "amber-craft";
            PlayerSettings.productName = "TerraceMarbles";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:Terrace";
            PlayerSettings.WebGL.dataCaching = false;

            Physics2D.simulationMode = SimulationMode2D.Script;
            AssetDatabase.SaveAssets();
            Debug.Log("[marble] project setup complete");
        }
    }
}
