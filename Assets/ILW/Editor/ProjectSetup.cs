using System;
using System.Linq;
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
        /// <summary>ALGORITHM LAB のシーン（キャンパスの情報棟の連絡通路から入る）。</summary>
        public const string LabScenePath = "Assets/Scenes/AlgorithmLab.unity";
        public const string EMScenePath = "Assets/Scenes/EMBuilding.unity";
        public static readonly string[] AllScenes = { ScenePath, LabScenePath, EMScenePath };
        public const string MaterialPath = "Assets/ILW/Art/Resources/" + Palette.BaseMaterialPath + ".mat";
        public const string BuildPath = "Builds/Windows/InteractiveLearningWorld.exe";

        [MenuItem("ILW/Setup Project")]
        public static void Setup()
        {
            ImportTextMeshProEssentials();
            CreateBaseMaterial();
            CreateMainScene();
            IncludeTextShaders();
            AssetDatabase.SaveAssets();
            Debug.Log("[ILW] Setup 完了");
        }

        /// <summary>コマンドライン用：Setup のあと Windows 版をビルドする。失敗したら終了コード 1。</summary>
        public static void SetupAndBuildWindows()
        {
            Setup();
            var options = new BuildPlayerOptions
            {
                scenes = AllScenes,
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

        public const string WebGLBuildPath = "Builds/WebGL";

        /// <summary>
        /// コマンドライン用：Setup のあと Web 版（WebGL）をビルドする。失敗したら終了コード 1。
        /// GitHub Pages は圧縮ファイル用の見出し（Content-Encoding）を付けられないので、gzip で圧縮し、
        /// ブラウザ側で展開する仕組み（decompressionFallback）を入れる。
        /// </summary>
        public static void SetupAndBuildWebGL()
        {
            Setup();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            // ファイル名を中身から作る。名前が毎回同じだと、公開し直した直後にブラウザが古いプログラムと新しいデータを混ぜて読み、起動しない
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            if (Directory.Exists(WebGLBuildPath)) Directory.Delete(WebGLBuildPath, true); // 前のビルドの別名のファイルを残さない
            var options = new BuildPlayerOptions
            {
                scenes = AllScenes,
                locationPathName = WebGLBuildPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                PatchIndexHtml(WebGLBuildPath + "/index.html", PlayerSettings.bundleVersion);
                CheckHashedNames(WebGLBuildPath);
            }
            Debug.Log("[ILW] Build WebGL: " + report.summary.result + " / " + report.summary.totalSize + " bytes / " + report.summary.totalErrors + " errors");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>
        /// Web 版の index.html を直す（Unity の既定のテンプレートから）。
        /// (1) 進捗の保存をブラウザに残す設定を有効にする。既定ではコメントで、保存がブラウザの保存場所（IndexedDB）に書き出されず再読み込みで消える。
        /// (2) マウスを画面に閉じ込める機能（ポインターロック）の失敗を、遊びを止める警告にしない。
        ///     ブラウザは Esc で外した直後などに失敗を返すことがあり、Unity は既定でそれを「エラーが起きた」という警告にしてしまう。
        /// (3) ページの題名と読み込み画面に版を出す。書き方はゲームの中（AppVersion）と同じ。
        /// </summary>
        public static void PatchIndexHtml(string indexHtml, string version)
        {
            var html = System.IO.File.ReadAllText(indexHtml);
            const string sync = "// config.autoSyncPersistentDataPath = true;";
            const string banner = "        showBanner: unityShowBanner,\n";
            const string loader = "      var loaderUrl = buildUrl";
            const string desktopSize = "        fullscreenContainer.style.width = \"960px\";\n        fullscreenContainer.style.height = \"600px\";";
            const string pageTitle = "<title>Unity Web Player | ";
            if (!html.Contains(desktopSize) || !html.Contains(pageTitle))
                throw new System.InvalidOperationException(indexHtml + " に画面の大きさを直す場所が無い（Unity のテンプレートが変わった？）。");
            // (3) PC でも、ブラウザの表示領域いっぱいに広げる（携帯向けの「いっぱいに広げる」見た目を使う。下の帯も出ない）
            html = html.Replace(desktopSize,
                "        // ILW：PC でもブラウザの表示領域いっぱいに広げる（下の帯は出さない）\n" +
                "        document.querySelector(\"#unity-container\").className = \"unity-mobile\";\n" +
                "        document.body.style.overflow = \"hidden\";\n" +
                "        document.body.style.background = \"#1F1F20\";");
            html = html.Replace(pageTitle, "<title>");
            // 版：題名と、読み込み中の進み具合の棒の下（前の版がブラウザに残っていないか、始まる前に分かる）
            var label = ILW.Game.AppVersion.Format(version);
            const string bar = "              <div id=\"unity-progress-bar-full\"></div>\n            </div>\n";
            var titleEnd = html.IndexOf("</title>", StringComparison.Ordinal);
            if (titleEnd < 0 || !html.Contains(bar))
                throw new InvalidOperationException(indexHtml + " に版を書く場所が無い（Unity のテンプレートが変わった？）。");
            html = html.Insert(titleEnd, " " + label);
            html = html.Replace(bar, bar +
                "            <div id=\"ilw-version\" style=\"width:154px;margin-top:12px;text-align:center;white-space:nowrap;color:#C8D2DE;font:14px sans-serif\">" + label + "</div>\n");
            if (!html.Contains("productVersion: \"" + version + "\""))
                throw new InvalidOperationException(indexHtml + " の productVersion が " + version + " と違う。");
            if (!html.Contains(sync) || !html.Contains(banner) || !html.Contains(loader))
                throw new System.InvalidOperationException(indexHtml + " に直す場所が無い（Unity のテンプレートが変わった？）。");
            html = html.Replace(sync, "config.autoSyncPersistentDataPath = true; // 進捗をブラウザに残す（ILW）");
            // ブラウザの requestPointerLock は失敗を Promise で返す。受け取る人がいないと Unity が「エラーが起きた」と警告するので、
            // 文言（ブラウザごとに違う）に頼らず、呼び出しそのものを包んで失敗をここで受け取る
            html = html.Replace(loader,
                "      // ILW：ポインターロックの失敗（Esc で外した直後の再要求など）をここで受け取り、コンソールへ記録する\n" +
                "      (function () {\n" +
                "        var original = Element.prototype.requestPointerLock;\n" +
                "        if (!original) return;\n" +
                "        Element.prototype.requestPointerLock = function () {\n" +
                "          var result = original.apply(this, arguments);\n" +
                "          if (result && typeof result.catch === \"function\") result.catch(function (e) { console.warn(\"[ILW] pointer lock: \" + e); });\n" +
                "          return result;\n" +
                "        };\n" +
                "      })();\n" +
                // (4) スマホの画面のキーボードで打つ入力欄（Unity が作る textarea）の、自動の大文字化・自動修正・候補・スペルの印を止める
                //     （C のコードを打つので、int が Int になったり言葉が直されたりしないように。M4）
                "      // ILW：Unity が作る入力欄（スマホのキーボード用）の自動の大文字化・自動修正を止める\n" +
                "      (function () {\n" +
                "        function plain(el) {\n" +
                "          if (!el || (el.tagName !== \"TEXTAREA\" && el.tagName !== \"INPUT\")) return;\n" +
                "          el.setAttribute(\"autocapitalize\", \"off\");\n" +
                "          el.setAttribute(\"autocorrect\", \"off\");\n" +
                "          el.setAttribute(\"autocomplete\", \"off\");\n" +
                "          el.setAttribute(\"spellcheck\", \"false\");\n" +
                "        }\n" +
                "        new MutationObserver(function (list) {\n" +
                "          list.forEach(function (m) { m.addedNodes.forEach(function (n) { plain(n); if (n.querySelectorAll) n.querySelectorAll(\"textarea,input\").forEach(plain); }); });\n" +
                "        }).observe(document.documentElement, { childList: true, subtree: true });\n" +
                "        document.addEventListener(\"focusin\", function (e) { plain(e.target); }, true);\n" +
                "      })();\n" + loader);
            html = html.Replace(banner, banner +
                "        // ILW：ポインターロックの失敗は遊びに影響しないので、警告を出さずにコンソールへ記録する（ほかのエラーは今までどおり）\n" +
                "        errorHandler: function(err, url, line) {\n" +
                "          if (/pointer ?lock|exited the lock|WrongDocumentError/i.test(String(err))) { console.warn(\"[ILW] pointer lock: \" + err); return true; }\n" +
                "          return false;\n" +
                "        },\n");
            System.IO.File.WriteAllText(indexHtml, html);
        }

        /// <summary>Web 版のファイル名がすべて中身から作った名前（32 文字）で、index.html がそのとおりに読むことを確かめる。</summary>
        public static void CheckHashedNames(string folder)
        {
            var html = File.ReadAllText(folder + "/index.html");
            foreach (var kind in new[] { "loader.js", "framework.js", "data", "wasm" })
            {
                var found = System.Text.RegularExpressions.Regex.Match(html, "\"/([0-9a-f]{32}\\." + System.Text.RegularExpressions.Regex.Escape(kind) + "[^\"]*)\"");
                if (!found.Success || !File.Exists(folder + "/Build/" + found.Groups[1].Value))
                    throw new InvalidOperationException(folder + " の " + kind + " の名前が、中身から作った名前になっていない。公開すると更新の直後に起動しないことがある。");
            }
        }

        [MenuItem("ILW/Build WebGL")]
        public static void BuildWebGLMenu() => SetupAndBuildWebGL();

        /// <summary>
        /// TextMeshPro の必須リソース（シェーダー・設定）。リポジトリに入れてあるので通常は何もしない。
        /// 無い場合、エディタでは取り込む。バッチ実行では取り込みが終わる前に終了してしまうので、エラーにする。
        /// 日本語のフォントは同梱せず、実行時に OS のフォントから作る。
        /// </summary>
        private static void ImportTextMeshProEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            if (Application.isBatchMode)
                throw new InvalidOperationException("Assets/TextMesh Pro が無い。エディタで ILW > Setup Project を実行するか、Window > TextMeshPro > Import TMP Essential Resources を実行すること。");
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            if (info == null) throw new InvalidOperationException("com.unity.ugui パッケージが見つからない。");
            var package = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            if (!File.Exists(package)) throw new FileNotFoundException("TMP の必須リソースが見つからない。", package);
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
            Debug.Log("[ILW] TextMeshPro の必須リソースを取り込んだ");
        }

        // 実行時に作るフォント（OS のフォントから作る TextMeshPro のフォント）が使うシェーダーを、ビルドに必ず入れる
        private static void IncludeTextShaders()
        {
            var names = new[] { "TextMeshPro/Distance Field", "TextMeshPro/Mobile/Distance Field" };
            var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(settings);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in names)
            {
                var shader = Shader.Find(name);
                if (shader == null) { Debug.LogWarning("[ILW] シェーダー " + name + " が見つからない"); continue; }
                var found = false;
                for (var i = 0; i < list.arraySize; i++) found |= list.GetArrayElementAtIndex(i).objectReferenceValue == shader;
                if (found) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedProperties();
        }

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

            // ALGORITHM LAB：同じ Game Core を、施設の設定だけ変えて置く
            var lab = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<GameBootstrap>().SetFacilityForScene(GameBootstrap.Facility.AlgorithmLab);
            EditorSceneManager.SaveScene(lab, LabScenePath);
            // 電磁気学研究棟：同じく施設の設定だけ変えて置く
            var em = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<GameBootstrap>().SetFacilityForScene(GameBootstrap.Facility.EMBuilding);
            EditorSceneManager.SaveScene(em, EMScenePath);
            EditorBuildSettings.scenes = AllScenes.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();

            PlayerSettings.productName = "Interactive Learning World";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            // 起動時は画面いっぱい（枠なし全画面）。設定でウィンドウに切り替えられる（そのときは 1600×900 前後）
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
        }
    }
}
