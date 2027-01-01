using System;
using System.Collections.Generic;
using ILW.Learning.Core.ModelExplanation;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.ModelExplanation
{
    /// <summary>
    /// 通常のシミュレーターと分離した「モデル解説モード」画面。
    /// 画面中央に動くモデルを大きく表示し、2行以内の同期字幕・再生/一時停止/巻戻し/場面選択/速度変更・
    /// 解説終了後の関連シミュレーター起動を PC・小画面の双方に最適化した配置で提供する。
    /// </summary>
    public sealed class ModelExplanationScreen : MonoBehaviour
    {
        private static readonly Color TheaterBg = new Color(0.05f, 0.08f, 0.13f, 1f);
        private static readonly Color StageBg = new Color(0.09f, 0.14f, 0.21f, 1f);
        private static readonly Color SubtitleBg = new Color(0.04f, 0.06f, 0.10f, 0.96f);
        private static readonly Color AccentCyan = new Color(0.24f, 0.68f, 0.95f, 1f);
        private static readonly Color AccentGold = new Color(0.96f, 0.78f, 0.26f, 1f);
        private static readonly Color CtaGreen = new Color(0.16f, 0.56f, 0.38f, 1f);

        private IModelExplanationProvider provider;
        private ModelExplanationPlayback playback;
        private RectTransform stage;
        private Text counterText, subtitle1, subtitle2, completeBannerText;
        private GameObject completeBanner;
        private RectTransform timelineFill;
        private Button playPauseBtn, speedSlowBtn, speedNormalBtn, speedFastBtn, openSimBtn;
        private readonly List<Button> sceneButtons = new List<Button>();
        private int lastRenderedScene = -1;
        private int lastRenderedBucket = -1;
        private bool closed;

        public ModelExplanationPlayback Playback => playback;
        public string SubtitleLine1Text => subtitle1 != null ? subtitle1.text : "";
        public string SubtitleLine2Text => subtitle2 != null ? subtitle2.text : "";
        public int DisplayedSubtitleLines =>
            (string.IsNullOrEmpty(SubtitleLine1Text) ? 0 : 1) + (string.IsNullOrEmpty(SubtitleLine2Text) ? 0 : 1);

        public event Action CloseRequested;
        public event Action<ModelExplanationScene> OpenSimulatorRequested;

        public static ModelExplanationScreen Create(IModelExplanationProvider provider, bool autoPlay = true)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            var scenes = provider.CreateExplanationScenes();
            var canvas = UiKit.CreateCanvas("ModelExplanationScreen", 38, compact: true);
            var screen = canvas.gameObject.AddComponent<ModelExplanationScreen>();
            screen.provider = provider;
            screen.playback = new ModelExplanationPlayback(scenes, autoPlay);
            screen.Build(canvas.transform);
            screen.SyncVisuals(forceModel: true);
            return screen;
        }

        private void Build(Transform root)
        {
            bool compact = UiKit.SmallScreen;
            var bg = UiKit.CreatePanel("ExpBackdrop", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TheaterBg);
            var col = bg.rectTransform;
            UiKit.MakeColumn(col, UiKit.Pick(6f, 3f), UiKit.Pick(10, 5));

            // 1. ヘッダー帯（題名・場面カウンタ・シミュレーター起動・閉じる）
            var header = UiKit.Row(col, "ExpHeader", UiKit.Pick(44f, 34f));
            var title = UiKit.Label(header, "ExpTitle", "モデル解説：" + provider.ExplanationTitle,
                UiKit.Pick(22, 16), UiKit.TextColor);
            title.supportRichText = false;
            var titleLe = title.gameObject.GetComponent<LayoutElement>() ?? title.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;

            counterText = UiKit.Label(header, "ExpCounter", "", UiKit.Pick(17, 14), AccentGold, TextAnchor.MiddleCenter);
            counterText.supportRichText = false;
            var cntLe = counterText.gameObject.GetComponent<LayoutElement>() ?? counterText.gameObject.AddComponent<LayoutElement>();
            cntLe.preferredWidth = UiKit.Pick(110f, 74f);
            cntLe.flexibleWidth = 0f;

            var topSim = UiKit.Button(header, "ExpOpenSimulatorTop", compact ? "シミュへ" : "シミュレーターへ",
                RequestOpenSimulator, UiKit.Pick(17, 14));
            var topSimLe = topSim.gameObject.GetComponent<LayoutElement>() ?? topSim.gameObject.AddComponent<LayoutElement>();
            topSimLe.preferredWidth = UiKit.Pick(170f, 92f);
            topSimLe.flexibleWidth = 0f;

            var closeBtn = UiKit.Button(header, "ExpClose", "閉じる", RequestClose, UiKit.Pick(17, 14));
            var closeLe = closeBtn.gameObject.GetComponent<LayoutElement>() ?? closeBtn.gameObject.AddComponent<LayoutElement>();
            closeLe.preferredWidth = UiKit.Pick(96f, 66f);
            closeLe.flexibleWidth = 0f;

            // 2. 場面選択バー
            var sceneRow = UiKit.Row(col, "ExpSceneBar", UiKit.Pick(36f, 28f));
            int sceneFont = UiKit.Pick(15, 12);
            for (int i = 0; i < playback.SceneCount; i++)
            {
                int idx = i;
                var sc = playback.Scenes[i];
                string btnLabel = compact ? ShortLabel(sc.Title) : sc.Title;
                var b = UiKit.Button(sceneRow, "ExpScene_" + i, btnLabel, () =>
                {
                    playback.SelectScene(idx);
                    SyncVisuals(forceModel: true);
                }, sceneFont);
                var bt = b.GetComponentInChildren<Text>();
                if (bt != null)
                {
                    bt.resizeTextForBestFit = true;
                    bt.resizeTextMinSize = 10;
                    bt.resizeTextMaxSize = sceneFont;
                }
                sceneButtons.Add(b);
            }

            // 3. 中央の大きな動くモデルステージ（画面の主役）
            var stagePanel = UiKit.CreatePanel("ExpModelStageFrame", col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, StageBg);
            var stageLe = stagePanel.gameObject.AddComponent<LayoutElement>();
            stageLe.flexibleHeight = 1f;
            stageLe.minHeight = UiKit.Pick(300f, 140f);
            UiKit.MakeColumn(stagePanel.rectTransform, 0f, 0);
            var topRail = UiKit.CreatePanel("ExpStageAccent", stagePanel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentCyan);
            topRail.raycastTarget = false;
            UiKit.Height(topRail, 3f);

            stage = UiKit.CreateRect("ExpModelStage", stagePanel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var innerLe = stage.gameObject.AddComponent<LayoutElement>();
            innerLe.flexibleHeight = 1f;
            innerLe.flexibleWidth = 1f;

            // 4. 同期字幕バー（厳格に 2 行以内・画面サイズに応じて高さ最適化）
            var subCard = UiKit.CreatePanel("ExpSubtitleCard", col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, SubtitleBg);
            UiKit.Height(subCard, UiKit.Pick(74f, 52f));
            var leftAccent = UiKit.CreatePanel("ExpSubtitleAccent", subCard.transform,
                Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), AccentGold);
            leftAccent.raycastTarget = false;
            var subCol = UiKit.CreateRect("ExpSubtitleLines", subCard.transform,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-12f, -4f));
            UiKit.MakeColumn(subCol, 2f, 0);
            subtitle1 = CreateSubtitleLine(subCol, "ExpSubtitleLine1", UiKit.Pick(21, 15), UiKit.TextColor);
            subtitle2 = CreateSubtitleLine(subCol, "ExpSubtitleLine2", UiKit.Pick(19, 14), new Color(0.84f, 0.90f, 0.96f, 1f));

            // 5. 解説完了バナー（最終場面完了後に強調表示し関連シミュレーターへ誘導）
            var donePanel = UiKit.CreatePanel("ExpCompleteBanner", col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.09f, 0.30f, 0.22f, 0.98f));
            completeBanner = donePanel.gameObject;
            var doneRow = donePanel.rectTransform;
            var hlg = doneRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.padding = new RectOffset(12, 12, 4, 4);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            UiKit.Height(donePanel, UiKit.Pick(46f, 36f));
            completeBannerText = UiKit.Label(doneRow, "ExpCompleteText",
                "解説が完了しました。関連シミュレーターで実際に操作して確かめましょう。",
                UiKit.Pick(18, 13), Color.white);
            completeBannerText.supportRichText = false;
            var dLe = completeBannerText.gameObject.GetComponent<LayoutElement>() ?? completeBannerText.gameObject.AddComponent<LayoutElement>();
            dLe.flexibleWidth = 1f;
            var doneBtn = UiKit.Button(doneRow, "ExpOpenSimulator", "関連シミュレーターを開く ▶", RequestOpenSimulator, UiKit.Pick(18, 14));
            UiKit.SetButtonColor(doneBtn, CtaGreen);
            var dbLe = doneBtn.gameObject.GetComponent<LayoutElement>() ?? doneBtn.gameObject.AddComponent<LayoutElement>();
            dbLe.preferredWidth = UiKit.Pick(250f, 178f);
            dbLe.flexibleWidth = 0f;
            openSimBtn = doneBtn;
            completeBanner.SetActive(false);

            // 6. 進行バー＋操作ボタンバー（PC は 1 行、小画面は押しやすい 2 行）
            var track = UiKit.CreatePanel("ExpTimelineTrack", col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.19f, 0.27f, 1f));
            UiKit.Height(track, UiKit.Pick(7f, 5f));
            timelineFill = UiKit.CreatePanel("ExpTimelineFill", track.transform, Vector2.zero, new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero, AccentCyan).rectTransform;

            int ctrlFont = UiKit.Pick(17, 13);
            if (!compact)
            {
                var ctrl = UiKit.Row(col, "ExpControlBar", 44f);
                UiKit.Button(ctrl, "ExpRewind", "<< 巻戻し", () => { playback.Rewind(); SyncVisuals(forceModel: true); }, ctrlFont);
                UiKit.Button(ctrl, "ExpPrev", "◀ 前の場面", () => { playback.PreviousScene(); SyncVisuals(forceModel: true); }, ctrlFont);
                playPauseBtn = UiKit.Button(ctrl, "ExpPlayPause", "■ 一時停止", () => { playback.TogglePlayPause(); SyncVisuals(forceModel: false); }, ctrlFont);
                UiKit.Button(ctrl, "ExpNext", "次の場面 ▶", () => { playback.NextScene(); SyncVisuals(forceModel: true); }, ctrlFont);
                speedSlowBtn = UiKit.Button(ctrl, "ExpSpeedSlow", "速度 0.5x", () => { playback.SetSpeed(0.5f); SyncVisuals(forceModel: false); }, ctrlFont);
                speedNormalBtn = UiKit.Button(ctrl, "ExpSpeedNormal", "速度 1x", () => { playback.SetSpeed(1f); SyncVisuals(forceModel: false); }, ctrlFont);
                speedFastBtn = UiKit.Button(ctrl, "ExpSpeedFast", "速度 2x", () => { playback.SetSpeed(2f); SyncVisuals(forceModel: false); }, ctrlFont);
            }
            else
            {
                var ctrl1 = UiKit.Row(col, "ExpControlBar", 32f);
                UiKit.Button(ctrl1, "ExpRewind", "<< 巻戻", () => { playback.Rewind(); SyncVisuals(forceModel: true); }, ctrlFont);
                UiKit.Button(ctrl1, "ExpPrev", "◀ 前", () => { playback.PreviousScene(); SyncVisuals(forceModel: true); }, ctrlFont);
                playPauseBtn = UiKit.Button(ctrl1, "ExpPlayPause", "■ 停止", () => { playback.TogglePlayPause(); SyncVisuals(forceModel: false); }, ctrlFont);
                UiKit.Button(ctrl1, "ExpNext", "次 ▶", () => { playback.NextScene(); SyncVisuals(forceModel: true); }, ctrlFont);
                speedSlowBtn = UiKit.Button(ctrl1, "ExpSpeedSlow", "0.5x", () => { playback.SetSpeed(0.5f); SyncVisuals(forceModel: false); }, ctrlFont);
                speedNormalBtn = UiKit.Button(ctrl1, "ExpSpeedNormal", "1x", () => { playback.SetSpeed(1f); SyncVisuals(forceModel: false); }, ctrlFont);
                speedFastBtn = UiKit.Button(ctrl1, "ExpSpeedFast", "2x", () => { playback.SetSpeed(2f); SyncVisuals(forceModel: false); }, ctrlFont);
            }
        }

        private static Text CreateSubtitleLine(Transform parent, string name, int fontSize, Color color)
        {
            var t = UiKit.Label(parent, name, "", fontSize, color, TextAnchor.MiddleLeft);
            t.supportRichText = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 11;
            t.resizeTextMaxSize = fontSize;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var le = t.gameObject.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            le.flexibleHeight = 1f;
            return t;
        }

        private static string ShortLabel(string full)
        {
            if (string.IsNullOrEmpty(full) || full.Length <= 8) return full;
            int cut = full.IndexOfAny(new[] { 'の', 'と', '・', 'な' }, 3);
            if (cut >= 4 && cut <= 8) return full.Substring(0, cut);
            return full.Substring(0, 8);
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        public void Tick(float deltaTime)
        {
            if (closed || playback == null) return;
            playback.Tick(deltaTime);
            SyncVisuals(forceModel: false);
        }

        private void SyncVisuals(bool forceModel)
        {
            var sc = playback.CurrentScene;
            counterText.text = "場面 " + (playback.SceneIndex + 1) + "/" + playback.SceneCount;
            subtitle1.text = sc.SubtitleLine1;
            subtitle2.text = sc.SubtitleLine2;
            subtitle2.gameObject.SetActive(!string.IsNullOrEmpty(sc.SubtitleLine2));
            timelineFill.anchorMax = new Vector2(Mathf.Clamp01(playback.TotalProgress), 1f);

            bool compact = UiKit.SmallScreen;
            UiKit.SetButtonText(playPauseBtn, playback.IsPlaying
                ? (compact ? "■ 停止" : "■ 一時停止")
                : (playback.IsCompleted ? (compact ? "▶ もう一度" : "▶ 最初から再生") : "▶ 再生"));
            UiKit.SetSelected(speedSlowBtn, playback.Speed < 0.75f);
            UiKit.SetSelected(speedNormalBtn, playback.Speed >= 0.75f && playback.Speed < 1.5f);
            UiKit.SetSelected(speedFastBtn, playback.Speed >= 1.5f);
            for (int i = 0; i < sceneButtons.Count; i++)
                UiKit.SetSelected(sceneButtons[i], i == playback.SceneIndex);

            completeBanner.SetActive(playback.IsCompleted);

            // 進行度バケット (0..20) が変わった時だけモデルを再描画して滑らかさと軽快さを両立
            int bucket = Mathf.Clamp(Mathf.FloorToInt(playback.SceneProgress * 20f), 0, 20);
            if (forceModel || lastRenderedScene != playback.SceneIndex || lastRenderedBucket != bucket)
            {
                lastRenderedScene = playback.SceneIndex;
                lastRenderedBucket = bucket;
                ClearStage();
                provider.RenderExplanationModel(stage, sc, playback.SceneProgress, compact);
            }
        }

        private void ClearStage()
        {
            for (int i = stage.childCount - 1; i >= 0; i--)
            {
                var child = stage.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        public void RequestOpenSimulator()
        {
            if (closed) return;
            var current = playback.CurrentScene;
            closed = true;
            gameObject.SetActive(false);
            try { OpenSimulatorRequested?.Invoke(current); }
            finally { Destroy(gameObject); }
        }

        public void RequestClose()
        {
            if (closed) return;
            closed = true;
            gameObject.SetActive(false);
            try { CloseRequested?.Invoke(); }
            finally { Destroy(gameObject); }
        }
    }
}
