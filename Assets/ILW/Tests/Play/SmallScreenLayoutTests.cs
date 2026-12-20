using System.Collections;
using System.Collections.Generic;
using ILW.Game;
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
        private static void AssertFits(Canvas canvas, string what)
        {
            var root = (RectTransform)canvas.transform;
            var r = root.rect;
            var corners = new Vector3[4];
            var checkedTexts = 0;
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || !g.gameObject.activeInHierarchy || InsideScroll(g.transform, root)) continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (var w in corners)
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
                Assert.GreaterOrEqual(t.fontSize, MinFont, what + "：" + Path(t.transform, root) + " の文字が小さい");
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
    }
}
