using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.Lab.Runtime;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>
    /// スマホ対応 M2（docs/MOBILE_DESIGN.md）：小さい画面では、メニューと画面の表示を 1000×560 以上の基準で組み、
    /// 文字が小さすぎず（20 以上。横向きのスマホで 13px 相当以上）、どの画面も画面の外にはみ出さず、文が切れないこと。
    /// 大きさは、いちばん狭い 1000×560 と、細長いスマホ（19.5:9）の 1213×560 で確かめる。PC の画面は今のまま。
    /// </summary>
    [Timeout(600000)]
    public class SmallScreenLayoutTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private static readonly Vector2[] Sizes = { new Vector2(1000, 560), new Vector2(1213, 560) };
        public const int MinFont = 20;

        private IEnumerator Create(GameBootstrap.Facility facility, bool touch = true)
        {
            TouchControls.ForceTouch = touch;
            TouchControls.ScreenOverride = new Vector2Int(1280, 720);
            GameBootstrap.FacilityOverride = facility;
            GameBootstrap.SceneLoader = _ => { };
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            TouchControls.ForceTouch = null;
            TouchControls.ScreenOverride = null;
            UiKit.SmallScreen = false;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        /// <summary>画面（Canvas）を決まった大きさにする（本当の画面の大きさに関係なく並べ方を確かめるため）。</summary>
        private static void SetSize(Canvas canvas, Vector2 size)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvas.transform;
            rt.sizeDelta = size;
            Relayout(canvas);
        }

        private static void Relayout(Canvas canvas)
        {
            var rt = (RectTransform)canvas.transform;
            for (var i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var g in canvas.GetComponentsInChildren<LayoutGroup>(false)) LayoutRebuilder.MarkLayoutForRebuild((RectTransform)g.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>流せる一覧の中（見える所だけ出る）なら true。</summary>
        private static bool InsideScroll(Transform t, Transform root)
        {
            for (var p = t.parent; p != null && p != root; p = p.parent)
                if (p.GetComponent<RectMask2D>() != null) return true;
            return false;
        }

        /// <summary>見えている文字と板が画面の中に収まり、文字が小さすぎず、文が切れていないこと。</summary>
        private static void AssertFits(Canvas canvas, string what, int minFont = MinFont, bool scrolledText = false)
        {
            var root = (RectTransform)canvas.transform;
            var r = root.rect;
            var corners = new Vector3[4];
            var checkedTexts = 0;
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || !g.gameObject.activeInHierarchy) continue;
                // 流せる列の中は画面の外に出てよい（scrolledText なら、文字の大きさだけ確かめる）
                var scrolled = InsideScroll(g.transform, root);
                if (scrolled && !scrolledText) continue;
                g.rectTransform.GetWorldCorners(corners);
                if (!scrolled) foreach (var w in corners)
                {
                    var p = root.InverseTransformPoint(w);
                    Assert.IsTrue(p.x >= r.xMin - 1 && p.x <= r.xMax + 1 && p.y >= r.yMin - 1 && p.y <= r.yMax + 1,
                        what + "：" + Path(g.transform, root) + " が画面の外にはみ出す（" + p + "、画面 " + r.size + "）");
                }
                if (!(g is Text t) || string.IsNullOrEmpty(t.text)) continue;
                checkedTexts++;
                if (t.resizeTextForBestFit)
                {
                    // ボタンの文字は入りきらないと縮む。縮みすぎていないこと
                    Assert.GreaterOrEqual(BestFitSize(t), 18, what + "：" + Path(t.transform, root) + "「" + t.text + "」が縮みすぎ（高さ " + t.rectTransform.rect.height + "・幅 " + t.rectTransform.rect.width + "）");
                    continue;
                }
                Assert.GreaterOrEqual(t.fontSize, minFont, what + "：" + Path(t.transform, root) + " の文字が小さい");
                Assert.LessOrEqual(t.preferredHeight, t.rectTransform.rect.height + 2f, what + "：" + Path(t.transform, root) + "「" + t.text + "」が切れる");
                if (t.horizontalOverflow == HorizontalWrapMode.Overflow)
                    Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 2f, what + "：" + Path(t.transform, root) + "「" + t.text + "」が横にはみ出す");
            }
            Assert.Greater(checkedTexts, 0, what + "：文字が 1 つも無い");
        }

        /// <summary>今の大きさで、縮む文字が何の大きさになるか（前に作った文字の値は古いことがあるので、その場で作って計る）。</summary>
        private static int BestFitSize(Text t)
        {
            var gen = new TextGenerator();
            gen.Populate(t.text, t.GetGenerationSettings(t.rectTransform.rect.size));
            return gen.fontSizeUsedForBestFit;
        }

        private static string Path(Transform t, Transform root)
        {
            var s = t.name;
            for (var p = t.parent; p != null && p != root; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        /// <summary>
        /// 欄（流せる列）の中身が、欄の幅に収まること。欄の中の文字は 18 以上（PC と同じ大きさ。小さい画面の基準なので PC より大きく見える）で、切れないこと。
        /// 中の流せる箱（コードの欄）で横に流れる行は、その箱で切り取って見せるので見ない。
        /// </summary>
        /// <summary>欄の中の文字の問題（全部の教材を見てから、まとめて出す）。</summary>
        private static readonly List<string> paneIssues = new List<string>();

        private static void AssertPaneFits(RectTransform pane, string what)
        {
            var view = pane.GetComponentInChildren<RectMask2D>(false);
            Assert.IsNotNull(view, what + "：欄が流せない");
            var box = pane.rect;
            var corners = new Vector3[4];
            var texts = 0;
            foreach (var g in pane.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || !g.gameObject.activeInHierarchy) continue;
                var mask = g.GetComponentInParent<RectMask2D>();
                if (mask != view) continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (var w in corners)
                {
                    var x = pane.InverseTransformPoint(w).x;
                    Assert.IsTrue(x >= box.xMin - 1 && x <= box.xMax + 1, what + "：" + Path(g.transform, pane) + " が欄の幅からはみ出す（x " + x + "、欄 " + box.xMin + "〜" + box.xMax + "）");
                }
                if (!(g is Text t) || string.IsNullOrEmpty(t.text)) continue;
                texts++;
                if (t.resizeTextForBestFit)
                {
                    var used = BestFitSize(t);
                    if (used < 14) paneIssues.Add(what + "：" + Path(t.transform, pane) + "「" + t.text + "」が " + used + " に縮む");
                    continue;
                }
                // 列の文章は 18 以上（UiKit.Label）。表のマス（決まった大きさ）の見出しは PC と同じ 16〜17 のものがある
                if (t.fontSize < 16) paneIssues.Add(what + "：" + Path(t.transform, pane) + " の文字が " + t.fontSize);
                Assert.LessOrEqual(t.preferredHeight, t.rectTransform.rect.height + 2f, what + "：" + Path(t.transform, pane) + "「" + t.text + "」が切れる");
            }
            Assert.Greater(texts, 0, what + "：欄に文字が無い");
        }

        /// <summary>出せる欄をすべて順に出して、画面と欄に収まることを確かめる。</summary>
        private static void AssertAllPanes(Canvas canvas, SmallLessonLayout small, string what)
        {
            foreach (SmallLessonLayout.Pane pane in System.Enum.GetValues(typeof(SmallLessonLayout.Pane)))
            {
                if (!small.PaneButton(pane).gameObject.activeSelf) continue;
                small.Show(pane);
                Relayout(canvas);
                AssertFits(canvas, what + " " + pane + "（" + small.PaneLabel(pane) + "）");
                AssertPaneFits(small.PanePanel(pane), what + " " + pane);
            }
            small.Show(SmallLessonLayout.Pane.Left);
        }

        private Canvas Menus => game.Menus.GetComponent<Canvas>();
        private Canvas Hud => game.Hud.GetComponent<Canvas>();

        [UnityTest]
        public IEnumerator スマホのとき_メニューと画面の表示は小さい画面の基準で作られる()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            Assert.IsTrue(UiKit.SmallScreen);
            foreach (var c in new[] { Menus, Hud })
            {
                var scaler = c.GetComponent<CanvasScaler>();
                Assert.AreEqual(UiKit.SmallReference, scaler.referenceResolution, c.name);
                Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode, c.name);
            }
        }

        [UnityTest]
        public IEnumerator PCでは今までどおりの基準()
        {
            yield return Create(GameBootstrap.Facility.Campus, touch: false);
            Assert.IsFalse(UiKit.SmallScreen);
            Assert.AreEqual(new Vector2(1920, 1080), Menus.GetComponent<CanvasScaler>().referenceResolution);
        }

        [UnityTest]
        public IEnumerator タイトル_設定_メニュー_出口の確認が収まる()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            Assert.AreEqual(GameState.Title, game.States.State);
            foreach (var size in Sizes)
            {
                game.Menus.ShowTitle(true, "3つの棟・3つの部屋・3つの教材\n操作：左側で移動　右側をなぞって視点　右下のボタンで調べる・跳ぶ");
                SetSize(Menus, size);
                AssertFits(Menus, "タイトル " + size);

                game.Menus.ShowSettings(new GameSettings());
                Relayout(Menus);
                AssertFits(Menus, "設定 " + size);
                Assert.IsNull(game.Menus.FindButton("Settings_SensitivityPlus"), "スマホではマウスの感度を出さない");
                game.Menus.HideSettings();

                game.Menus.ShowPause(true);
                Relayout(Menus);
                AssertFits(Menus, "メニュー（教材の中） " + size);

                game.Menus.ShowConfirmExit("キャンパスに戻りますか？", "情報棟の連絡通路に出ます。");
                Relayout(Menus);
                AssertFits(Menus, "出口の確認 " + size);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator 研究室の教材の一覧が収まり_一覧の文も切れない()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            foreach (var size in Sizes)
                foreach (var room in game.LabPlan.Rooms)
                {
                    if (room.Id == "library" || room.Id == "free-lab") continue; // 準備中で端末に教材が無い
                    game.UseTerminal(game.Lab.TerminalOf(room.Id));
                    SetSize(Menus, size);
                    AssertFits(Menus, room.Id + " " + size);
                    // 一覧の中の文（流して読む）：ボタンに収まっていること
                    foreach (var b in game.Menus.GetComponentsInChildren<Button>(false))
                    {
                        if (!b.name.StartsWith("Pick_") || b.name == "Pick_Cancel") continue;
                        var t = b.GetComponentInChildren<Text>();
                        Assert.LessOrEqual(t.preferredHeight, t.rectTransform.rect.height + 2f, room.Id + "：" + b.name + " の文が切れる");
                    }
                    game.CancelChoosing();
                    yield return null;
                }
        }

        [UnityTest]
        public IEnumerator ゲームパッドとマップが収まり_場所の名前も切れない()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            game.OpenTablet();
            foreach (var size in Sizes)
            {
                SetSize(game.Tablet.Canvas, size);
                game.Tablet.ShowHome();
                Relayout(game.Tablet.Canvas);
                AssertFits(game.Tablet.Canvas, "ホーム " + size);
                game.Tablet.Launch("map");
                foreach (var f in game.WorldMap.Facilities)
                foreach (var l in f.Floors)
                {
                    game.MapApp.Show(f.Facility, l.Number);
                    yield return null;
                    Relayout(game.Tablet.Canvas);
                    yield return null;
                    AssertFits(game.Tablet.Canvas, f.Name + l.Label + " " + size);
                    foreach (var p in l.Places)
                    {
                        game.MapApp.Ask(p);
                        Relayout(game.Tablet.Canvas);
                        AssertFits(game.Tablet.Canvas, "確認 " + p.Id + " " + size);
                    }
                    game.MapApp.Decline();
                }
            }
        }

        [UnityTest]
        public IEnumerator 歩くときの表示が収まる()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            game.StartGame();
            yield return null;
            game.Hud.SetPrompt("数学棟の集合と関係室のドアを開ける");
            game.Hud.SetHint("画面をなぞると視点を動かせます");
            game.Hud.ShowNotice("ドアの近く（ドアが動く所）から離れてから閉めてください。");
            foreach (var size in Sizes)
            {
                SetSize(Hud, size);
                AssertFits(Hud, "歩くときの表示 " + size);
            }
            Assert.AreEqual(GameHud.TouchHelp, game.Hud.HelpText);
        }

        // ---------------------------------------------------------------- M3 教材の画面

        private Canvas Algo => game.AlgoPanel.GetComponent<Canvas>();
        private Canvas Lesson => game.LessonPanel.GetComponent<Canvas>();

        [UnityTest]
        public IEnumerator スマホでは_教材の画面は欄を1つずつ出し_右の窓に図を映す()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            game.OpenAlgorithm(LessonId.Parse("info.sort.bubble"));
            var small = game.AlgoPanel.Small;
            Assert.IsNotNull(small, "スマホの並べ方で作る");
            Assert.AreEqual(UiKit.SmallReference, Algo.GetComponent<CanvasScaler>().referenceResolution);
            // 欄は 1 つだけ出る。切り替えボタンの名前は欄の見出し
            Assert.AreEqual(SmallLessonLayout.Pane.Left, small.Shown);
            Assert.IsTrue(small.PanePanel(SmallLessonLayout.Pane.Left).gameObject.activeSelf);
            Assert.IsFalse(small.PanePanel(SmallLessonLayout.Pane.Right).gameObject.activeSelf);
            Assert.AreEqual("定義", small.PaneLabel(SmallLessonLayout.Pane.Left));
            Assert.AreEqual("メリット", small.PaneLabel(SmallLessonLayout.Pane.Right));
            small.PaneButton(SmallLessonLayout.Pane.Right).onClick.Invoke();
            Assert.IsFalse(small.PanePanel(SmallLessonLayout.Pane.Left).gameObject.activeSelf);
            Assert.IsTrue(small.PanePanel(SmallLessonLayout.Pane.Right).gameObject.activeSelf);
            // 概要（見出しの説明）は「概要」の欄に出る
            small.PaneButton(SmallLessonLayout.Pane.Info).onClick.Invoke();
            Assert.AreEqual(game.AlgoPanel.SummaryText, small.InfoText.text);
            StringAssert.Contains(game.AlgoPanel.Content.Summary.Substring(0, 6), small.InfoText.text);

            // 3D の図は、欄の右の窓に映す（カメラの描く範囲を窓に合わせる）
            yield return null;
            var cam = UnityEngine.Camera.main;
            Assert.Greater(cam.rect.xMin, 0.3f, "カメラは欄の右から描く");
            Assert.LessOrEqual(cam.rect.xMax, 1.0001f);
            Assert.Greater(cam.rect.width, 0.2f);
            Assert.Less(cam.rect.yMax, 1f, "上の帯の下まで");

            // 再生の操作が無い段階（理論）では窓を下まで、ある段階では操作の上まで
            Assert.AreEqual(SmallLessonLayout.Margin, small.Bottom);
            game.AlgoPanel.SelectTab(AlgoLessonPanel.Tab.Animation);
            Assert.AreEqual(AlgoLessonPanel.SmallBottom, small.Bottom);

            // コード実験室を上に開く間と、閉じた後は、カメラは画面全体を描く
            game.OpenLessonCodeFromLesson("info.sort.bubble", game.AlgoPanel.Variant);
            yield return null;
            Assert.AreEqual(new Rect(0, 0, 1, 1), cam.rect, "コード実験室の間");
            game.CloseCodeLab();
            yield return null;
            Assert.Greater(cam.rect.xMin, 0.3f, "教材に戻ると窓に戻る");
            game.CloseLesson();
            yield return null;
            Assert.AreEqual(new Rect(0, 0, 1, 1), cam.rect, "教材を閉じた後");
        }

        [UnityTest]
        public IEnumerator PCでは_教材の画面は今までどおり()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab, touch: false);
            game.OpenAlgorithm(LessonId.Parse("info.sort.bubble"));
            Assert.IsNull(game.AlgoPanel.Small);
            Assert.AreEqual(new Vector2(1920, 1080), Algo.GetComponent<CanvasScaler>().referenceResolution);
            yield return null;
            Assert.AreEqual(new Rect(0, 0, 1, 1), UnityEngine.Camera.main.rect);
            game.CloseLesson();
            game.StartGame();
        }

        [UnityTest]
        public IEnumerator すべてのLABの教材の_すべての段階と欄が収まる()
        {
            paneIssues.Clear();
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            var first = true;
            foreach (var id in game.LabLessonOrder)
            {
                game.OpenAlgorithm(LessonId.Parse(id));
                var small = game.AlgoPanel.Small;
                SetSize(Algo, Sizes[0]);
                foreach (AlgoLessonPanel.Tab tab in System.Enum.GetValues(typeof(AlgoLessonPanel.Tab)))
                {
                    game.AlgoPanel.SelectTab(tab);
                    AssertAllPanes(Algo, small, id + " " + tab);
                    if (first)
                    {
                        // 細長い画面でも（窓が広がるだけ）
                        SetSize(Algo, Sizes[1]);
                        AssertAllPanes(Algo, small, id + " " + tab + " " + Sizes[1]);
                        SetSize(Algo, Sizes[0]);
                    }
                }
                first = false;
                Algo.renderMode = RenderMode.ScreenSpaceOverlay;
                game.CloseLesson();
                yield return null;
            }
            Assert.IsEmpty(paneIssues, string.Join("\n", paneIssues.Distinct().Take(60)));
        }

        [UnityTest]
        public IEnumerator キャンパスの授業の画面が収まり_お知らせはある時だけ出る()
        {
            paneIssues.Clear();
            yield return Create(GameBootstrap.Facility.Campus);
            game.StartGame();
            yield return null;
            foreach (var id in new[] { "math.sets.binary-relation", "info.graph.shortest-path", ILW.Lessons.Eng.Circuit.CircuitLesson.IdText })
            {
                game.OpenLesson(LessonId.Parse(id));
                var small = game.LessonPanel.Small;
                Assert.IsNotNull(small, id);
                foreach (var size in Sizes)
                {
                    SetSize(Lesson, size);
                    AssertAllPanes(Lesson, small, id + " " + size);
                }
                var bar = Lesson.transform.Find("BottomBar");
                Assert.AreEqual(!string.IsNullOrEmpty(game.LessonPanel.NoticeText), bar.gameObject.activeSelf, id + "：お知らせの帯");
                game.LessonPanel.ShowMessage("この操作はできません。先に頂点を選んでください。");
                Assert.IsTrue(bar.gameObject.activeSelf, id + "：お知らせがあると帯を出す");
                Assert.AreEqual(LessonPanel.SmallNotice, small.Bottom);
                Relayout(Lesson);
                AssertFits(Lesson, id + " お知らせ");
                Lesson.renderMode = RenderMode.ScreenSpaceOverlay;
                game.CloseLesson();
                yield return null;
            }
            Assert.IsEmpty(paneIssues, string.Join("\n", paneIssues.Distinct().Take(60)));
        }

        // ---------------------------------------------------------------- M4 コード実験室

        private Canvas Lab => game.CodeLab.GetComponent<Canvas>();

        [UnityTest]
        public IEnumerator スマホでは_コード実験室は4つの欄を切り替えて出し_どの欄も収まる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            game.OpenCodeLab();
            var lab = game.CodeLab;
            Assert.IsNotNull(lab.Small, "スマホの並べ方で作る");
            Assert.AreEqual(UiKit.SmallReference, Lab.GetComponent<CanvasScaler>().referenceResolution);
            Assert.AreEqual(4, lab.Small.Count);
            Assert.AreEqual(CodeLabPanel.SmallPane.Code, lab.ShownPane);
            foreach (var size in Sizes)
            {
                SetSize(Lab, size);
                for (var i = 0; i < lab.Small.Count; i++)
                {
                    lab.Small.Show(i);
                    for (var k = 0; k < lab.Small.Count; k++) Assert.AreEqual(k == i, lab.Small.Pane(k).gameObject.activeSelf, "欄は 1 つだけ出る");
                    Relayout(Lab);
                    // 欄の文章はスマホで 18 以上（UiKit.Label）
                    AssertFits(Lab, "コード実験室 " + (CodeLabPanel.SmallPane)i + " " + size, 18, true);
                    if (i == (int)CodeLabPanel.SmallPane.Results)
                    {
                        var box = (RectTransform)lab.Small.Pane(i).GetComponentsInChildren<Image>(true).First(x => x.name == "OutputBox").transform;
                        Assert.GreaterOrEqual(box.rect.height, CodeLabPanel.SmallOutputHeight - 0.5f, "出力の箱が押しつぶされない " + size);
                    }
                }
                lab.ShowPicker(true);
                Relayout(Lab);
                AssertFits(Lab, "教材のコードの一覧 " + size, 18, true);
                lab.ShowPicker(false);
            }
            Lab.renderMode = RenderMode.ScreenSpaceOverlay;

            // 実行すると結果の欄、誤りの行へ移るとコードの欄、ひな形を読み込むとコードの欄
            lab.Small.Show((int)CodeLabPanel.SmallPane.Tools);
            lab.FindButton("Run").onClick.Invoke();
            Assert.AreEqual(CodeLabPanel.SmallPane.Results, lab.ShownPane);
            lab.GoToLine(2);
            Assert.AreEqual(CodeLabPanel.SmallPane.Code, lab.ShownPane);
            lab.Small.Show((int)CodeLabPanel.SmallPane.Tools);
            yield return null;
            lab.FindButton("Sample_" + ILW.CLang.CodeSamples.All[1].Id).onClick.Invoke();
            Assert.AreEqual(CodeLabPanel.SmallPane.Code, lab.ShownPane);

            // 1 歩ずつ見ている間の記憶の図（リスト：箱・ポインタの矢印）も収まり、マスの文字が縮みすぎない
            lab.LoadSample("list");
            lab.FindButton("StepInto").onClick.Invoke();
            Assert.AreEqual(CodeLabPanel.SmallPane.Code, lab.ShownPane, "1 歩ずつ見始めたら、光る行のあるコードの欄");
            for (var i = 0; i < 200 && lab.ShownMemory.Heap.Count < 3; i++)
            {
                lab.StepInto();
                for (var k = 0; k < 600 && (lab.StepPending || lab.GoingToEnd); k++) yield return null;
            }
            Assert.GreaterOrEqual(lab.ShownMemory.Heap.Count, 3);
            lab.Small.Show((int)CodeLabPanel.SmallPane.Memory);
            yield return null;
            yield return null;
            Assert.Greater(lab.ArrowCount, 0, "記憶の図を出したら矢印を描く");
            foreach (var size in Sizes)
            {
                SetSize(Lab, size);
                Relayout(Lab);
                AssertFits(Lab, "記憶の図（リスト） " + size, 18, true);
            }
            Lab.renderMode = RenderMode.ScreenSpaceOverlay;
            lab.Cancel();
            game.CloseCodeLab();
        }

        [UnityTest]
        public IEnumerator スマホのキーボードの曲がった引用符と長い横線は_Cの記号に直し_日本語のコメントは残す()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            game.OpenCodeLab();
            var editor = game.CodeLab.Editor;
            // 代入も、打ったのと同じ検査を通る（スマホの入力欄は、変わるたびに全部の文字を入れ直す）
            editor.text = "// 日本語のコメント\nprintf(\u201Chi\u201D); char c = \u2018a\u2019; i\u2014;";
            Assert.AreEqual("// 日本語のコメント\nprintf(\"hi\"); char c = 'a'; i--;", editor.text);
            game.CloseCodeLab();
        }

        [Test]
        public void 引用符と横線の直し方()
        {
            Assert.AreEqual('"', CodeInput.Straighten('\u201C'));
            Assert.AreEqual('"', CodeInput.Straighten('\u201D'));
            Assert.AreEqual('\'', CodeInput.Straighten('\u2019'));
            Assert.AreEqual('-', CodeInput.Straighten('\u2013'));
            Assert.AreEqual('x', CodeInput.Straighten('x'));
            Assert.AreEqual('あ', CodeInput.Straighten('あ'));
            Assert.AreEqual("for (i = n; i > 0; i--) a--;", CodeInput.ExpandDashes("for (i = n; i > 0; i\u2014) a\u2014;"));
            Assert.AreEqual(1, CodeInput.DashesBefore("a\u2014b\u2014", 2));
        }

        [UnityTest]
        public IEnumerator PCでは_コード実験室は今までどおりで_打った日本語は入らない()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab, touch: false);
            game.OpenCodeLab();
            Assert.IsNull(game.CodeLab.Small);
            Assert.IsNull(game.CodeLab.ShownPane);
            game.CodeLab.Editor.text = "int x = あ; printf(\u201Chi\u201D);";
            Assert.AreEqual("int x = ; printf(\"hi\");", game.CodeLab.Editor.text, "PC で打った日本語は今までどおり入らない。曲がった引用符は直す");
            game.CloseCodeLab();
        }
    }
}
