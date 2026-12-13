using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Camera;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Player;
using ILW.World;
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

            Hud = GameHud.Create();
            Hud.SetWarnings(Catalog.Problems);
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

            LessonPanel.Open(session, Stage);
            States.EnterLesson();
        }

        /// <summary>教材を閉じて探索に戻る。</summary>
        public void CloseLesson()
        {
            if (States.State != GameState.InLesson) return;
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
            Palette.CreateMeshObject("Frame", frame.Build("Frame"), Palette.Mathematics, stage, 1.2f);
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
            if (session != null && !session.IsEnded) session.End();
            input?.Dispose();
        }
    }
}
