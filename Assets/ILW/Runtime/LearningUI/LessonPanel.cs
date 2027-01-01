using System;
using System.Linq;
using System.Text;
using ILW.Learning.Core;
using ILW.LearningUI.Guided;
using ILW.LearningUI.ModelExplanation;
using ILW.Study;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// 教材画面の共通の枠：上に題名とボタン（リセット・閉じる）、左右に教材ごとの操作列、下にお知らせ。
    /// 中央は空けておき、教材の 3D 表示が見えるようにする。
    /// 教材ごとの中身は <see cref="ILessonView"/>（無ければ概要だけの暫定画面）。この枠は教材の中身を知らない。
    /// </summary>
    public sealed class LessonPanel : MonoBehaviour
    {
        public const float ColumnWidth = 560f;
        public const float RightColumnWidth = 520f;

        private Canvas canvas;
        private Text title;
        private Text summary;
        private Text notice;
        private RectTransform left;
        private RectTransform right;
        private RectTransform fallback;
        private Text fallbackBody;
        private LessonSession session;
        private string message;
        private RectTransform bottomBar;
        private LessonViewContext context;
        private GuidedLessonCoordinator pilot;
        private ModelExplanationScreen explanation;
        private Transform pilotStage;
        /// <summary>「AI に質問する文を作る」画面。</summary>
        public QuestionDialog Question { get; private set; }
        /// <summary>スマホの並べ方（PC では null）。</summary>
        public SmallLessonLayout Small { get; private set; }
        /// <summary>スマホの上の帯の高さ・お知らせの帯の高さ。</summary>
        public const float SmallTop = 60f;
        public const float SmallNotice = 60f;

        public bool IsOpen => canvas != null && (canvas.enabled || pilot != null || explanation != null);
        public ModelExplanationScreen ActiveExplanation => explanation;
        public string TitleText => title != null ? title.text : "";
        /// <summary>画面下のお知らせ（未実装の明示・拒否の理由など）。</summary>
        public string NoticeText => notice != null ? notice.text : "";
        /// <summary>暫定画面の本文（教材画面が無いとき）。</summary>
        public string FallbackText => fallbackBody != null && fallback.gameObject.activeSelf ? fallbackBody.text : "";
        /// <summary>開いている教材の画面（無ければ null）。</summary>
        public ILessonView View { get; private set; }
        public Transform Root => canvas.transform;

        /// <summary>閉じるボタンが押された（閉じる処理は Game Core が行う）。</summary>
        public event Action CloseRequested;

        public static LessonPanel Create()
        {
            var canvas = UiKit.CreateCanvas("LessonPanel", 20, compact: true);
            var panel = canvas.gameObject.AddComponent<LessonPanel>();
            panel.canvas = canvas;
            panel.Build();
            canvas.enabled = false;
            return panel;
        }

        private void Build()
        {
            var t = canvas.transform;
            if (UiKit.SmallScreen) BuildSmall();
            else BuildWide();
            Question = new QuestionDialog(t);
        }

        private void BuildWide()
        {
            var t = canvas.transform;
            // 上の帯
            var top = UiKit.CreatePanel("TopBar", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -92), Vector2.zero, UiKit.PanelColor).transform;
            UiKit.CreatePanel("Accent", top, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4), UiKit.AccentColor);
            // 題名と概要は重ならない幅に分け、長い題名は枠に収まるよう文字を小さくする
            title = UiKit.CreateText("Title", top, "", 38, UiKit.TextColor, TextAnchor.MiddleLeft,
                new Vector2(0, 0), new Vector2(0.4f, 1), new Vector2(28, 8), new Vector2(-12, -8));
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 20;
            title.resizeTextMaxSize = 38;
            summary = UiKit.CreateText("Summary", top, "", 20, UiKit.SubTextColor, TextAnchor.MiddleLeft,
                new Vector2(0.4f, 0), new Vector2(1, 1), new Vector2(0, 8), new Vector2(-450, -8));
            summary.resizeTextForBestFit = true;
            summary.resizeTextMinSize = 16;
            summary.lineSpacing = 0.9f;
            summary.resizeTextMaxSize = 20;
            var buttons = UiKit.CreateRect("Buttons", top, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-434, 20), new Vector2(-24, -20));
            var row = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 10;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            UiKit.Button(buttons, "AskButton", "AI への質問", OpenQuestion);
            UiKit.Button(buttons, "ResetButton", "最初に戻す", () => session?.Reset());
            UiKit.Button(buttons, "CloseButton", "閉じる [Esc]", () => CloseRequested?.Invoke());

            // 左右の列
            left = UiKit.CreatePanel("LeftColumn", t, new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(16, 76), new Vector2(16 + ColumnWidth, -108), UiKit.PanelColor).rectTransform;
            UiKit.MakeColumn(left, 8f, 18);
            right = UiKit.CreatePanel("RightColumn", t, new Vector2(1, 0), new Vector2(1, 1),
                new Vector2(-16 - RightColumnWidth, 76), new Vector2(-16, -108), UiKit.PanelColor).rectTransform;
            UiKit.MakeColumn(right, 8f, 18);

            // 教材画面が無いときの暫定画面
            fallback = UiKit.CreatePanel("Fallback", t, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-620, -380), new Vector2(620, 380), UiKit.PanelColor).rectTransform;
            fallbackBody = UiKit.CreateText("Body", fallback, "", 26, UiKit.TextColor, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(48, 40), new Vector2(-48, -40));

            // 下の帯（お知らせ）
            var bottom = UiKit.CreatePanel("BottomBar", t, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 60), UiKit.PanelColor).transform;
            notice = UiKit.CreateText("Notice", bottom, "", 20, UiKit.WarningColor, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(24, 4), new Vector2(-24, -4));
        }

        /// <summary>
        /// スマホの枠（docs/MOBILE_DESIGN.md M3 案 A）：上の帯は題名とボタンだけ。左右の欄と概要は 1 つずつ左に出し、右の窓に 3D の図を映す。
        /// お知らせは、ある時だけ画面の下の幅いっぱいに出す。
        /// </summary>
        private void BuildSmall()
        {
            var t = canvas.transform;
            var top = UiKit.CreatePanel("TopBar", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -(SmallTop - 8)), Vector2.zero, UiKit.PanelColor).transform;
            UiKit.CreatePanel("Accent", top, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4), UiKit.AccentColor);
            title = UiKit.CreateText("Title", top, "", 26, UiKit.TextColor, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-386, -4));
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 20;
            title.resizeTextMaxSize = 26;
            var buttons = UiKit.CreateRect("Buttons", top, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-378, 8), new Vector2(-8, -8));
            var row = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            UiKit.Button(buttons, "AskButton", "AI 質問", OpenQuestion, 20);
            UiKit.Button(buttons, "ResetButton", "最初に戻す", () => session?.Reset(), 20);
            UiKit.Button(buttons, "CloseButton", "閉じる", () => CloseRequested?.Invoke(), 20);

            Small = SmallLessonLayout.Create(canvas, SmallTop, SmallLessonLayout.Margin);
            left = Small.Left;
            right = Small.Right;
            summary = Small.InfoText;

            fallback = UiKit.CreatePanel("Fallback", t, Vector2.zero, Vector2.one,
                new Vector2(SmallLessonLayout.Margin, SmallNotice), new Vector2(-SmallLessonLayout.Margin, -SmallTop), UiKit.PanelColor).rectTransform;
            var scroll = UiKit.ScrollColumn(fallback, "Scroll");
            scroll.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(20, 20, 14, 14);
            fallbackBody = UiKit.Label(scroll, "Body", "", 22, UiKit.TextColor);

            bottomBar = UiKit.CreatePanel("BottomBar", t, Vector2.zero, new Vector2(1, 0),
                new Vector2(SmallLessonLayout.Margin, SmallLessonLayout.Margin), new Vector2(-SmallLessonLayout.Margin, SmallNotice - 6), UiKit.PanelColor).rectTransform;
            notice = UiKit.CreateText("Notice", bottomBar, "", 20, UiKit.WarningColor, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(14, 2), new Vector2(-14, -2));
            notice.resizeTextForBestFit = true;
            notice.resizeTextMinSize = 14;
            notice.resizeTextMaxSize = 20;
            notice.lineSpacing = 0.9f;
        }

        /// <summary>教材を開く。stage は 3D 表示を置く場所。</summary>
        public void Open(LessonSession lessonSession, Transform stage, IExerciseProgress progress = null)
        {
            session = lessonSession ?? throw new ArgumentNullException(nameof(lessonSession));
            message = null;
            title.text = session.Definition.Title;
            // 半角スペースで早く改行しないよう、改行しない空白にして表示する（日本語の文の折り返し）
            summary.text = session.Definition.Summary.Replace(' ', '\u00A0');
            Clear(left);
            Clear(right);

            View = LessonViewRegistry.Create(session.Id);
            var hasView = View != null;
            if (Small != null) Small.SetColumnsVisible(hasView);
            else
            {
                left.gameObject.SetActive(hasView);
                right.gameObject.SetActive(hasView);
            }
            fallback.gameObject.SetActive(!hasView);
            context = new LessonViewContext(session, left, right, stage, ShowMessage, progress);
            if (hasView) View.Build(context);
            pilotStage=stage;
            if (View is IPilotLessonView && session.Definition.GuidedLearning!=null)
            {
                var guideRow=UiKit.Row(left,"PilotGuideEntry",44);
                guideRow.SetAsFirstSibling();
                pilotEntry=guideRow;
                UiKit.Button(guideRow,"PilotResume","ガイド授業（試験）",()=>OpenPilot(false),18);
                UiKit.Button(guideRow,"PilotNewRun","最初から（進捗を更新）",()=>OpenPilot(true),17);
            }
            if (View is IModelExplanationProvider)
            {
                var expRow=UiKit.Row(left,"ModelExplanationEntry",42);
                expRow.SetAsFirstSibling();
                var expBtn=UiKit.Button(expRow,"OpenModelExplanation","モデル解説（動く図で学ぶ）",OpenExplanation,18);
                UiKit.SetButtonColor(expBtn,new Color(0.14f,0.44f,0.62f,1f));
            }
            if (Small != null)
            {
                Small.Refresh();
                Small.Show(SmallLessonLayout.Pane.Left);
            }

            session.SnapshotChanged += Render;
            canvas.enabled = true;
            Render(session.Snapshot);
        }

        private Transform pilotEntry;
        private void OpenPilot(bool newRun)
        {
            if(pilot!=null || session==null || !(View is IPilotLessonView provider))return;
            try
            {
                pilot=GuidedPilotHost.Open(session.Definition.GuidedLearning,session.Definition.Texts,provider.CreatePilotAdapter(),context.Progress,newRun);
                pilot.CloseRequested+=()=>
                {
                    pilot=null;
                    if(pilotStage!=null)pilotStage.gameObject.SetActive(true);
                    canvas.enabled=true;
                };
                Question.Close();
                canvas.enabled=false;
                if(pilotStage!=null)pilotStage.gameObject.SetActive(false);
            }
            catch(GuidedUnresolvedException)
            {
                GuidedPilotHost.OfferResume(pilotEntry,session.Definition.GuidedLearning.Id,context.Progress,()=>OpenPilot(newRun),ShowMessage);
            }
            catch(Exception e){ShowMessage("ガイド授業を開始できません："+e.Message);}
        }

        public void OpenExplanation()
        {
            if (explanation != null || pilot != null || session == null || !(View is IModelExplanationProvider provider)) return;
            try
            {
                explanation = ModelExplanationScreen.Create(provider, autoPlay: true);
                explanation.CloseRequested += () =>
                {
                    explanation = null;
                    if (pilotStage != null) pilotStage.gameObject.SetActive(true);
                    canvas.enabled = true;
                };
                explanation.OpenSimulatorRequested += scene =>
                {
                    explanation = null;
                    if (pilotStage != null) pilotStage.gameObject.SetActive(true);
                    canvas.enabled = true;
                    provider.OpenSimulatorFromExplanation(scene);
                };
                Question.Close();
                canvas.enabled = false;
                if (pilotStage != null) pilotStage.gameObject.SetActive(false);
            }
            catch (Exception e) { ShowMessage("モデル解説を開始できません：" + e.Message); }
        }

        public void Close()
        {
            if(pilot!=null){pilot.gameObject.SetActive(false);Destroy(pilot.gameObject);pilot=null;}
            if(explanation!=null){explanation.gameObject.SetActive(false);Destroy(explanation.gameObject);explanation=null;}
            pilotStage=null;
            Question.Close();
            context = null;
            if (session != null && !session.IsEnded) session.SnapshotChanged -= Render;
            View?.Dispose();
            View = null;
            Clear(left);
            Clear(right);
            session = null;
            canvas.enabled = false;
        }

        /// <summary>Esc：小さな画面が出ていればそれだけ閉じて true。</summary>
        public bool Back()
        {
            if(explanation!=null){explanation.RequestClose();return true;}
            if(pilot!=null){pilot.RequestClose();return true;}
            if (!Question.IsOpen) return false;
            Question.Close();
            return true;
        }

        /// <summary>今の教材・設定・練習問題から、AI に質問する文を作る画面を出す。</summary>
        public void OpenQuestion()
        {
            if (session == null) return;
            var exercise = context?.Exercises?.State;
            var topics = new System.Collections.Generic.List<QuestionTopic> { QuestionTopic.Why, QuestionTopic.Formula, QuestionTopic.Example };
            if (exercise != null) topics.Insert(0, QuestionTopic.Exercise);
            var current = session;
            Question.Open(topics.Select(x => (x.ToString(), QuestionText.TopicLabel(x))).ToList(), topics[0].ToString(), id => QuestionText.ForLesson(current.Definition, current.Snapshot,
                current.Feature<ISettingsText>()?.SettingsText(), (QuestionTopic)Enum.Parse(typeof(QuestionTopic), id), exercise));
        }

        /// <summary>画面下にお知らせを出す（次に状態が変わるまで残る）。</summary>
        public void ShowMessage(string text)
        {
            message = text;
            RenderNotice(session?.Snapshot);
        }

        private void Render(LessonSnapshot snapshot)
        {
            message = null;
            if (View != null) View.Render(snapshot);
            else fallbackBody.text = FallbackBody(snapshot);
            RenderNotice(snapshot);
        }

        private void RenderNotice(LessonSnapshot snapshot)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(message)) parts.Add("⚠ " + message);
            if (snapshot != null)
                parts.AddRange(snapshot.Diagnostics.Where(d => d.Level != DiagnosticLevel.Info).Select(d => "開発中：" + d.Message));
            if (View == null) parts.Add("開発中：この教材の操作画面はまだ無い。");
            notice.text = string.Join("　／　", parts);
            if (Small != null)
            {
                // スマホ：お知らせがある時だけ、下の帯を出す（無ければ欄と窓を下まで広げる）
                var has = parts.Count > 0;
                bottomBar.gameObject.SetActive(has);
                var bottom = has ? SmallNotice : SmallLessonLayout.Margin;
                Small.SetBounds(SmallTop, bottom, bottom);
            }
        }

        private string FallbackBody(LessonSnapshot snapshot)
        {
            var d = session.Definition;
            var sb = new StringBuilder();
            sb.AppendLine(d.Summary);
            sb.AppendLine();
            sb.AppendLine("<color=#66AEFF>学習目標</color>");
            foreach (var g in d.Goals) sb.AppendLine("・" + g);
            return sb.ToString();
        }

        private static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
        }

        /// <summary>名前でボタンを探す（テスト・自動撮影用）。</summary>
        public Button FindButton(string name)
        {
            return canvas.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == name);
        }
    }
}
