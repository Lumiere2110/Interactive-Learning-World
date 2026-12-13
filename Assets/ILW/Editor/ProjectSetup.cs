using System;
using System.IO;
using ILW.Game;
using ILW.Visualization.LowPoly;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ILW.EditorTools
{
    /// <summary>
    /// プロジェクトの準備とビルド（メニュー「ILW」、またはコマンドラインの -executeMethod から）。
    /// シーンの中身はすべて実行時にコードで組み立てるので、ここで作るシーンは「GameBootstrap を置いただけ」。
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string MaterialPath = "Assets/ILW/Art/Resources/" + Palette.BaseMaterialPath + ".mat";
        public const string BuildPath = "Builds/Windows/InteractiveLearningWorld.exe";

        [MenuItem("ILW/Setup Project")]
        public static void Setup()
        {
            CreateBaseMaterial();
            CreateMainScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ILW] Setup 完了");
        }

        /// <summary>コマンドライン用：Setup のあと Windows 版をビルドする。失敗したら終了コード 1。</summary>
        public static void SetupAndBuildWindows()
        {
            Setup();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[ILW] Build: " + report.summary.result + " / " + report.summary.totalSize + " bytes / " + report.summary.totalErrors + " errors");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("ILW/Build Windows")]
        public static void BuildWindowsMenu() => SetupAndBuildWindows();

        private static void CreateBaseMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath) ?? throw new InvalidOperationException());
            var shader = Shader.Find("Standard") ?? throw new InvalidOperationException("Standard シェーダーが見つからない。");
            var mat = new Material(shader) { name = "ILW_Lit" };
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        private static void CreateMainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<GameBootstrap>();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? throw new InvalidOperationException());
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.productName = "Interactive Learning World";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
        }
    }
}
