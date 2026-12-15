using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Camera;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Player;
using ILW.Save;
using ILW.World;
using ILW.Visualization.Audio;
using ILW.Visualization.LowPoly;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace ILW.Game
{
    /// <summary>
    /// Game Core。起動時に施設・プレイヤー・カメラ・画面を組み立て、
    /// 入力を状態（探索中／教材中）に応じて各システムへ渡す。各システムどうしは直接つながらない。
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private GameInput input;
        private LessonSession session;
        private LessonBooth presentingBooth;

        public GameStateMachine States { get; } = new GameStateMachine();
        public LessonCatalog Catalog { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerAnimator Animator { get; private set; }
        public PlayerAvatar Avatar { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public CameraRig CameraRig { get; private set; }
        public GameHud Hud { get; private set; }
        public LessonPanel LessonPanel { get; private set; }
        public IReadOnlyList<LessonBooth> Booths { get; private set; }
        /// <summary>開いている教材（無ければ null）。</summary>
        public LessonSession Session => session;
        /// <summary>教材の 3D 表示を置いている場所（教材中だけ）。</summary>
        public Transform Stage { get; private set; }

        /// <summary>
        /// 進捗の置き場所を差し替える（テスト用。null なら通常どおり）。Awake の前に設定する。
        /// 自動撮影（-ilw-autoshot）のときはファイルを汚さないようメモリに置く。
        /// </summary>
        public static Func<ISaveStore> SaveStoreFactory { get; set; }
        public const string SaveFileName = "progress.json";
        public ISaveStore SaveStore { get; private set; }
        public ProgressRecord Progress { get; private set; }
        /// <summary>保存・読み込みで起きた問題（画面左上にも出す）。</summary>
        public IReadOnlyList<string> SaveProblems => saveProblems;
        private readonly List<string> saveProblems = new List<string>();

        /// <summary>教材の 3D 表示の大きさの目安（m）。観察の距離と背景の板の大きさに使う。</summary>
        public const float StageWidth = 5.8f;
        public const float StageHeight = 4.4f;
        public const float ObserveDistance = 5.8f;

        /// <summary>false にすると入力装置を読まない（テストで直接操作するため）。</summary>
        public bool ReadDeviceInput { get; set; } = true;

        public static string LessonsDirectory => Path.Combine(Application.streamingAssetsPath, "Lessons");

        private void Awake()
        {
            Catalog = LessonCatalog.Load(LessonsDirectory);

            var lessons = Catalog.Lessons;
            FacilityBuilder.Build(lessons.Select(l => l.Subject).Distinct().ToList());
            Booths = BuildBooths(lessons);

            BuildPlayer();
            BuildCamera();

            SaveStore = SaveStoreFactory?.Invoke() ?? DefaultSaveStore();
            Progress = SaveStore.Load(out var loadProblems);
            saveProblems.AddRange(loadProblems);
            foreach (var p in loadProblems) Debug.LogWarning("[ILW] 保存データ：" + p);

            Hud = GameHud.Create();
            ShowWarnings();
            foreach (var p in Catalog.Problems) Debug.LogWarning("[ILW] " + p);
            LessonPanel = LessonPanel.Create();
            LessonPanel.CloseRequested += CloseLesson;
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            Interactor.CurrentChanged += c => Hud.SetPrompt(c != null ? c.Prompt : null);
            States.Changed += (_, to) => ApplyState(to);
            ApplyState(States.State);

            input = new GameInput();
        }

        private static ISaveStore DefaultSaveStore()
        {
            if (AutoShot.ArgumentValue(Environment.GetCommandLineArgs(), AutoShot.Argument) != null) return new MemorySaveStore();
            return new FileSaveStore(Path.Combine(Application.persistentDataPath, SaveFileName));
        }

        private void ShowWarnings() => Hud.SetWarnings(Catalog.Problems.Concat(saveProblems).ToList());

        /// <summary>進捗を保存する。失敗したら隠さずに知らせる（ゲームは続ける）。</summary>
        public bool SaveProgress()
        {
            try
            {
                SaveStore.Save(Progress);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                var text = "進捗を保存できなかった：" + e.Message;
                Debug.LogError("[ILW] " + text);
                if (!saveProblems.Contains(text)) saveProblems.Add(text);
                if (Hud != null) ShowWarnings();
                if (LessonPanel != null && LessonPanel.IsOpen) LessonPanel.ShowMessage(text);
                return false;
            }
        }

        /// <summary>開いている教材の状態を進捗に書き写す。</summary>
        private void RememberLessonState()
        {
            if (session == null || session.IsEnded || !session.Supports<IRestorable>()) return;
            Progress.Lesson(session.Id).SetState(session.Snapshot.Parameters);
        }

        /// <summary>教材画面に渡す成績（記録したらすぐ保存する）。</summary>
        private sealed class LessonExerciseProgress : IExerciseProgress
        {
            private readonly GameBootstrap game;
            private readonly LessonId id;

            public LessonExerciseProgress(GameBootstrap game, LessonId id) { this.game = game; this.id = id; }

            public ExerciseScore Score(string kindId) => game.Progress.Lesson(id).Score(kindId);

            public void Record(string kindId, bool correct)
            {
                game.Progress.Lesson(id).Record(kindId, correct);
                game.RememberLessonState();
                game.SaveProgress();
            }
        }

        private List<LessonBooth> BuildBooths(IReadOnlyList<LessonDefinition> lessons)
        {
            var root = new GameObject("Booths").transform;
            var positions = FacilityLayout.BoothPositions(lessons.Select(l => l.Id));
            var list = new List<LessonBooth>();
            foreach (var def in lessons)
            {
                var booth = LessonBooth.Build(root, def.Id, def.Title, positions[def.Id], FacilityBuilder.SubjectColor(def.Subject));
                booth.Opened += b => OpenLesson(b.LessonId);
                list.Add(booth);
            }
            return list;
        }

        private void BuildPlayer()
        {
            var go = new GameObject("Player");
            go.AddComponent<CharacterController>();
            Motor = go.AddComponent<PlayerMotor>();
            Avatar = PlayerAvatar.Build(go.transform);
            Animator = go.AddComponent<PlayerAnimator>();
            Animator.Bind(Avatar, Motor);
            Interactor = go.AddComponent<PlayerInteractor>();
            Motor.Teleport(FacilityLayout.SpawnPosition, FacilityLayout.SpawnYaw);
        }

        private void BuildCamera()
        {
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 65f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.6f, 0.68f);
            camGo.AddComponent<AudioListener>();
            CameraRig = camGo.AddComponent<CameraRig>();
            CameraRig.SetYaw(FacilityLayout.SpawnYaw);
            CameraRig.Target = Motor.transform;
            CameraRig.ModeChanged += m => Avatar.SetHeadVisible(m == ViewMode.ThirdPerson);
            Interactor.ForwardProvider = () => CameraRig.FlatForward;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (States.State == GameState.Exploring)
            {
                if (ReadDeviceInput)
                {
                    CameraRig.ApplyLook(input.LookDegrees);
                    if (input.ToggleViewPressed) CameraRig.ToggleMode();
                    if (input.InteractPressed && Interactor.TryInteract()) Animator.PlayReach();
                    Motor.Step(input.Move, CameraRig.FlatForward, input.Run, CameraRig.Mode == ViewMode.FirstPerson, dt);
                }
            }
            else if (ReadDeviceInput)
            {
                if (input.BackPressed) { CloseLesson(); return; }
                // 右ボタンを押しながら動かすと 3D 表示の周りを回る。ホイールで近づく・離れる
                if (input.OrbitHeld) CameraRig.Orbit(input.LookDegrees);
                CameraRig.Zoom(input.ZoomAmount);
            }
        }

        /// <summary>教材を開く（ブースを調べたとき）。</summary>
        public void OpenLesson(LessonId id)
        {
            if (!States.CanEnterLesson) return;
            session = LessonSession.Start(Catalog.Registry, Catalog.Definition(id), new LessonContext());

            // 前回の続きから（戻せなければ理由を出して最初から）
            string restoreMessage = null;
            var saved = Progress.Has(id) ? Progress.Lesson(id).State : null;
            if (saved != null)
            {
                var restored = session.Restore(saved);
                if (!restored.Accepted)
                {
                    restoreMessage = "保存されていた状態に戻せなかったので最初から始める：" + restored.Reason;
                    Debug.LogWarning("[ILW] " + restoreMessage);
                    Progress.Lesson(id).ClearState();
                }
            }

            // ブースの上に 3D 表示の場所を作り、カメラはそれを正面から観察する
            presentingBooth = Booths.FirstOrDefault(b => b.LessonId.Equals(id));
            var yaw = CameraRig.Yaw;
            var center = presentingBooth != null
                ? presentingBooth.StagePosition
                : Motor.transform.position + CameraRig.FlatForward * 3f + Vector3.up * 3.3f;
            Stage = BuildStage(center, yaw);
            presentingBooth?.SetPresenting(true);
            SetPlayerVisible(false);
            CameraRig.BeginObserve(center, yaw, ObserveDistance, Vector3.zero);

            LessonPanel.Open(session, Stage, new LessonExerciseProgress(this, id));
            if (LessonPanel.View is IObservePreference pref) CameraRig.SetObservePitch(pref.ObservePitch);
            Sfx.Play(Sfx.Kind.Open);
            if (restoreMessage != null) LessonPanel.ShowMessage(restoreMessage);
            States.EnterLesson();
        }

        /// <summary>教材を閉じて探索に戻る。</summary>
        public void CloseLesson()
        {
            if (States.State != GameState.InLesson) return;
            RememberLessonState();
            SaveProgress();
            LessonPanel.Close();
            session.End();
            session = null;
            if (Stage != null) Destroy(Stage.gameObject);
            Stage = null;
            presentingBooth?.SetPresenting(false);
            presentingBooth = null;
            SetPlayerVisible(true);
            CameraRig.EndObserve();
            States.ExitLesson();
        }

        /// <summary>3D 表示の場所と、見やすくするための暗い背景の板。</summary>
        private static Transform BuildStage(Vector3 center, float yaw)
        {
            var stage = new GameObject("LessonStage").transform;
            stage.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            var board = new MeshBuilder();
            board.Box(new Vector3(0f, 0f, 1.2f), new Vector3(StageWidth, StageHeight, 0.08f));
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0f, -StageHeight / 2f, 1.15f), new Vector3(StageWidth, 0.06f, 0.06f));
            frame.Box(new Vector3(0f, StageHeight / 2f, 1.15f), new Vector3(StageWidth, 0.06f, 0.06f));
            var backdrop = Palette.CreateMeshObject("Backdrop", board.Build("Backdrop"), new Color(0.06f, 0.09f, 0.14f), stage);
            backdrop.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var frameObject = Palette.CreateMeshObject("Frame", frame.Build("Frame"), Palette.Mathematics, stage, 1.2f);
            // 演出：板が上下に開き、縁の光る線が左右に伸びる
            ScaleIn.Attach(backdrop, Vector3.up, 0.35f);
            ScaleIn.Attach(frameObject, Vector3.right, 0.35f, 0.1f);
            return stage;
        }

        private void SetPlayerVisible(bool visible)
        {
            foreach (var r in Motor.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            if (visible) Avatar.SetHeadVisible(CameraRig.Mode == ViewMode.ThirdPerson);
        }

        private void ApplyState(GameState state)
        {
            var exploring = state == GameState.Exploring;
            Motor.InputEnabled = exploring;
            Interactor.enabled = exploring;
            Hud.SetExploringVisible(exploring);
            if (exploring)
            {
                // 対象が変わらないと CurrentChanged は来ないので、戻ったときに案内を出し直す
                Interactor.Refresh();
                Hud.SetPrompt(Interactor.Current != null ? Interactor.Current.Prompt : null);
            }
            Cursor.lockState = exploring ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !exploring;
        }

        private void OnDestroy()
        {
            if (session != null && !session.IsEnded)
            {
                // 教材を開いたまま終了したときも続きを残す
                RememberLessonState();
                if (SaveStore != null) SaveProgress();
                session.End();
            }
            input?.Dispose();
        }
    }
}
