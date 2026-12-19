using System;
using System.Collections.Generic;
using System.Globalization;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Save;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Game
{
    /// <summary>教材を選ぶ画面の1行。</summary>
    public readonly struct LessonChoice
    {
        public LessonChoice(LessonId id, string title, string summary, string record)
        {
            Id = id; Title = title; Summary = summary; Record = record;
        }
        public LessonId Id { get; }
        public string Title { get; }
        public string Summary { get; }
        /// <summary>これまでの成績（例：「練習問題 5問中4問正解」）。</summary>
        public string Record { get; }
    }

    /// <summary>
    /// メニューの画面：タイトル画面・Esc のメニュー・設定・出口の確認・部屋の教材選び。
    /// 押されたことを知らせるだけで、何をするかは Game Core が決める。
    /// ボタンには名前を付ける（テストと自動撮影は名前で押す）。
    /// </summary>
    public sealed class MenuScreens : MonoBehaviour
    {
        public const string GameTitle = "Interactive Learning World";
        public const string Subtitle = "歩いて、さわって、確かめる 3D の学習キャンパス";

        private Canvas canvas;
        private bool canQuit;
        private RectTransform title, pause, settings, confirm, room;
        private RectTransform pauseColumn, roomList;
        private Text titleInfo, roomTitle, roomLead, confirmQuestion, confirmNote, volumeText, sensitivityText;
        private Button startButton, screenButton, viewButton;
        private GameSettings editing;
        private bool webScreenNote;

        public event Action StartRequested;
        public event Action QuitRequested;
        public event Action ResumeRequested;
        public event Action CloseLessonRequested;
        public event Action ExitConfirmed;
        public event Action ExitDeclined;
        public event Action ChoosingCancelled;
        public event Action<LessonId> LessonChosen;
        /// <summary>設定が変わった（すぐ反映する）。</summary>
        public event Action<GameSettings> SettingsChanged;
        /// <summary>設定の画面を閉じた（保存する）。</summary>
        public event Action SettingsClosed;

        public bool TitleVisible => title.gameObject.activeSelf;
        public bool PauseVisible => pause.gameObject.activeSelf;
        public bool SettingsVisible => settings.gameObject.activeSelf;
        public bool ConfirmVisible => confirm.gameObject.activeSelf;
        public bool RoomVisible => room.gameObject.activeSelf;
        public string RoomTitleText => roomTitle.text;

        /// <param name="canQuit">「ゲームを終了」を出すか（Web 版では出さない：ブラウザのページは閉じられない）。</param>
        /// <param name="webScreenNote">設定の画面の項目を Web 版の言葉にするか。</param>
        public static MenuScreens Create(bool canQuit, bool webScreenNote)
        {
            var canvas = UiKit.CreateCanvas("Menus", 25);
            var m = canvas.gameObject.AddComponent<MenuScreens>();
            m.canvas = canvas;
            m.canQuit = canQuit;
            m.webScreenNote = webScreenNote;
            m.Build();
            m.HideAll();
            return m;
        }

        /// <summary>表示中のボタンを名前で探す（無ければ null）。</summary>
        public Button FindButton(string name)
        {
            foreach (var b in canvas.GetComponentsInChildren<Button>(false))
                if (b.name == name) return b;
            return null;
        }

        public void HideAll()
        {
            title.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);
            settings.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
            room.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 表示

        public void ShowTitle(bool hasProgress, string info)
        {
            HideAll();
            UiKit.SetButtonText(startButton, hasProgress ? "続きから" : "はじめる");
            titleInfo.text = info;
            title.gameObject.SetActive(true);
        }

        public void ShowPause(bool inLesson)
        {
            HideAll();
            Clear(pauseColumn);
            UiKit.Label(pauseColumn, "Heading", "メニュー", 40, UiKit.TextColor, TextAnchor.MiddleCenter);
            MenuButton(pauseColumn, "Pause_Resume", "再開", () => ResumeRequested?.Invoke());
            if (inLesson) MenuButton(pauseColumn, "Pause_CloseLesson", "教材を閉じる", () => CloseLessonRequested?.Invoke());
            MenuButton(pauseColumn, "Pause_Settings", "設定", null).onClick.AddListener(OpenSettingsFromMenu);
            if (canQuit) MenuButton(pauseColumn, "Pause_Quit", "ゲームを終了", () => QuitRequested?.Invoke());
            UiKit.Label(pauseColumn, "Hint", "Esc でも再開できます", 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            pause.gameObject.SetActive(true);
        }

        public const string ReturnToTitleQuestion = "タイトル画面に戻りますか？";

        /// <summary>出口の確認。question は聞く文、note はその下の補足。</summary>
        public void ShowConfirmExit(string question = ReturnToTitleQuestion, string note = "進捗は保存されています。")
        {
            HideAll();
            confirmQuestion.text = question;
            confirmNote.text = note;
            confirm.gameObject.SetActive(true);
        }

        public string ConfirmQuestionText => confirmQuestion.text;
        public string RoomLeadText => roomLead.text;
        /// <summary>一覧が空のときに出した文（無ければ空）。</summary>
        public string RoomEmptyText { get; private set; } = "";

        /// <param name="lead">題名の下の文（null なら「学ぶ教材を選んでください。」）。</param>
        /// <param name="emptyText">一覧が空のときに出す文（null なら「この部屋にはまだ教材がありません。」）。</param>
        public void ShowRoom(string roomName, IReadOnlyList<LessonChoice> choices, string lead = null, string emptyText = null)
        {
            HideAll();
            roomTitle.text = roomName;
            roomLead.text = lead ?? "学ぶ教材を選んでください。";
            RoomEmptyText = "";
            Clear(roomList);
            foreach (var c in choices)
            {
                var b = UiKit.Button(roomList, "Pick_" + c.Id.Value, "", () => LessonChosen?.Invoke(c.Id), 26);
                var le = b.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 150f;
                var t = b.GetComponentInChildren<Text>();
                t.resizeTextForBestFit = false;
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.offsetMin = new Vector2(24, 10);
                t.rectTransform.offsetMax = new Vector2(-24, -10);
                t.text = "<b><size=30>" + c.Title + "</size></b>\n<size=21>" + FirstSentence(c.Summary) + "</size>\n<size=20><color=#9FC6FF>" + c.Record + "</color></size>";
            }
            if (choices.Count == 0)
            {
                RoomEmptyText = emptyText ?? "この部屋にはまだ教材がありません。";
                UiKit.Label(roomList, "Empty", RoomEmptyText, 24, UiKit.WarningColor);
            }
            room.gameObject.SetActive(true);
            FitRoomButtons(); // 幅が決まってから（見えている間に）高さを合わせる
        }

        /// <summary>一覧のボタンの高さを、名前・要約・成績が収まる高さにする（監査 U1。要約が 2 行になる教材がある）。</summary>
        private void FitRoomButtons()
        {
            Canvas.ForceUpdateCanvases();
            foreach (Transform child in roomList)
            {
                var le = child.GetComponent<LayoutElement>();
                var t = child.GetComponentInChildren<Text>();
                if (le == null || t == null) continue;
                le.preferredHeight = Mathf.Max(110f, t.preferredHeight + 24f);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(roomList);
        }

        /// <summary>一覧に出す要約：最初の文だけ（全文は教材の中で読める）。</summary>
        public static string FirstSentence(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var i = s.IndexOf('。');
            return i >= 0 && i < s.Length - 1 ? s.Substring(0, i + 1) : s;
        }

        /// <summary>設定の画面を出す（タイトル画面・メニューの上に重ねる）。s を直接書き換える。</summary>
        public void ShowSettings(GameSettings s)
        {
            editing = s ?? throw new ArgumentNullException(nameof(s));
            RefreshSettings();
            settings.gameObject.SetActive(true);
            settings.SetAsLastSibling();
        }

        public void HideSettings()
        {
            if (!SettingsVisible) return;
            settings.gameObject.SetActive(false);
            SettingsClosed?.Invoke();
        }

        private void OpenSettingsFromMenu() => SettingsRequested?.Invoke();

        /// <summary>「設定」が押された（Game Core が今の設定を渡して <see cref="ShowSettings"/> を呼ぶ）。</summary>
        public event Action SettingsRequested;

        // ---------------------------------------------------------------- 組み立て

        private void Build()
        {
            var t = canvas.transform;
            var c = new Vector2(0.5f, 0.5f);

            // タイトル画面：左側の帯にタイトルとボタン（背景はキャンパスの景色）
            title = UiKit.CreateRect("TitleScreen", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var band = UiKit.CreatePanel("Band", title, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(820, 0), new Color(0.05f, 0.08f, 0.12f, 0.78f));
            var accent = UiKit.CreatePanel("Accent", band.transform, new Vector2(1, 0), Vector2.one, new Vector2(-6, 0), Vector2.zero, UiKit.AccentColor);
            accent.raycastTarget = false;
            var col = UiKit.CreateRect("Column", band.transform, Vector2.zero, Vector2.one, new Vector2(90, 120), new Vector2(-90, -170));
            UiKit.MakeColumn(col, 22f);
            UiKit.Label(col, "Title", GameTitle, 62, UiKit.TextColor);
            UiKit.Label(col, "Subtitle", Subtitle, 28, UiKit.SubTextColor);
            Spacer(col, 40f);
            startButton = MenuButton(col, "Title_Start", "はじめる", () => StartRequested?.Invoke());
            MenuButton(col, "Title_Settings", "設定", null).onClick.AddListener(OpenSettingsFromMenu);
            if (canQuit) MenuButton(col, "Title_Quit", "ゲームを終了", () => QuitRequested?.Invoke());
            Spacer(col, 30f);
            titleInfo = UiKit.Label(col, "Info", "", 22, UiKit.SubTextColor);

            // Esc のメニュー：画面を暗くして中央に
            pause = UiKit.CreateRect("PauseMenu", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.CreatePanel("Dim", pause, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            var pauseBox = UiKit.CreatePanel("Box", pause, c, c, new Vector2(-300, -300), new Vector2(300, 300), UiKit.PanelColor);
            pauseColumn = UiKit.CreateRect("Column", pauseBox.transform, Vector2.zero, Vector2.one, new Vector2(60, 40), new Vector2(-60, -40));
            UiKit.MakeColumn(pauseColumn, 18f);

            // 出口の確認
            confirm = UiKit.CreateRect("ConfirmExit", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.CreatePanel("Dim", confirm, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f));
            var confirmBox = UiKit.CreatePanel("Box", confirm, c, c, new Vector2(-380, -150), new Vector2(380, 150), UiKit.PanelColor);
            var cc = UiKit.CreateRect("Column", confirmBox.transform, Vector2.zero, Vector2.one, new Vector2(50, 36), new Vector2(-50, -36));
            UiKit.MakeColumn(cc, 20f);
            confirmQuestion = UiKit.Label(cc, "Question", ReturnToTitleQuestion, 36, UiKit.TextColor, TextAnchor.MiddleCenter);
            confirmNote = UiKit.Label(cc, "Note", "進捗は保存されています。", 22, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            var row = UiKit.Row(cc, "Buttons", 72f, 24f);
            UiKit.Button(row, "Exit_Yes", "はい", () => ExitConfirmed?.Invoke(), 30);
            UiKit.Button(row, "Exit_No", "いいえ", () => ExitDeclined?.Invoke(), 30);

            // 部屋の教材選び
            room = UiKit.CreateRect("RoomMenu", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.CreatePanel("Dim", room, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.35f));
            var roomBox = UiKit.CreatePanel("Box", room, c, c, new Vector2(-560, -380), new Vector2(560, 380), UiKit.PanelColor);
            var rc = UiKit.CreateRect("Column", roomBox.transform, Vector2.zero, Vector2.one, new Vector2(50, 40), new Vector2(-50, -40));
            UiKit.MakeColumn(rc, 16f);
            roomTitle = UiKit.Label(rc, "RoomName", "", 40, UiKit.TextColor);
            roomLead = UiKit.Label(rc, "Lead", "学ぶ教材を選んでください。", 24, UiKit.SubTextColor);
            // 教材が多い研究室でも、名前・要約・成績が切れないよう、流せる一覧にする（監査 U1）
            roomList = UiKit.ScrollColumn(rc, "List", 12f);
            var back = UiKit.Button(rc, "Pick_Cancel", "戻る [Esc]", () => ChoosingCancelled?.Invoke(), 26);
            back.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

            // 設定（ほかの画面の上に重ねる）
            settings = UiKit.CreateRect("Settings", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.CreatePanel("Dim", settings, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f));
            var sBox = UiKit.CreatePanel("Box", settings, c, c, new Vector2(-440, -330), new Vector2(440, 330), UiKit.PanelColor);
            var sc = UiKit.CreateRect("Column", sBox.transform, Vector2.zero, Vector2.one, new Vector2(50, 40), new Vector2(-50, -40));
            UiKit.MakeColumn(sc, 18f);
            UiKit.Label(sc, "Heading", "設定", 40, UiKit.TextColor, TextAnchor.MiddleCenter);
            volumeText = StepperRow(sc, "音量", "Settings_Volume", () => { editing.StepVolume(-1); Changed(); }, () => { editing.StepVolume(1); Changed(); });
            sensitivityText = StepperRow(sc, "マウスの感度", "Settings_Sensitivity", () => { editing.StepSensitivity(-1); Changed(); }, () => { editing.StepSensitivity(1); Changed(); });
            screenButton = ToggleRow(sc, webScreenNote ? "全画面（ブラウザの枠も消す）" : "画面", "Settings_Screen", () => { editing.FullScreen = !editing.FullScreen; Changed(); });
            viewButton = ToggleRow(sc, "視点", "Settings_View", () => { editing.FirstPerson = !editing.FirstPerson; Changed(); });
            Spacer(sc, 10f);
            var close = UiKit.Button(sc, "Settings_Close", "閉じる", HideSettings, 28);
            close.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
        }

        private void Changed()
        {
            RefreshSettings();
            SettingsChanged?.Invoke(editing);
        }

        private void RefreshSettings()
        {
            if (editing == null) return;
            volumeText.text = Mathf.RoundToInt(editing.Volume * 100f) + "%";
            sensitivityText.text = editing.MouseSensitivity.ToString("0.00", CultureInfo.InvariantCulture);
            UiKit.SetButtonText(screenButton, webScreenNote
                ? (editing.FullScreen ? "全画面にする（オン）" : "全画面にしない（オフ）")
                : (editing.FullScreen ? "全画面" : "ウィンドウ"));
            UiKit.SetButtonText(viewButton, editing.FirstPerson ? "一人称" : "三人称");
        }

        private static Button MenuButton(Transform parent, string name, string label, Action onClick)
        {
            var b = UiKit.Button(parent, name, label, onClick, 30);
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = 72f;
            return b;
        }

        private static void Spacer(Transform parent, float height)
        {
            var s = UiKit.CreateRect("Spacer", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            s.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        private static Text StepperRow(Transform parent, string label, string name, Action minus, Action plus)
        {
            var row = FixedRow(parent, name + "Row");
            Width(UiKit.CreateText("Label", row, label, 26, UiKit.TextColor, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), LabelWidth);
            Width(UiKit.Button(row, name + "Minus", "－", minus, 30), 110f);
            var value = UiKit.CreateText("Value", row, "", 28, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Width(value, 0f, 1f);
            Width(UiKit.Button(row, name + "Plus", "＋", plus, 30), 110f);
            return value;
        }

        private static Button ToggleRow(Transform parent, string label, string name, Action toggle)
        {
            var row = FixedRow(parent, name + "Row");
            Width(UiKit.CreateText("Label", row, label, 26, UiKit.TextColor, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), LabelWidth);
            var b = UiKit.Button(row, name, "", toggle, 26);
            Width(b, 0f, 1f);
            return b;
        }

        private const float LabelWidth = 300f;

        /// <summary>中身の幅を自分で決める行（項目の名前の幅をそろえる）。</summary>
        private static RectTransform FixedRow(Transform parent, string name)
        {
            var row = UiKit.Row(parent, name, 64f, 12f);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            return row;
        }

        private static void Width(Component c, float preferred, float flexible = 0f)
        {
            var le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = preferred;
            le.flexibleWidth = flexible;
        }

        private static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false); // 同じフレームの FindButton で見つからないように
                Destroy(child);
            }
        }
    }
}
