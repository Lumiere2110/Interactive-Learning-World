using System;
using System.Linq;
using ILW.Explainer;
using ILW.Learning.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Explainers
{
    /// <summary>
    /// 解説を開いている間の土台：時間を進め、画面（字幕と操作）と舞台（3D）に同じ <see cref="ExplainerSnapshot"/> を渡す。
    /// 成績・履歴・教材の状態は受け取らないので、再生しても何も加算されず、自由実験の内容も変わらない。
    /// </summary>
    public sealed class ExplainerHost : MonoBehaviour
    {
        public const string ResourcesFolder = "Explainers";

        /// <summary>字幕と操作の画面を作る。null なら <see cref="DefaultExplainerView"/>。</summary>
        public static Func<IExplainerView> ViewFactory { get; set; }

        /// <summary>解説の間の画角（度）。左右に欄が無いので、図の背景の板が縦いっぱいに入るまで寄る。</summary>
        public const float FieldOfView = 40f;

        private ExplainerPlayer player;
        private IExplainerView view;
        private IExplainerStage stage;
        private GameObject stageRoot;
        private bool cameraSet, closed;
        private float oldFieldOfView;

        public IExplainerControls Controls => player;
        public ExplainerSnapshot Snapshot => player.Snapshot;
        public IExplainerView View => view;
        public IExplainerStage Stage => stage;
        public event Action Closed;

        public static bool HasData(LessonId lesson) => Resources.Load<TextAsset>(ResourcesFolder + "/" + lesson.Value) != null;

        /// <summary>解説を開いて再生を始める。データに不備があれば、何も作らずに例外。</summary>
        public static ExplainerHost Open(LessonId lesson, IExplainerLessonView provider, Transform stageParent)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (stageParent == null) throw new ArgumentNullException(nameof(stageParent));
            var data = Resources.Load<TextAsset>(ResourcesFolder + "/" + lesson.Value);
            if (data == null) throw new InvalidOperationException("この教材の解説はまだ無い。");
            var timeline = ExplainerTimeline.Build(ExplainerDefinitionParser.Parse(data.text, lesson.Value), provider.CreateExplainerSource());

            var canvas = UiKit.CreateCanvas("Explainer", 21, compact: true);
            var host = canvas.gameObject.AddComponent<ExplainerHost>();
            try
            {
                host.player = new ExplainerPlayer(timeline);
                host.stageRoot = new GameObject("ExplainerStage");
                host.stageRoot.transform.SetParent(stageParent, false);
                host.stage = provider.CreateExplainerStage(host.stageRoot.transform);
                host.view = ViewFactory?.Invoke() ?? new DefaultExplainerView();
                host.view.Build(new ExplainerViewContext((RectTransform)canvas.transform, host.player, host.player.Snapshot, host.Close));
                host.player.Changed += host.Render;
                host.player.Play();
                return host;
            }
            catch
            {
                host.Close();
                throw;
            }
        }

        private void Render(ExplainerSnapshot s)
        {
            stage.Render(s);
            view.Render(s);
        }

        private void Update() => player?.Tick(Time.deltaTime);

        private void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;
            if (closed || cam == null || view?.StageArea == null || Screen.width <= 0 || Screen.height <= 0) return;
            var c = new Vector3[4];
            view.StageArea.GetWorldCorners(c);
            var r = Rect.MinMaxRect(c[0].x / Screen.width, c[0].y / Screen.height, c[2].x / Screen.width, c[2].y / Screen.height);
            if (r.width <= 0.01f || r.height <= 0.01f) return;
            if (!cameraSet) oldFieldOfView = cam.fieldOfView;
            cameraSet = true;
            cam.rect = r;
            cam.fieldOfView = FieldOfView;
        }

        /// <summary>閉じる（何度呼んでもよい）。</summary>
        public void Close()
        {
            if (closed) return;
            closed = true;
            if (player != null) player.Changed -= Render;
            view?.Dispose();
            stage?.Dispose();
            if (stageRoot != null)
            {
                stageRoot.SetActive(false);
                Destroy(stageRoot);
            }
            var cam = UnityEngine.Camera.main;
            if (cameraSet && cam != null)
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                cam.fieldOfView = oldFieldOfView;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
            Closed?.Invoke();
        }

        /// <summary>名前でボタンを探す（テスト・自動撮影用）。</summary>
        public Button FindButton(string name) => GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == name);
    }
}
