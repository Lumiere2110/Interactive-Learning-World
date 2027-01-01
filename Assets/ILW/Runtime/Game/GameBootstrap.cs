using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Assessment;
using ILW.Campus;
using ILW.Camera;
using ILW.EMBuilding.Layout;
using ILW.Lab.Content;
using ILW.Lab.Layout;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Player;
using ILW.Save;
using ILW.Study;
using ILW.World;
using ILW.Visualization.Audio;
using ILW.Visualization.LowPoly;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace ILW.Game
{
    /// <summary>
    /// Game Core。起動時にキャンパス・プレイヤー・カメラ・画面を組み立て、
    /// 入力を状態（タイトル／探索中／教材選び／教材中／メニュー／出口の確認）に応じて各システムへ渡す。
    /// 各システムどうしは直接つながらない。
    /// </summary>
    public sealed partial class GameBootstrap : MonoBehaviour
    {
        private GameInput input;
        private LessonSession session;
        private RoomTerminal presenting;
        private RoomTerminal choosingAt;
        private bool hadPointerLock;
        private float lockedSince = -1f;
        /// <summary>閉じ込めがこの秒数続いたら「閉じ込めていた」と数える（Web 版）。</summary>
        public const float PointerLockSettle = 0.25f;

    /// <summary>このシーンで組み立てる施設。</summary>
    public enum Facility
    {
        /// <summary>大学のキャンパス（タイトル画面から始まる）。</summary>
        Campus,
        /// <summary>ALGORITHM LAB（キャンパスの情報棟から来る）。</summary>
        AlgorithmLab,
        /// <summary>電磁気学研究棟（キャンパスのロビーの北の壁の連絡通路から来る。設計：docs/EM_BUILDING_DESIGN.md）。</summary>
        EMBuilding,
    }

    /// <summary>シーンを切り替えたあと、どこに立つか。</summary>
    public enum Arrival
    {
        /// <summary>その施設の決まったスタート地点（キャンパスならタイトル画面から）。</summary>
        Default,
        /// <summary>LAB から戻った：情報棟の連絡通路のドアの前（タイトル画面は出さない）。</summary>
        FromLab,
        /// <summary>電磁気学研究棟から戻った：その連絡通路のドアの前（タイトル画面は出さない）。</summary>
        FromEMBuilding,
        /// <summary>マップのテレポート：<see cref="NextDestination"/> の行き先（タイトル画面は出さない）。</summary>
        Teleport,
    }

        public GameStateMachine States { get; private set; }

        // ---------------------------------------------------------------- 施設とシーンの切り替え

        public const string CampusScene = "Main";
        public const string LabScene = "AlgorithmLab";
        public const string EMScene = "EMBuilding";

        /// <summary>シーンに置くときに決める施設（シーンのファイルに保存される）。</summary>
        [SerializeField] private Facility facility = Facility.Campus;
        public void SetFacilityForScene(Facility f) => facility = f;

        /// <summary>施設を差し替える（テスト用。Awake の前に設定する。null ならシーンの設定どおり）。</summary>
        public static Facility? FacilityOverride { get; set; }
        /// <summary>次に読み込むシーンで、どこに立つか（シーンをまたいで残し、使ったら Default に戻す）。</summary>
        public static Arrival NextArrival { get; set; }
        /// <summary>シーンを読み込む方法（テストでは記録するだけに差し替える）。</summary>
        public static Action<string> SceneLoader { get; set; } = name => SceneManager.LoadScene(name);

        public Facility CurrentFacility { get; private set; }
        /// <summary>このシーンに来たときの立つ場所。</summary>
        public Arrival ArrivedAs { get; private set; }
        /// <summary>シーンの切り替えを頼んだ先（切り替え中は他の操作を受けない）。</summary>
        public string LeavingTo { get; private set; }

        /// <summary>ALGORITHM LAB（LAB のシーンだけ）。</summary>
        public LabWorld Lab { get; private set; }
        public LabPlan LabPlan { get; private set; }
        public IReadOnlyList<LabRoomData> LabRooms { get; private set; } = new LabRoomData[0];
        /// <summary>電磁気学研究棟（研究棟のシーンだけ）。</summary>
        public EMBuildingWorld EM { get; private set; }
        public EMBuildingPlan EMPlan { get; private set; }
        private readonly List<string> labProblems = new List<string>();
        private Vector3 spawnPosition;
        private float spawnYaw;
        public LessonCatalog Catalog { get; private set; }
        public CampusPlan Plan { get; private set; }
        public CampusWorld Campus { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerAnimator Animator { get; private set; }
        public PlayerAvatar Avatar { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public CameraRig CameraRig { get; private set; }
        public GameHud Hud { get; private set; }
        /// <summary>スマホのタッチの操作（PC では null）。</summary>
        public TouchControls Touch { get; private set; }
        public LessonPanel LessonPanel { get; private set; }
        /// <summary>ALGORITHM LAB の教材画面（5 段階）。</summary>
        public AlgoLessonPanel AlgoPanel { get; private set; }
        /// <summary>コード実験室（プログラミング研究室の端末から開く。Phase 6c）。</summary>
        public CodeLabPanel CodeLab { get; private set; }
        /// <summary>端末の一覧でコード実験室を表す ID（教材ではないので成績は無い）。</summary>
        public static readonly LessonId CodeLabChoice = LessonId.Parse("info.tool.code-lab");
        /// <summary>プログラミング研究室の「教材のCのコードを書き換えて試す」（コード実験室を、教材のコードの一覧を出して開く。6e）。</summary>
        public static readonly LessonId LessonCodeChoice = LessonId.Parse("info.tool.lesson-code");
        /// <summary>コード実験室で開ける教材のコード（研究室のデータを読んだときに作る）。</summary>
        public IReadOnlyList<LessonCodeEntry> LessonCodes => lessonCodes;
        private readonly List<LessonCodeEntry> lessonCodes = new List<LessonCodeEntry>();
        /// <summary>コード実験室を、教材（STEP 4）の上に開いている（閉じると教材に戻る）。</summary>
        public bool CodeLabOverLesson { get; private set; }
        /// <summary>LAB の教材（検証済みのものだけ）：ID → 教材データ。</summary>
        public IReadOnlyDictionary<string, AlgorithmContent> LabAlgorithms => labAlgorithms;
        private readonly Dictionary<string, AlgorithmContent> labAlgorithms = new Dictionary<string, AlgorithmContent>();
        private readonly Dictionary<string, IReadOnlyList<string>> emExerciseKinds = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        public MenuScreens Menus { get; private set; }
        /// <summary>開いている教材（無ければ null）。</summary>
        public LessonSession Session => session;
        /// <summary>教材の 3D 表示を置いている場所（教材中だけ）。</summary>
        public Transform Stage { get; private set; }
        /// <summary>教材を開いている端末（教材中だけ）。</summary>
        public RoomTerminal PresentingTerminal => presenting;

        /// <summary>
        /// 進捗の置き場所を差し替える（テスト用。null なら通常どおり）。Awake の前に設定する。
        /// 自動撮影（-ilw-autoshot）のときはファイルを汚さないようメモリに置く。
        /// </summary>
        public static Func<ISaveStore> SaveStoreFactory { get; set; }
        /// <summary>設定の置き場所を差し替える（テスト用）。</summary>
        public static Func<ISettingsStore> SettingsStoreFactory { get; set; }
        public const string SaveFileName = "progress.json";
        public const string SettingsFileName = "settings.json";
        public ISaveStore SaveStore { get; private set; }
        public ProgressRecord Progress { get; private set; }
        public ISettingsStore SettingsStore { get; private set; }
        public GameSettings Settings { get; private set; }
        /// <summary>保存・読み込みで起きた問題（画面左上にも出す）。</summary>
        public IReadOnlyList<string> SaveProblems => saveProblems;
        private readonly List<string> saveProblems = new List<string>();
        // 読取エラーから空の既存記録へフォールバックした場合、ガイドの成績を書き込まない。
        private bool guidedLegacyLoadUnsafe;
        private MemoryGuidedProgressStore guidedMemory;

        /// <summary>「ゲームを終了」のときに呼ぶ（テスト用に差し替えられる。null ならアプリを終了する）。</summary>
        public Action QuitHandler { get; set; }

        /// <summary>教材の 3D 表示の大きさの目安（m）。観察の距離と背景の板の大きさに使う。</summary>
        public const float StageWidth = 5.8f;
        public const float StageHeight = 4.4f;
        public const float ObserveDistance = 5.8f;
        /// <summary>タイトル画面でキャンパスを回る速さ（度/秒）。</summary>
        public const float TitleOrbitSpeed = 3f;

        /// <summary>false にすると入力装置を読まない（テストで直接操作するため）。</summary>
        public bool ReadDeviceInput { get; set; } = true;

        private bool autoShot;

        private void Awake()
        {
            autoShot = AutoShot.ArgumentValue(Environment.GetCommandLineArgs(), AutoShot.Argument) != null;
            // 縁のギザギザを減らす（4 倍のマルチサンプリング）。Windows 版は画面の書き換えを表示に合わせて、動きのちらつきを防ぐ
            QualitySettings.antiAliasing = 4;
            if (!BrowserBridge.IsWeb) QualitySettings.vSyncCount = 1;
            CurrentFacility = FacilityOverride ?? facility;
            ArrivedAs = NextArrival;
            NextArrival = Arrival.Default;
            Catalog = LessonCatalog.FromResources();
            if (CurrentFacility == Facility.Campus) BuildCampus();
            else if (CurrentFacility == Facility.EMBuilding) BuildEMBuilding();
            else BuildLab();
            ApplyArrivalDestination();
            States = new GameStateMachine(CurrentFacility == Facility.Campus && ArrivedAs == Arrival.Default ? GameState.Title : GameState.Exploring);

            BuildPlayer();
            BuildCamera();

            SaveStore = SaveStoreFactory?.Invoke() ?? DefaultSaveStore();
            Progress = SaveStore.Load(out var loadProblems);
            guidedLegacyLoadUnsafe = loadProblems.Count != 0;
            RefreshLabGuide(); // 研究室は進捗より先に組み立てるので、読んだ後に済んだ数を書く
            saveProblems.AddRange(loadProblems);
            foreach (var p in loadProblems) Debug.LogWarning("[ILW] 保存データ：" + p);
            SettingsStore = SettingsStoreFactory?.Invoke() ?? DefaultSettingsStore();
            Settings = SettingsStore.Load(out var settingsProblems);
            saveProblems.AddRange(settingsProblems);
            foreach (var p in settingsProblems) Debug.LogWarning("[ILW] 設定：" + p);
            LoadStudy();

            // スマホ（タッチの画面）は小さい画面として、メニューと画面の表示の文字を大きくする（M2）
            UiKit.SmallScreen = TouchControls.Detect();
            Hud = GameHud.Create();
            if (TouchControls.Detect())
            {
                // スマホ：タッチの操作を出す（PC の操作はそのまま。docs/MOBILE_DESIGN.md の M1）
                Touch = TouchControls.Create();
                Hud.SetTouchMode(true);
            }
            ShowWarnings();
            foreach (var p in labProblems) Debug.LogWarning("[ILW] " + p);
            foreach (var p in Catalog.Problems) Debug.LogWarning("[ILW] " + p);
            LessonPanel = LessonPanel.Create();
            AlgoPanel = AlgoLessonPanel.Create();
            AlgoPanel.CloseRequested += CloseLesson;
            AlgoPanel.TryCodeRequested += OpenLessonCodeFromLesson;
            AlgoPanel.NextLessonRequested += OpenNextLabLesson;
            CodeLab = CodeLabPanel.Create();
            CodeLab.CloseRequested += CloseCodeLab;
            CodeLab.PasteHeld = () => input != null && input.PasteHeld;
            LessonPanel.CloseRequested += CloseLesson;
            Menus = MenuScreens.Create(!BrowserBridge.IsWeb, BrowserBridge.IsWeb);
            WireMenus();
            BuildTablet();
            BuildStudyApp();
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            Interactor.CurrentChanged += c => Hud.SetPrompt(c != null ? c.Prompt : null);
            States.Changed += (from, to) => ApplyState(from, to);

            input = new GameInput { Touch = Touch };
            ApplySettings(false);
            ApplyState(States.State, States.State);
            if (arrivalNotice != null) Hud.ShowNotice(arrivalNotice, 4f);
        }

        private CampusPlan PlanCampus() =>
            CampusLayout.Plan(Catalog.Lessons.Where(l => !EMBuildingLayout.IsBuildingLesson(l.Id.Value)).Select(l => new CampusLesson(l.Id, l.Unit)));

        private void BuildCampus()
        {
            // 電磁気学研究棟の教材はキャンパスの棟に出さない（研究棟の実験装置に出す）
            Plan = PlanCampus();
            Campus = CampusBuilder.Build(Plan);
            foreach (var t in Campus.Terminals) t.Used += UseTerminal;
            foreach (var d in Campus.Doors) WireDoor(d);
            if (Campus.LabGate != null) Campus.LabGate.Interacted += GoToLab;
            if (Campus.EMGate != null) Campus.EMGate.Interacted += GoToEMBuilding;
            if (ArrivedAs == Arrival.FromLab && Plan.LabGateArrival.HasValue)
            {
                // LAB から戻った：連絡通路のドアの前で、ロビーの方を向く
                spawnPosition = CampusBuilder.V(Plan.LabGateArrival.Value);
                spawnYaw = CampusBuilder.YawOf(-CampusBuilder.V(Directions.Unit(Plan.LabGateWing.Outward)));
            }
            else if (ArrivedAs == Arrival.FromEMBuilding)
            {
                // 研究棟から戻った：連絡通路のドアの前で、ドアと反対の方（ロビーの中）を向く
                spawnPosition = CampusBuilder.V(Plan.EMGateArrival);
                spawnYaw = CampusBuilder.YawOf(-CampusBuilder.V(Directions.Unit(Plan.EMGateOutward)));
            }
            else
            {
                spawnPosition = CampusBuilder.V(Plan.Spawn);
                spawnYaw = Plan.SpawnYaw;
            }
        }

        /// <summary>研究棟の階の教材の割り当て（null なら本来の割り当て）。テストで 2 階以上の教材を確かめるのに使う。</summary>
        public static IReadOnlyDictionary<int, IReadOnlyList<string>> EMLessonsOverride { get; set; }

        private static EMBuildingPlan PlanEMBuilding() => EMBuildingLayout.Plan(EMLessonsOverride ?? EMBuildingLayout.FloorLessons);

        private void BuildEMBuilding()
        {
            EMPlan = PlanEMBuilding();
            labProblems.AddRange(EMPlan.FindLessonProblems(Catalog.Lessons.Select(l => l.Id.Value)));
            EM = EMBuildingBuilder.Build(EMPlan);
            foreach (var p in EM.ElevatorPanels) p.Interacted += UseElevator;
            foreach (var t in EM.Terminals) t.Used += UseTerminal;
            spawnPosition = CampusBuilder.V(EMPlan.Spawn);
            spawnYaw = EMPlan.SpawnYaw;
        }

        // ---------------------------------------------------------------- 電磁気学研究棟のエレベーター

        /// <summary>エレベーターの階の一覧で、階 n を表す ID（教材ではないので成績は無い）。</summary>
        public static LessonId FloorChoice(int floor) => LessonId.Parse("physics.elevator.floor-" + floor);
        private const string FloorChoicePrefix = "physics.elevator.floor-";

        /// <summary>エレベーターの操作盤：行き先の階を選ぶ画面を出す（作っていない階にも行ける。実験室は閉じている）。</summary>
        public void UseElevator()
        {
            if (States.State != GameState.Exploring || EM == null) return;
            choosingAt = null;
            States.UseTerminal();
            var now = EM.VisibleFloor;
            var choices = EMPlan.Floors.OrderByDescending(f => f.Number).Select(f => new LessonChoice(FloorChoice(f.Number),
                f.Label + "　" + f.RoomName, f.Topics,
                (f.Number == now ? "今いる階" : "") + (f.Open ? "" : (f.Number == now ? "・" : "") + EMBuildingBuilder.PreparingText(f)))).ToList();
            Menus.ShowRoom("エレベーター（今：" + now + "階）", choices, "行き先の階を選んでください。");
        }

        /// <summary>階 n へ移る（エレベーターのかごの中に立ち、扉の方を向く）。</summary>
        public void GoToFloor(int floor)
        {
            if (EM == null) return;
            EM.ShowFloor(floor);
            Motor.Teleport(CampusBuilder.V(EMPlan.ElevatorStand, EMBuildingLayout.FloorY(floor)), 180f);
            CameraRig.SetYaw(180f);
            CameraRig.SnapNow();
            Interactor.Refresh();
            Sfx.Play(Sfx.Kind.Door);
            var f = EMPlan.Floor(floor);
            Hud?.ShowNotice(f.Label + "に着きました：" + f.RoomName + (f.Open ? "" : "・" + EMBuildingBuilder.PreparingText(f)));
        }

        /// <summary>ドアの音と、閉められなかったときのお知らせ。</summary>
        private void WireDoor(CampusDoor d)
        {
            d.Opened += _ => Sfx.Play(Sfx.Kind.Door);
            d.Closed += _ => Sfx.Play(Sfx.Kind.Door);
            d.CloseBlocked += _ => Hud?.ShowNotice("ドアの近く（ドアが動く所）から離れてから閉めてください。");
        }

        public const string LabRoomsFolder = "Lab/Rooms";

        private static IReadOnlyList<LabRoomData> ParseLabRooms() =>
            LabRoomParser.ParseAll(Resources.LoadAll<TextAsset>(LabRoomsFolder).Select(a => (a.name, a.text)));

        private void BuildLab()
        {
            try
            {
                LabRooms = ParseLabRooms();
            }
            catch (LabContentException e)
            {
                // 読めない研究室データは隠さずに画面に出す（読めた分も使わない：並び順が決められないため）
                labProblems.AddRange(e.Problems.Select(p => "研究室データ：" + p));
                LabRooms = new LabRoomData[0];
            }
            if (LabRooms.Count == 0 && labProblems.Count == 0) labProblems.Add("研究室データ（Resources/" + LabRoomsFolder + "）が1つも無い。");
            LabPlan = LabLayout.Plan(LabRooms.Select(r => r.ToSpec()));
            LoadLabAlgorithms();
            Lab = LabBuilder.Build(LabPlan, LabRooms.ToDictionary(r => r.Id, r => r.IsPreparing));
            RefreshLabGuide();
            foreach (var t in Lab.Terminals) t.Used += UseTerminal;
            foreach (var d in Lab.Doors) WireDoor(d);
            spawnPosition = CampusBuilder.V(LabPlan.Spawn);
            spawnYaw = LabPlan.SpawnYaw;
        }

        public const string LabAlgorithmsFolder = "Lab/Algorithms";

        /// <summary>LAB の教材のコード（Resources/Lab/Algorithms/&lt;id&gt;/&lt;file&gt;。file は「code-basic.c.txt」の形）。</summary>
        public static CCode LoadLabCode(string algorithmId, string file)
        {
            var name = file.EndsWith(".txt", StringComparison.Ordinal) ? file.Substring(0, file.Length - 4) : file;
            var asset = Resources.Load<TextAsset>(LabAlgorithmsFolder + "/" + algorithmId + "/" + name);
            if (asset == null) throw new KeyNotFoundException("コード " + algorithmId + "/" + file + " が無い。");
            return CCode.Parse(asset.text);
        }

        /// <summary>研究室データで「利用できます（verified）」の題材の教材データを読む。読めなければ隠さずに出し、その題材は出さない。</summary>
        private void LoadLabAlgorithms()
        {
            foreach (var topic in LabRooms.SelectMany(r => r.Topics).Where(t => t.Status == TopicStatus.Verified && t.AlgorithmId != null))
            {
                var id = topic.AlgorithmId;
                var asset = Resources.Load<TextAsset>(LabAlgorithmsFolder + "/" + id + "/content");
                if (asset == null) { labProblems.Add("教材 " + id + " のデータ（content.json）が無い。"); continue; }
                if (!AlgorithmCatalog.TryGet(id, out var engine)) { labProblems.Add("教材 " + id + " のアルゴリズムがエンジンに無いので出さない。"); continue; }
                try
                {
                    var c = AlgorithmContent.Parse(asset.text, id + "/content.json", AlgorithmCatalog.RequiredTexts(engine), f => LoadLabCode(id, f));
                    if (c.Status != "verified") { labProblems.Add("教材 " + id + " は検証が終わっていない（status = " + c.Status + "）ので出さない。"); continue; }
                    if (!LessonId.TryParse(id, out _, out var err)) { labProblems.Add("教材 " + id + "：" + err); continue; }
                    labAlgorithms[id] = c;
                }
                catch (LabContentException e) { labProblems.AddRange(e.Problems.Select(p => "教材データ：" + p)); }
            }
            BuildLessonCodes();
        }

        /// <summary>教材の C のコードに試すための main（demo-*.c.txt）をつないだものを、研究室の順に並べる。main が無ければ隠さずに出す。</summary>
        private void BuildLessonCodes()
        {
            lessonCodes.Clear();
            foreach (var room in LabRooms)
            foreach (var topic in room.Topics.Where(t => t.Status == TopicStatus.Verified && t.AlgorithmId != null && labAlgorithms.ContainsKey(t.AlgorithmId)))
            {
                var c = labAlgorithms[topic.AlgorithmId];
                foreach (var v in c.Variants)
                {
                    var demoName = LessonProgram.DemoFile(v.CodeFile);
                    var demo = Resources.Load<TextAsset>(LabAlgorithmsFolder + "/" + c.Id + "/" + demoName.Substring(0, demoName.Length - 4));
                    if (demo == null) { labProblems.Add("教材 " + c.Id + " の " + v.Id + " を試すための main（" + demoName + "）が無いので、コード実験室には出さない。"); continue; }
                    lessonCodes.Add(new LessonCodeEntry
                    {
                        Lesson = c.Id, LessonTitle = c.Title, Room = room.Name, Variant = v.Id, VariantLabel = v.Label,
                        Original = LessonProgram.Compose(LoadLabCode(c.Id, v.CodeFile), demo.text),
                        Slot = ILW.Save.ProgressRecord.LessonCodeSlot(LessonId.Parse(c.Id), v.Id),
                    });
                }
            }
        }

        /// <summary>出口の確認を出す範囲（キャンパス：ロビーの出口、LAB：連絡通路の入口）。</summary>
        public Box2 ExitTrigger => CurrentFacility == Facility.Campus ? Plan.ExitTrigger
            : CurrentFacility == Facility.EMBuilding ? EMPlan.ExitTrigger : LabPlan.ExitTrigger;

        /// <summary>キャンパスの情報棟の連絡通路から ALGORITHM LAB へ。</summary>
        public void GoToLab()
        {
            if (States.State != GameState.Exploring || LeavingTo != null) return;
            Leave(LabScene, Arrival.Default);
        }

        /// <summary>キャンパスの連絡通路から電磁気学研究棟へ。</summary>
        public void GoToEMBuilding()
        {
            if (States.State != GameState.Exploring || LeavingTo != null) return;
            Leave(EMScene, Arrival.Default);
        }

        /// <summary>進捗と設定を保存してからシーンを切り替える。</summary>
        private void Leave(string scene, Arrival arrival)
        {
            SaveProgress();
            SaveSettings();
            LeavingTo = scene;
            NextArrival = arrival;
            Motor.InputEnabled = false;
            Sfx.Play(Sfx.Kind.Door);
            SceneLoader(scene);
        }

        private bool UseMemoryStores => autoShot;

        private ISaveStore DefaultSaveStore() =>
            UseMemoryStores ? (ISaveStore)new MemorySaveStore() : new FileSaveStore(Path.Combine(Application.persistentDataPath, SaveFileName));

        private ISettingsStore DefaultSettingsStore() =>
            UseMemoryStores ? (ISettingsStore)new MemorySettingsStore() : new FileSettingsStore(Path.Combine(Application.persistentDataPath, SettingsFileName));

        private void ShowWarnings() => Hud.SetWarnings(Catalog.Problems.Concat(labProblems).Concat(saveProblems).ToList());

        private void WireMenus()
        {
            Menus.StartRequested += StartGame;
            Menus.QuitRequested += QuitGame;
            Menus.ResumeRequested += Resume;
            Menus.CloseLessonRequested += CloseLesson;
            Menus.ExitConfirmed += ConfirmExit;
            Menus.ExitDeclined += DeclineExit;
            Menus.ChoosingCancelled += CancelChoosing;
            Menus.LessonChosen += ChooseLesson;
            Menus.SettingsRequested += () => Menus.ShowSettings(Settings);
            Menus.SettingsChanged += _ => ApplySettings(true);
            Menus.SettingsClosed += () => SaveSettings();
        }

        // ---------------------------------------------------------------- 保存

        /// <summary>進捗を保存する。失敗したら隠さずに知らせる（ゲームは続ける）。</summary>
        public bool SaveProgress() => TrySave(() => SaveStore.Save(Progress), "進捗");

        /// <summary>設定を保存する。失敗したら隠さずに知らせる。</summary>
        public bool SaveSettings() => TrySave(() => SettingsStore.Save(Settings), "設定");

        private bool TrySave(Action save, string what)
        {
            try
            {
                save();
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                var text = what + "を保存できなかった：" + e.Message;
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
            RememberAlgorithmState();
            if (session == null || session.IsEnded || !session.Supports<IRestorable>()) return;
            Progress.Lesson(session.Id).SetState(session.Snapshot.Parameters);
        }

        /// <summary>開いている LAB の教材の ID（開いていなければ null）。</summary>
        private string openAlgorithm;

        /// <summary>LAB の教材が済んだか：理解度テストのすべての種類で 1 回以上正解（監査 X2、ユーザーの選択）。</summary>
        public bool IsLabLessonDone(LessonId id) => Progress.Has(id) && Progress.Lesson(id).CorrectKinds(QuizKinds.All) == QuizKinds.All.Length;

        /// <summary>LAB の教材の一覧・テストの画面に出す成績の文。</summary>
        public string LabRecordText(LessonId id)
        {
            if (!Progress.Has(id)) return "まだ開いていません";
            var p = Progress.Lesson(id);
            var kinds = p.CorrectKinds(QuizKinds.All);
            var attempts = p.Exercises.Values.Sum(x => x.Attempts);
            var answered = attempts == 0 ? "理解度テストはまだ解いていません" : "練習 " + attempts + " 問中 " + p.Exercises.Values.Sum(x => x.Correct) + " 問正解";
            return kinds == QuizKinds.All.Length
                ? "★ 済み（理解度テストの " + kinds + " 種類すべてで正解）　" + answered
                : "理解度テスト：" + kinds + "/" + QuizKinds.All.Length + " 種類で正解　" + answered;
        }

        /// <summary>LAB の教材の順：案内板の研究室の順、その中は端末の一覧の順（監査 X2、ユーザーの選択）。</summary>
        public IReadOnlyList<string> LabLessonOrder =>
            LabPlan == null ? new string[0] : LabPlan.Rooms.SelectMany(r => LabRooms.Where(d => d.Id == r.Id)
                .SelectMany(d => d.Topics.Where(t => t.Status == TopicStatus.Verified && t.AlgorithmId != null && labAlgorithms.ContainsKey(t.AlgorithmId))
                .Select(t => t.AlgorithmId))).ToList();

        /// <summary>id の次の LAB の教材（最後なら null）。</summary>
        public string NextLabLesson(string id)
        {
            var order = LabLessonOrder;
            var i = order.ToList().IndexOf(id);
            return i >= 0 && i + 1 < order.Count ? order[i + 1] : null;
        }

        /// <summary>ロビーの案内板に、研究室ごとの済んだ教材の数を書く。</summary>
        public void RefreshLabGuide()
        {
            if (Lab == null || LabPlan == null || Progress == null) return;
            var d = new Dictionary<string, (int done, int total)>();
            foreach (var room in LabRooms)
            {
                var ids = room.Topics.Where(t => t.Status == TopicStatus.Verified && t.AlgorithmId != null && labAlgorithms.ContainsKey(t.AlgorithmId)).Select(t => t.AlgorithmId).ToList();
                d[room.Id] = (ids.Count(x => IsLabLessonDone(LessonId.Parse(x))), ids.Count);
            }
            Lab.SetProgress(d);
        }

        /// <summary>「次の教材へ」：今の教材を閉じて（続きの場所を保存して）、次の教材を開く。</summary>
        public void OpenNextLabLesson()
        {
            if (openAlgorithm == null) return;
            var next = NextLabLesson(openAlgorithm);
            if (next == null) return;
            CloseLesson();
            OpenAlgorithm(LessonId.Parse(next));
        }

        /// <summary>LAB の教材の続きの場所（段階・書き方・例）を進捗に入れる（監査 X1）。</summary>
        private void RememberAlgorithmState()
        {
            if (openAlgorithm == null || AlgoPanel == null || !AlgoPanel.IsOpen || AlgoPanel.Player == null) return;
            var (tab, variant, example) = AlgoPanel.ResumePoint;
            Progress.Lesson(LessonId.Parse(openAlgorithm)).SetState(new Dictionary<string, ParameterValue>
            {
                [ResumeTabKey] = ParameterValue.Choice(tab.ToString()),
                [ResumeVariantKey] = ParameterValue.Choice(variant),
                [ResumeExampleKey] = ParameterValue.Integer(example),
            });
        }

        public const string ResumeTabKey = "lab_tab", ResumeVariantKey = "lab_variant", ResumeExampleKey = "lab_example";

        /// <summary>保存された続きの場所に戻す。戻せなければ理由を見出しに出し、保存を消して最初から。</summary>
        private void ResumeAlgorithm(LessonId id)
        {
            var saved = Progress.Has(id) ? Progress.Lesson(id).State : null;
            if (saved == null) return;
            string reason = null;
            if (!saved.TryGetValue(ResumeTabKey, out var t) || t.Kind != ParameterKind.Choice
                || !Enum.TryParse<AlgoLessonPanel.Tab>(t.AsChoice, out var tab)
                || !saved.TryGetValue(ResumeVariantKey, out var v) || v.Kind != ParameterKind.Choice
                || !saved.TryGetValue(ResumeExampleKey, out var e) || e.Kind != ParameterKind.Integer)
                reason = "保存の形が違う";
            else AlgoPanel.Resume(tab, v.AsChoice, e.AsInteger, out reason);
            if (reason == null) return;
            var message = "前回の続きに戻せなかったので最初から始める：" + reason;
            Debug.LogWarning("[ILW] " + message);
            Progress.Lesson(id).ClearState();
            AlgoPanel.Notice(message);
        }

        /// <summary>教材画面に渡す成績（記録したらすぐ保存する）。</summary>
        private sealed class LessonExerciseProgress : IGuidedExerciseProgress, IGuidedProgressAvailability
        {
            private readonly GameBootstrap game;
            private readonly LessonId id;

            public LessonExerciseProgress(GameBootstrap game, LessonId id) { this.game = game; this.id = id; }

            public bool CanPersistGuided => !game.guidedLegacyLoadUnsafe;
            public IGuidedProgressStore CreateGuidedStore() =>
                game.UseMemoryStores || SaveStoreFactory != null || StudyStoreFactory != null
                    ? (IGuidedProgressStore)(game.guidedMemory ?? (game.guidedMemory = new MemoryGuidedProgressStore()))
                    : new FileGuidedProgressStore(Application.persistentDataPath);

            public ExerciseScore Score(string kindId) => game.Progress.Lesson(id).Score(kindId);

            public void Record(string kindId, bool correct, string mistake = null, int hints = 0)
            {
                game.Progress.Lesson(id).Record(kindId, correct);
                game.RecordStudy(new StudyKey(id.Value, StudyKind.Exercise, kindId), correct, mistake, hints);
                game.RememberLessonState();
                game.SaveProgress();
            }

            public void RecordPrediction(bool hit) => game.RecordStudy(new StudyKey(id.Value, StudyKind.Prediction, ""), hit, null, 0);

            // ガイドだけが利用する明示的な成否付き経路。旧教材の Record/RecordPrediction は変更しない。
            public bool TryRecordGuidedCheck(string kindId, bool correct, string mistake, int hints)
            {
                if (game.guidedLegacyLoadUnsafe) return false;
                game.Progress.Lesson(id).Record(kindId, correct);
                var studySaved = game.RecordStudyChecked(new StudyKey(id.Value, StudyKind.Exercise, kindId), correct, mistake, hints);
                game.RememberLessonState();
                var progressSaved = game.SaveProgress();
                return studySaved && progressSaved;
            }

            public bool TryRecordGuidedPrediction(bool hit) =>
                !game.guidedLegacyLoadUnsafe && game.RecordStudyChecked(new StudyKey(id.Value, StudyKind.Prediction, ""), hit, null, 0);
        }

        // ---------------------------------------------------------------- 設定

        /// <summary>設定を反映する。画面の大きさは、ユーザーが変えたときと起動時（Windows 版）だけ変える。</summary>
        private void ApplySettings(bool fromUser)
        {
            Sfx.Volume = Settings.Volume;
            input.MouseSensitivity = Settings.MouseSensitivity;
            CameraRig.SetMode(Settings.FirstPerson ? ViewMode.FirstPerson : ViewMode.ThirdPerson);
            ApplyScreen(fromUser);
        }

        private void ApplyScreen(bool fromUser)
        {
            if (Application.isEditor || autoShot) return; // エディタと自動撮影（起動引数で大きさを決める）では変えない
            if (BrowserBridge.IsWeb)
            {
                // ブラウザの全画面は、ユーザーの操作のときにしか許されない（起動時は画面いっぱいのページで遊ぶ）
                if (fromUser) Screen.fullScreen = Settings.FullScreen;
                return;
            }
            var w = Display.main.systemWidth;
            var h = Display.main.systemHeight;
            if (Settings.FullScreen)
            {
                if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow || Screen.width != w)
                    Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            }
            else if (Screen.fullScreenMode != FullScreenMode.Windowed)
            {
                // ウィンドウは画面の 8 割の大きさ（16:9）
                var ww = Mathf.Min(Mathf.RoundToInt(w * 0.8f), Mathf.RoundToInt(h * 0.8f * 16f / 9f));
                Screen.SetResolution(ww, Mathf.RoundToInt(ww * 9f / 16f), FullScreenMode.Windowed);
            }
        }

        // ---------------------------------------------------------------- 組み立て

        private void BuildPlayer()
        {
            var go = new GameObject("Player");
            go.AddComponent<CharacterController>();
            Motor = go.AddComponent<PlayerMotor>();
            Avatar = PlayerAvatar.Build(go.transform);
            Animator = go.AddComponent<PlayerAnimator>();
            Animator.Bind(Avatar, Motor);
            Interactor = go.AddComponent<PlayerInteractor>();
            Motor.Teleport(spawnPosition, spawnYaw);
        }

        private void BuildCamera()
        {
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 65f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.77f, 0.92f); // 空の色（屋外が見えるのはタイトル画面）
            camGo.AddComponent<AudioListener>();
            CameraRig = camGo.AddComponent<CameraRig>();
            CameraRig.SetYaw(spawnYaw);
            CameraRig.Target = Motor.transform;
            // LAB は屋内だけなので背景は暗い色
            if (CurrentFacility != Facility.Campus) cam.backgroundColor = new Color(0.08f, 0.10f, 0.14f);
            CameraRig.ModeChanged += m => Avatar.SetHeadVisible(m == ViewMode.ThirdPerson);
            Interactor.ForwardProvider = () => CameraRig.FlatForward;
        }

        // ---------------------------------------------------------------- 毎フレーム

        private void Update()
        {
            var dt = Time.deltaTime;
            switch (States.State)
            {
                case GameState.Title:
                    CameraRig.SetObserveYaw(CameraRig.ObserveYaw + Time.unscaledDeltaTime * TitleOrbitSpeed);
                    if (ReadDeviceInput && input.BackPressed && Menus.SettingsVisible) Menus.HideSettings();
                    break;

                case GameState.Exploring:
                    if (ReadDeviceInput)
                    {
                        if (input.BackPressed) { Pause(); return; }
                        if (input.TabletPressed) { OpenTablet(); return; }
                        if (BrowserBridge.IsWeb && Touch == null)
                        {
                            // Web 版：画面をクリックしたときだけマウスを閉じ込める（メニューを Esc で閉じた直後に、その Esc の続きで閉じ込めない）
                            if (input.ClickPressed && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                                Cursor.lockState = CursorLockMode.Locked;
                            if (WatchPointerLock()) return;
                        }
                        // 視点はマウスを閉じ込めているときだけ回す（Web 版でクリックしに行く間に回らないように）
                        if (Touch != null || !BrowserBridge.IsWeb || BrowserBridge.PointerLocked) CameraRig.ApplyLook(input.LookDegrees);
                        if (input.ToggleViewPressed) ToggleView();
                        if (input.InteractPressed && Interactor.TryInteract()) Animator.PlayReach();
                        Motor.Step(input.Move, CameraRig.FlatForward, input.Run, CameraRig.Mode == ViewMode.FirstPerson, dt, input.JumpPressed);
                    }
                    if (States.State == GameState.Exploring)
                    {
                        // 案内の文は対象が同じでも変わる（ドアの「開ける／閉める」）ので毎回出し直す
                        var current = Interactor.Current;
                        Hud.SetPrompt(current != null ? current.Prompt : null);
                        Touch?.SetInteractAvailable(current != null);
                        CheckExit();
                    }
                    break;

                case GameState.ChoosingLesson:
                    if (ReadDeviceInput && input.BackPressed) CancelChoosing();
                    break;

                case GameState.InLesson:
                    if (!ReadDeviceInput) break;
                    if (CodeLab.IsOpen)
                    {
                        // 入力欄の Esc は入力欄を離れるだけ。カメラは動かさない（ホイールはコードを流すのに使う）
                        if (input.BackPressed && !CodeLab.ConsumesBack) { Pause(); return; }
                        break;
                    }
                    if (input.BackPressed && (LessonPanel.Back() || AlgoPanel.Back())) return; // 質問文の画面だけを閉じる
                    if (input.BackPressed) { Pause(); return; }
                    // 右ボタンを押しながら動かすと 3D 表示の周りを回る。ホイールで近づく・離れる
                    if (input.OrbitHeld) CameraRig.Orbit(input.LookDegrees);
                    CameraRig.Zoom(input.ZoomAmount);
                    break;

                case GameState.Paused:
                    if (ReadDeviceInput && input.BackPressed)
                    {
                        if (Menus.SettingsVisible) Menus.HideSettings();
                        else Resume();
                    }
                    break;

                case GameState.UsingTablet:
                    UpdateTablet();
                    break;

                case GameState.ConfirmingExit:
                    if (ReadDeviceInput && input.BackPressed) DeclineExit();
                    break;
            }
        }

        /// <summary>
        /// Web 版：マウスの閉じ込めが外れたら（ブラウザが Esc を受け取ったら）メニューを開く。
        /// 閉じ込めていないときは、画面をクリックするよう案内する。メニューを開いたら true。
        /// </summary>
        private bool WatchPointerLock()
        {
            var locked = BrowserBridge.PointerLocked;
            Hud.SetHint(locked ? null : "画面をクリックすると、マウスで視点を動かせます（Esc：メニュー）");
            if (locked)
            {
                // 少しの間続いた閉じ込めだけを数える（すぐ外れたものでメニューを開かない）
                if (lockedSince < 0f) lockedSince = Time.unscaledTime;
                if (Time.unscaledTime - lockedSince >= PointerLockSettle) hadPointerLock = true;
                return false;
            }
            lockedSince = -1f;
            if (!hadPointerLock) return false;
            hadPointerLock = false;
            Cursor.lockState = CursorLockMode.None; // もう一度閉じ込めるのは、次に画面をクリックしたとき
            Pause();
            return true;
        }

        private void ToggleView()
        {
            CameraRig.ToggleMode();
            Settings.FirstPerson = CameraRig.Mode == ViewMode.FirstPerson;
            SaveSettings();
        }

        // ---------------------------------------------------------------- タイトル・メニュー

        /// <summary>タイトル画面から始める（ロビーのスタート地点から）。</summary>
        public void StartGame()
        {
            if (States.State != GameState.Title) return;
            Menus.HideSettings();
            CameraRig.EndObserve();
            Motor.Teleport(CampusBuilder.V(Plan.Spawn), Plan.SpawnYaw);
            CameraRig.SetYaw(Plan.SpawnYaw);
            CameraRig.SnapNow();
            States.Start();
        }

        public void Pause()
        {
            if (!States.CanPause) return;
            States.Pause();
        }

        public void Resume()
        {
            if (States.State != GameState.Paused) return;
            Menus.HideSettings();
            States.Resume();
        }

        /// <summary>「ゲームを終了」：進捗と設定を保存して終わる（Windows 版だけ。Web 版にはボタンが無い）。</summary>
        public void QuitGame()
        {
            RememberLessonState();
            SaveProgress();
            SaveSettings();
            SaveStudyIfCounted();
            if (QuitHandler != null) QuitHandler();
            else Application.Quit();
        }

        /// <summary>出口の手前に来たら「タイトル画面に戻りますか？」を出す。</summary>
        public void CheckExit()
        {
            if (LeavingTo != null) return;
            if (EM != null && EM.VisibleFloor != 1) return; // 出口は 1 階だけ
            var p = Motor.transform.position;
            if (ExitTrigger.Contains(new Vec2(p.x, p.z))) States.AskExit();
        }

        private void ConfirmExit()
        {
            if (States.State != GameState.ConfirmingExit || LeavingTo != null) return;
            if (CurrentFacility == Facility.AlgorithmLab)
            {
                // LAB の出口：キャンパスの情報棟の連絡通路の前へ（タイトル画面は出さない）
                Menus.HideAll();
                Leave(CampusScene, Arrival.FromLab);
                return;
            }
            if (CurrentFacility == Facility.EMBuilding)
            {
                Menus.HideAll();
                Leave(CampusScene, Arrival.FromEMBuilding);
                return;
            }
            SaveProgress();
            States.ConfirmExit();
        }

        /// <summary>「いいえ」：出口から少し離れたところに戻す（続けて聞かれないように）。</summary>
        private void DeclineExit()
        {
            if (States.State != GameState.ConfirmingExit) return;
            var p = Motor.transform.position;
            Motor.Teleport(new Vector3(p.x, 0f, ExitTrigger.MaxZ + 1.5f), 0f);
            CameraRig.SetYaw(0f);
            CameraRig.SnapNow();
            States.DeclineExit();
        }

        // ---------------------------------------------------------------- 教材

        /// <summary>部屋の端末を調べた：この部屋の教材の一覧を出す。</summary>
        public void UseTerminal(RoomTerminal terminal)
        {
            if (States.State != GameState.Exploring) return;
            if (terminal.LabRoomId != null) { UseLabTerminal(terminal); return; }
            if (CurrentFacility == Facility.EMBuilding) { UseEMTerminal(terminal); return; }
            choosingAt = terminal;
            States.UseTerminal();
            // LAB へ移した教材は一覧に出さず、移った先を案内する（保存データの成績は消さずに残す）
            var choices = terminal.Room.Lessons.Where(id => !MovedToLab.ContainsKey(id.Value)).Select(id =>
            {
                var def = Catalog.Definition(id);
                return new LessonChoice(id, def.Title, def.Summary, RecordText(id));
            }).ToList();
            var moved = terminal.Room.Lessons.Where(id => MovedToLab.ContainsKey(id.Value)).ToList();
            if (moved.Count == 0) { Menus.ShowRoom(terminal.Room.Name, choices); return; }
            var guide = string.Join("\n", moved.Select(id => MovedText(Catalog.Definition(id).Title, MovedToLab[id.Value])));
            if (choices.Count == 0) Menus.ShowRoom(terminal.Room.Name, choices, "この部屋の教材は ALGORITHM LAB へ移りました。", guide);
            else Menus.ShowRoom(terminal.Room.Name, choices, "学ぶ教材を選んでください。\n" + guide);
        }

        /// <summary>
        /// 情報棟から ALGORITHM LAB へ移した教材（教材 ID → 移った先）。端末の一覧には出さず、移った先を案内する。
        /// 保存データの成績はそのまま残す（第 5 段階で決定：情報棟から外して LAB へ案内）。
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> MovedToLab = new Dictionary<string, string>
        {
            ["info.graph.shortest-path"] = "グラフ理論研究室の「ダイクストラ法」",
        };

        public static string MovedText(string title, string destination) =>
            "「" + title + "」は、ALGORITHM LAB の" + destination + "へ移りました。この棟（情報棟）の廊下の突き当たりのドアから LAB へ行けます。" +
            "LAB の教材は、表示する C 言語のコードをテストで確かめた教材です（これまでの成績は保存データに残してあります）。";

        /// <summary>LAB の研究室の端末：研究室の説明と、扱う題材の一覧・状態を出す（Phase 2 では教材はまだ無い）。</summary>
        private void UseLabTerminal(RoomTerminal terminal)
        {
            var data = LabRooms.First(r => r.Id == terminal.LabRoomId);
            choosingAt = terminal;
            States.UseTerminal();
            var choices = data.Topics.Where(t => t.Status == TopicStatus.Verified && t.AlgorithmId != null && labAlgorithms.ContainsKey(t.AlgorithmId))
                .Select(t =>
                {
                    var c = labAlgorithms[t.AlgorithmId];
                    var id = LessonId.Parse(c.Id);
                    return new LessonChoice(id, c.Title, c.Summary, RecordText(id));
                }).ToList();
            if (data.Topics.Any(t => t.Status == TopicStatus.Verified && t.Tool == "code-lab"))
                choices.Insert(0, new LessonChoice(CodeLabChoice, "コード実験室",
                    "C のコードを書いて実行する。ひな形から始めて書き換えられる。未定義の動作は理由を出して止まる。",
                    "保存したコード " + ILW.Save.ProgressRecord.CodeSlots.Count(s => Progress.Code(s) != null) + " / " + ILW.Save.ProgressRecord.CodeSlots.Count + " 件"));
            if (data.Topics.Any(t => t.Status == TopicStatus.Verified && t.Tool == "lesson-code") && lessonCodes.Count > 0)
                choices.Insert(choices.Count > 0 && choices[0].Id.Value == CodeLabChoice.Value ? 1 : 0, new LessonChoice(LessonCodeChoice, "教材のCのコードを書き換えて試す",
                    "教材の C のコードに試すための main をつないで、コード実験室で開く（" + lessonCodes.Count + " 個の書き方）。書き換えると、交換の回数などがどう変わるかを、行ごとの実行した回数で見られる。",
                    "書き換えた教材のコード " + lessonCodes.Count(e => Progress.Code(e.Slot) != null) + " 個"));
            if (choices.Count == 0) Menus.ShowRoom(data.Name, choices, data.Summary, LabTopicsText(data));
            else
            {
                // 題材の一覧はボタンと同じなので、まだ使えない題材だけを書く（監査 U2：長い一覧が切れていた）
                var pending = data.Topics.Where(x => x.Status != TopicStatus.Verified).Select(x => x.Title).ToList();
                Menus.ShowRoom(data.Name, choices, data.Summary + (pending.Count > 0 ? "\n準備中の題材：" + string.Join("・", pending) : ""));
            }
        }

        /// <summary>電磁気学研究棟の実験装置：その階の実験を選ぶ画面を出す。</summary>
        private void UseEMTerminal(RoomTerminal terminal)
        {
            choosingAt = terminal;
            States.UseTerminal();
            var choices = EMLessons(EM.FloorOf(terminal)).Select(l => new LessonChoice(l.Id, l.Title, l.Summary, RecordText(l.Id))).ToList();
            if (choices.Count == 0) Menus.ShowRoom(terminal.Label, choices, "実験を選んでください。", "実験はまだ置いていません（作成中）。");
            else Menus.ShowRoom(terminal.Label, choices, "実験を選んでください。理論 → 予測 → 実験 → 比較 → 確認問題（練習問題のタブ）の順に進めます。");
        }

        /// <summary>階に置いた教材（割り当ての順。教材データの無いものは出さず、起動時に知らせてある）。</summary>
        private IEnumerable<LessonDefinition> EMLessons(EMFloor floor) =>
            floor.Lessons.Select(id => Catalog.Lessons.FirstOrDefault(l => l.Id.Value == id)).Where(l => l != null);

        /// <summary>研究室で扱う題材と、今の状態。</summary>
        public static string LabTopicsText(LabRoomData data)
        {
            string Status(LabTopic t) => t.Status == TopicStatus.Verified ? "利用できます" : t.Status == TopicStatus.Draft ? "作成中" : "予定";
            string Stage(LabTopic t) => t.Stage > 0 ? "（第" + t.Stage + "段階）" : "";
            var lines = data.Topics.Select(t => "・" + t.Title + Stage(t) + "：" + Status(t));
            var text = "扱う題材\n" + string.Join("\n", lines);
            if (data.IsPreparing)
                text += "\n\n準備中：教材は、アルゴリズムの実装とテスト、表示するC言語のコードの検証、内容の確認が終わったものから順に置きます。";
            return text;
        }

        private IReadOnlyList<string> ExerciseKindIds(LessonId id)
        {
            if (emExerciseKinds.TryGetValue(id.Value, out var cached)) return cached;
            if (Catalog == null || !Catalog.Registry.Contains(id) || Catalog.Lessons.All(l => l.Id != id)) return new string[0];
            var s = LessonSession.Start(Catalog.Registry, Catalog.Definition(id), new LessonContext());
            try
            {
                var a = s.Feature<IAssessable>();
                cached = a == null ? (IReadOnlyList<string>)new string[0] : a.ExerciseKinds.Select(k => k.Id).ToList().AsReadOnly();
            }
            finally { s.End(); }
            emExerciseKinds[id.Value] = cached;
            return cached;
        }

        /// <summary>研究棟の教材が済んだか：確認問題のすべての種類で 1 回以上正解（設計 §4.4・Q10）。</summary>
        public bool IsEMLessonDone(LessonId id)
        {
            if (!Progress.Has(id)) return false;
            var all = ExerciseKindIds(id);
            return all.Count > 0 && Progress.Lesson(id).CorrectKinds(all) == all.Count;
        }

        /// <summary>研究棟の実験装置のメニューに出す成績の文（ALGORITHM LAB の LabRecordText に合わせる）。</summary>
        public string EMRecordText(LessonId id)
        {
            if (!Progress.Has(id)) return "まだ開いていません";
            var all = ExerciseKindIds(id);
            var p = Progress.Lesson(id);
            var attempts = p.Exercises.Values.Sum(x => x.Attempts);
            var answered = attempts == 0 ? "確認問題はまだ解いていません" : "確認問題 " + attempts + " 問中 " + p.Exercises.Values.Sum(x => x.Correct) + " 問正解";
            if (all.Count == 0) return answered;
            var kinds = p.CorrectKinds(all);
            return kinds == all.Count
                ? "★ 済み（確認問題の " + kinds + " 種類すべてで正解）　" + answered
                : "確認問題：" + kinds + "/" + all.Count + " 種類で正解　" + answered;
        }

        /// <summary>これまでの成績の説明（一覧に出す）。</summary>
        public string RecordText(LessonId id)
        {
            if (!Progress.Has(id)) return "まだ開いていません";
            if (labAlgorithms.ContainsKey(id.Value)) return LabRecordText(id);
            if (EMBuildingLayout.IsBuildingLesson(id.Value)) return EMRecordText(id);
            var scores = Progress.Lesson(id).Exercises.Values.ToList();
            var attempts = scores.Sum(s => s.Attempts);
            if (attempts == 0) return "練習問題はまだ解いていません";
            return "練習問題 " + attempts + "問中 " + scores.Sum(s => s.Correct) + "問正解";
        }

        public void ChooseLesson(LessonId id)
        {
            if (States.State != GameState.ChoosingLesson) return;
            if (CurrentFacility == Facility.EMBuilding && id.Value.StartsWith(FloorChoicePrefix, StringComparison.Ordinal))
            {
                choosingAt = null;
                States.CancelChoosing();
                GoToFloor(int.Parse(id.Value.Substring(FloorChoicePrefix.Length), System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (CurrentFacility == Facility.AlgorithmLab && id.Value == CodeLabChoice.Value) OpenCodeLab();
            else if (CurrentFacility == Facility.AlgorithmLab && id.Value == LessonCodeChoice.Value) { OpenCodeLab(); CodeLab.ShowPicker(true); }
            else if (CurrentFacility == Facility.AlgorithmLab) OpenAlgorithm(id);
            else OpenLesson(id);
        }

        public void CancelChoosing()
        {
            if (States.State != GameState.ChoosingLesson) return;
            choosingAt = null;
            States.CancelChoosing();
        }

        /// <summary>
        /// 教材を開く。教材の部屋の端末の上に 3D 表示を出し、キャラクターは端末の前に立つ
        /// （閉じたときにその部屋にいるように。歩いて来ていれば、ほぼ同じ場所）。
        /// </summary>
        public void OpenLesson(LessonId id)
        {
            if (!States.CanEnterLesson || (Campus == null && EM == null)) return; // LAB の教材は別の仕組み（OpenAlgorithm）
            RoomTerminal terminal;
            Vector3 stand, center;
            float yaw, maxDistance;
            if (EM != null)
            {
                // 研究棟：実験装置の端末の前に立ち、実験台の盤の上を 3D 表示の場所にする
                terminal = choosingAt ?? EM.TerminalOf(EM.VisibleFloor);
                yaw = terminal.StageYaw;
                stand = terminal.transform.position - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.9f;
                center = CampusBuilder.V(EMPlan.Bench, EMBuildingLayout.FloorY(EM.VisibleFloor) + EMBuildingBuilder.BenchTop + 0.022f);
                maxDistance = 3.2f;
            }
            else
            {
                var room = Plan.RoomOf(id);
                terminal = Campus.TerminalOf(room);
                yaw = room.StageYaw;
                stand = CampusBuilder.V(room.StandPoint);
                center = terminal.StagePosition;
                maxDistance = CampusLayout.TerminalDepth - 0.6f;
            }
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

            Motor.Teleport(stand, yaw);
            CameraRig.SetYaw(yaw);
            presenting = terminal;
            choosingAt = null;
            Stage = EM != null ? BuildBenchStage(center, yaw) : BuildStage(center, yaw);
            terminal.SetPresenting(true);
            SetPlayerVisible(false);
            // カメラは部屋の中に収まる距離まで（ドアの側の壁を越えない）
            CameraRig.BeginObserve(center, yaw, EM != null ? 1.45f : ObserveDistance, Vector3.zero, maxDistance, minDistance: EM != null ? 1.2f : (float?)null);

            Hud?.ShowNotice(null); // 「〜階に着きました」が 3D の図に重ならないようにする
            LessonPanel.Open(session, Stage, new LessonExerciseProgress(this, id));
            session.SnapshotChanged += _ => CountExperiment(id);
            if (LessonPanel.View is IObservePreference pref) CameraRig.SetObservePitch(pref.ObservePitch);
            if (LessonPanel.View is IObserveDistance near) CameraRig.SetObserveDistance(near.ObserveDistance);
            Sfx.Play(Sfx.Kind.Open);
            if (restoreMessage != null) LessonPanel.ShowMessage(restoreMessage);
            States.EnterLesson();
        }

        /// <summary>
        /// LAB の教材を開く：教材のある研究室の端末の上に 3D 表示の場所を作り、5 段階の教材画面を出す。
        /// キャラクターは端末の前に立つ。成績は campus の教材と同じ形で保存する。
        /// </summary>
        public void OpenAlgorithm(LessonId id)
        {
            if (!States.CanEnterLesson || Lab == null) return;
            if (!labAlgorithms.TryGetValue(id.Value, out var content)) throw new KeyNotFoundException("LAB の教材 " + id + " が無い（検証済みの教材だけ開ける）。");
            var room = LabPlan.Room(content.Room);
            var terminal = Lab.TerminalOf(room.Id);
            Motor.Teleport(CampusBuilder.V(room.StandPoint), room.StageYaw);
            CameraRig.SetYaw(room.StageYaw);
            presenting = terminal;
            choosingAt = null;
            var center = terminal.StagePosition;
            Stage = BuildStage(center, terminal.StageYaw);
            terminal.SetPresenting(true);
            SetPlayerVisible(false);
            CameraRig.BeginObserve(center, terminal.StageYaw, ObserveDistance, Vector3.zero, LabLayout.DeviceDepth - 0.6f);
            var next = NextLabLesson(id.Value);
            AlgoPanel.NextLessonTitle = next == null ? null : labAlgorithms[next].Title;
            AlgoPanel.DoneText = () => LabRecordText(id);
            AlgoPanel.Open(content, f => LoadLabCode(content.Id, f), Stage, new LessonExerciseProgress(this, id));
            openAlgorithm = id.Value;
            ResumeAlgorithm(id);
            Sfx.Play(Sfx.Kind.Open);
            States.EnterLesson();
        }

        /// <summary>
        /// コード実験室を開く（教材中と同じ状態にして、閉じる・中断のメニューを同じにする）。3D 表示は使わないので、
        /// キャラクターは端末の前に立たせるだけにする。
        /// </summary>
        public void OpenCodeLab()
        {
            if (!States.CanEnterLesson || Lab == null) return;
            presenting = choosingAt;
            choosingAt = null;
            CodeLab.LessonCodes = lessonCodes;
            CodeLab.Open(Progress, SaveProgress);
            Sfx.Play(Sfx.Kind.Open);
            States.EnterLesson();
        }

        /// <summary>教材の STEP 4 から、その書き方のコードをコード実験室で開く（閉じると教材に戻る）。</summary>
        public void OpenLessonCodeFromLesson(string lesson, string variant)
        {
            if (States.State != GameState.InLesson || !AlgoPanel.IsOpen || CodeLab.IsOpen) return;
            AlgoPanel.SetHidden(true);
            CodeLabOverLesson = true;
            CodeLab.LessonCodes = lessonCodes;
            CodeLab.Open(Progress, SaveProgress);
            CodeLab.OpenLessonCode(lesson, variant);
            Sfx.Play(Sfx.Kind.Open);
        }

        /// <summary>コード実験室の「閉じる」：教材の上に開いていたら教材に戻り、そうでなければ探索に戻る。</summary>
        public void CloseCodeLab()
        {
            if (!CodeLabOverLesson) { CloseLesson(); return; }
            CodeLab.Close();
            CodeLabOverLesson = false;
            AlgoPanel.SetHidden(false);
            SaveProgress();
        }

        /// <summary>教材を閉じて探索に戻る（教材中、またはメニューの「教材を閉じる」から）。</summary>
        public void CloseLesson()
        {
            var fromPause = States.State == GameState.Paused && States.ResumeTo == GameState.InLesson;
            if (States.State != GameState.InLesson && !fromPause) return;
            RememberLessonState();
            SaveProgress();
            SaveStudyIfCounted();
            if (session != null)
            {
                LessonPanel.Close();
                session.End();
                session = null;
            }
            if (AlgoPanel.IsOpen) AlgoPanel.Close();
            openAlgorithm = null;
            RefreshLabGuide();
            if (CodeLab.IsOpen) CodeLab.Close();
            CodeLabOverLesson = false;
            if (Stage != null) Destroy(Stage.gameObject);
            Stage = null;
            presenting?.SetPresenting(false);
            presenting = null;
            SetPlayerVisible(true);
            CameraRig.EndObserve();
            if (fromPause) States.CloseLessonFromPause();
            else States.ExitLesson();
        }

        /// <summary>研究棟の実験台の上の 3D 表示の場所（背景の板は置かない。実験台の盤がそのまま舞台）。</summary>
        private static Transform BuildBenchStage(Vector3 center, float yaw)
        {
            var stage = new GameObject("LessonStage").transform;
            stage.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            return stage;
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
            var backdrop = Palette.CreateMeshObject("Backdrop", OwnedMeshes.Own(stage.gameObject, board.Build("Backdrop")), new Color(0.06f, 0.09f, 0.14f), stage);
            backdrop.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var frameObject = Palette.CreateMeshObject("Frame", OwnedMeshes.Own(stage.gameObject, frame.Build("Frame")), Palette.Mathematics, stage, 1.2f);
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

        // ---------------------------------------------------------------- 状態が変わったとき

        private void ApplyState(GameState from, GameState to)
        {
            var exploring = to == GameState.Exploring;
            Motor.InputEnabled = exploring;
            Interactor.enabled = exploring;
            Hud.SetExploringVisible(exploring);
            Touch?.SetExploringVisible(exploring);
            Hud.SetHint(null);
            hadPointerLock = false;
            if (exploring)
            {
                // 対象が変わらないと CurrentChanged は来ないので、戻ったときに案内を出し直す
                Interactor.Refresh();
                Hud.SetPrompt(Interactor.Current != null ? Interactor.Current.Prompt : null);
            }
            // Windows 版は歩いている間マウスを閉じ込める。Web 版は画面をクリックしたときに閉じ込める（Update）
            var lockNow = exploring && !BrowserBridge.IsWeb && Touch == null && !autoShot; // 自動撮影では、人のマウスをつかまない
            Cursor.lockState = lockNow ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockNow;
            lockedSince = -1f;
            // メニューのボタンが選ばれたままだと、Space（ジャンプ）でそのボタンが押されてしまうので外す
            if (exploring && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            // メニューの間は時間を止める（教材の自動再生・歩く動きも止まる）
            Time.timeScale = to == GameState.Paused ? 0f : 1f;
            ApplyTabletState(to);

            switch (to)
            {
                case GameState.Title:
                    Menus.ShowTitle(Progress.LessonIds.Any(), TitleInfo());
                    SetPlayerVisible(true);
                    var b = Plan.Bounds;
                    var size = Mathf.Max(b.Width, b.Depth);
                    // 左の帯（タイトルとボタン）に隠れないよう、見る点を左へずらしてキャンパスを画面の右寄りに映す
                    CameraRig.BeginObserve(CampusBuilder.V(b.Center, 2f), from == GameState.Title ? 200f : CameraRig.Yaw + 180f,
                        size * 0.95f, new Vector3(-size * 0.22f, 0f, 0f), size * 1.2f, false);
                    CameraRig.SetObservePitch(30f);
                    CameraRig.SnapNow();
                    break;
                case GameState.Paused:
                    Menus.ShowPause(States.ResumeTo == GameState.InLesson);
                    break;
                case GameState.ConfirmingExit:
                    if (CurrentFacility == Facility.AlgorithmLab) Menus.ShowConfirmExit("キャンパスに戻りますか？", "情報棟の連絡通路に出ます。");
                    else if (CurrentFacility == Facility.EMBuilding) Menus.ShowConfirmExit("キャンパスに戻りますか？", "研究棟への連絡通路の前に出ます。");
                    else Menus.ShowConfirmExit();
                    break;
                case GameState.ChoosingLesson:
                    break; // 一覧は UseTerminal で出す
                default:
                    Menus.HideSettings();
                    Menus.HideAll();
                    break;
            }
        }

        private string TitleInfo()
        {
            var lessons = Plan.Rooms.Sum(r => r.Lessons.Count);
            return Plan.Wings.Count + "棟・" + Plan.Rooms.Count + "部屋・" + lessons + "教材　v" + Application.version + "\n"
                   + (Touch != null ? "操作：左側で移動　右側をなぞって視点　右下のボタンで調べる・跳ぶ" : "操作：WASD 移動　マウス 視点　E 調べる　G ゲームパッド　Esc メニュー");
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (session == null && openAlgorithm != null && SaveStore != null)
            {
                // LAB の教材を開いたまま終了したときも続きを残す
                RememberAlgorithmState();
                SaveProgress();
            }
            if (session != null && !session.IsEnded)
            {
                // 教材を開いたまま終了したときも続きを残す
                RememberLessonState();
                if (SaveStore != null) SaveProgress();
                session.End();
            }
            input?.Dispose();
            if (Touch != null) Destroy(Touch.gameObject);
        }
    }
}
