using System;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ILW.Game
{
    /// <summary>
    /// スマホ（タッチの画面）での操作（設計：docs/MOBILE_DESIGN.md の M1）。
    /// 左側：触った所が中心になる移動スティック。右側：なぞると視点。右下のボタン：ジャンプ・調べる・走る・視点の切り替え・メニュー。
    /// 縦向きのときは「横向きにしてください」で画面をふさぐ。ここは値を持つだけで、キャラクターやカメラは知らない（<see cref="GameInput"/> が読む）。
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        /// <summary>テスト・確認用：タッチの操作を出すかを決める（null なら端末とページのアドレスで決める）。</summary>
        public static bool? ForceTouch;
        /// <summary>テスト用：画面の大きさ（null なら本当の大きさ）。</summary>
        public static Vector2Int? ScreenOverride;

        /// <summary>タッチの操作を使うか：スマホ・タブレットのブラウザ、またはページのアドレスに touch=1（PC で確かめる用）。</summary>
        /// <summary>PC 版をタッチの画面で起動する引数（確かめる用）。</summary>
        public const string TouchArgument = "-ilw-touch";

        public static bool Detect()
        {
            if (ForceTouch.HasValue) return ForceTouch.Value;
            if (Application.isMobilePlatform) return true;
            // 確かめる用：PC 版を -ilw-touch で起動すると、タッチの画面にする（自動撮影でスマホの大きさを撮る）
            if (Array.IndexOf(Environment.GetCommandLineArgs(), TouchArgument) >= 0) return true;
            var url = Application.absoluteURL ?? "";
            return url.Contains("touch=1");
        }

        /// <summary>縦向きか（高さが幅より大きい）。</summary>
        public static bool IsPortrait(int width, int height) => height > width;

        /// <summary>画面の高さ 1 つ分なぞったときに回る角度（度）。</summary>
        public const float LookDegreesPerScreen = 140f;
        /// <summary>スティックの半径（画面の単位。基準は高さ 720）。</summary>
        public const float StickRadius = 110f;

        [Flags]
        private enum Press { None = 0, Interact = 1, Jump = 2, ToggleView = 4, Menu = 8, Tablet = 16 }

        private Canvas canvas;
        private RectTransform root, controls, stickBase, stickKnob, portrait;
        private Button interactButton, runButton;
        private Press pending;
        private Vector2 stick;
        private Vector2 lookDegrees;
        private int stickPointer = int.MinValue;
        private Vector2 stickOrigin;

        public Canvas Canvas => canvas;
        /// <summary>移動の向き（長さ 0〜1）。</summary>
        public Vector2 Move => stick;
        /// <summary>走る（ボタンで入・切）。</summary>
        public bool RunOn { get; private set; }
        /// <summary>縦向きの案内を出しているか。</summary>
        public bool PortraitShown => portrait != null && portrait.gameObject.activeSelf;
        /// <summary>歩くときの操作を出しているか。</summary>
        public bool ControlsShown => controls != null && controls.gameObject.activeSelf;

        public static TouchControls Create()
        {
            var c = UiKit.CreateCanvas("TouchControls", 40);
            var scaler = c.GetComponent<CanvasScaler>();
            // 指で押す大きさは画面の高さで決める（横向きのスマホでも、押す所が小さくなりすぎない）
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            var t = c.gameObject.AddComponent<TouchControls>();
            t.canvas = c;
            t.Build();
            return t;
        }

        private void Build()
        {
            root = (RectTransform)canvas.transform;
            controls = UiKit.CreateRect("Controls", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 右側：なぞると視点（ボタンより奥。ボタンの上ではボタンが先に受け取る）
            var look = UiKit.CreatePanel("LookArea", controls, new Vector2(0.45f, 0), Vector2.one, Vector2.zero, new Vector2(0, -90), new Color(0, 0, 0, 0));
            Bind(look.gameObject, null, (e) => AddLook(e.delta), null);

            // 左側：触った所が中心になる移動スティック
            var area = UiKit.CreatePanel("StickArea", controls, Vector2.zero, new Vector2(0.45f, 1), Vector2.zero, new Vector2(0, -90), new Color(0, 0, 0, 0));
            stickBase = UiKit.CreatePanel("StickBase", controls, Vector2.zero, Vector2.zero, new Vector2(70, 70), new Vector2(70 + 2 * StickRadius, 70 + 2 * StickRadius),
                new Color(1, 1, 1, 0.12f)).rectTransform;
            stickBase.GetComponent<Image>().raycastTarget = false;
            stickKnob = UiKit.CreatePanel("StickKnob", stickBase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-45, -45), new Vector2(45, 45),
                new Color(1, 1, 1, 0.35f)).rectTransform;
            stickKnob.GetComponent<Image>().raycastTarget = false;
            UiKit.CreateText("Label", stickBase, "移動", 22, new Color(1, 1, 1, 0.55f), TextAnchor.LowerCenter, Vector2.zero, new Vector2(1, 0), new Vector2(0, -34), new Vector2(0, -4))
                .raycastTarget = false;
            Bind(area.gameObject, StickDown, StickDrag, StickUp);

            // 右下のボタン
            Big("Touch_Jump", "ジャンプ", new Vector2(-190, 40), new Vector2(-40, 190), () => pending |= Press.Jump);
            interactButton = Big("Touch_Interact", "調べる", new Vector2(-360, 40), new Vector2(-210, 190), () => pending |= Press.Interact);
            runButton = Big("Touch_Run", "走る", new Vector2(-190, 210), new Vector2(-40, 300), () => { RunOn = !RunOn; Refresh(); });
            Big("Touch_View", "視点", new Vector2(-360, 210), new Vector2(-210, 300), () => pending |= Press.ToggleView);
            // 右上：メニュー（Esc の代わり）
            var menu = UiKit.Button(controls, "Touch_Menu", "メニュー", () => pending |= Press.Menu, 24);
            Place(menu, new Vector2(1, 1), new Vector2(-190, -80), new Vector2(-20, -16));
            // その左：ゲームパッド（G キーの代わり）
            var pad = UiKit.Button(controls, "Touch_Tablet", "パッド", () => pending |= Press.Tablet, 24);
            Place(pad, new Vector2(1, 1), new Vector2(-370, -80), new Vector2(-200, -16));

            // 縦向きの案内（いちばん手前。後ろを押せないようにふさぐ）
            var p = UiKit.CreatePanel("Portrait", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.09f, 1f));
            portrait = p.rectTransform;
            UiKit.CreateText("Text", portrait, "スマホを横向きに\nしてください\n<size=22>このゲームは\n横向きの画面で遊びます</size>", 30, UiKit.TextColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(40, 40), new Vector2(-40, -40));
            portrait.gameObject.SetActive(false);

            SetInteractAvailable(false);
            SetExploringVisible(false);
        }

        private Button Big(string name, string label, Vector2 min, Vector2 max, Action onClick)
        {
            var b = UiKit.Button(controls, name, label, onClick, 28);
            ((Image)b.targetGraphic).color = new Color(0.18f, 0.23f, 0.31f, 0.75f);
            Place(b, new Vector2(1, 0), min, max);
            return b;
        }

        private static void Place(Component c, Vector2 anchor, Vector2 min, Vector2 max)
        {
            var rt = (RectTransform)c.transform;
            var le = c.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.offsetMin = min;
            rt.offsetMax = max;
        }

        private static void Bind(GameObject go, Action<PointerEventData> down, Action<PointerEventData> drag, Action<PointerEventData> up)
        {
            var h = go.AddComponent<TouchArea>();
            h.Down = down;
            h.Drag = drag;
            h.Up = up;
        }

        private Vector2 Local(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            return local + root.rect.size * 0.5f; // 左下を 0 にする
        }

        private void StickDown(PointerEventData e)
        {
            if (stickPointer != int.MinValue) return; // 2 本目の指は使わない
            stickPointer = e.pointerId;
            stickOrigin = Local(e.position);
            PlaceStick(stickOrigin);
            StickDrag(e);
        }

        private void StickDrag(PointerEventData e)
        {
            if (e.pointerId != stickPointer) return;
            var v = (Local(e.position) - stickOrigin) / StickRadius;
            stick = Vector2.ClampMagnitude(v, 1f);
            stickKnob.anchoredPosition = stick * StickRadius;
        }

        private void StickUp(PointerEventData e)
        {
            if (e.pointerId != stickPointer) return;
            ResetStick();
        }

        private void ResetStick()
        {
            stickPointer = int.MinValue;
            stick = Vector2.zero;
            if (stickKnob != null) stickKnob.anchoredPosition = Vector2.zero;
            if (stickBase != null) PlaceStick(StickHome);
        }

        /// <summary>指を離しているときのスティックの場所（左下）。</summary>
        private static readonly Vector2 StickHome = new Vector2(70 + StickRadius, 70 + StickRadius);

        private void PlaceStick(Vector2 center)
        {
            stickBase.offsetMin = center - Vector2.one * StickRadius;
            stickBase.offsetMax = center + Vector2.one * StickRadius;
        }

        /// <summary>なぞった量（画面のピクセル）を視点の角度にして貯める。</summary>
        public void AddLook(Vector2 screenDelta)
        {
            var h = Mathf.Max(1, Screen.height); // 指の動きは本当の画面のピクセルなので、本当の高さで割る
            lookDegrees += screenDelta / h * LookDegreesPerScreen;
        }

        /// <summary>前に読んでから貯まった視点の角度（読むと 0 に戻る）。</summary>
        public Vector2 TakeLook()
        {
            var v = lookDegrees;
            lookDegrees = Vector2.zero;
            return v;
        }

        private bool Take(Press p)
        {
            var has = (pending & p) != 0;
            pending &= ~p;
            return has;
        }

        public bool TakeInteract() => Take(Press.Interact);
        public bool TakeJump() => Take(Press.Jump);
        public bool TakeToggleView() => Take(Press.ToggleView);
        public bool TakeMenu() => Take(Press.Menu);
        public bool TakeTablet() => Take(Press.Tablet);

        /// <summary>歩いている間だけ操作を出す。隠すときは押しかけの入力を捨てる。</summary>
        public void SetExploringVisible(bool visible)
        {
            controls.gameObject.SetActive(visible);
            if (visible) return;
            pending = Press.None;
            lookDegrees = Vector2.zero;
            ResetStick();
        }

        /// <summary>調べられるものが近くにあるときだけ「調べる」を明るくする（押せるかどうかが見て分かる）。</summary>
        public void SetInteractAvailable(bool available)
        {
            if (interactButton == null) return;
            interactButton.interactable = available;
            ((Image)interactButton.targetGraphic).color = available ? new Color(0.25f, 0.48f, 0.85f, 0.95f) : new Color(0.18f, 0.23f, 0.31f, 0.45f);
        }

        private void Refresh()
        {
            ((Image)runButton.targetGraphic).color = RunOn ? new Color(0.25f, 0.48f, 0.85f, 0.95f) : new Color(0.18f, 0.23f, 0.31f, 0.75f);
            UiKit.SetButtonText(runButton, RunOn ? "走る：入" : "走る");
        }

        public Button FindButton(string name)
        {
            foreach (var b in GetComponentsInChildren<Button>(true)) if (b.name == name) return b;
            return null;
        }

        private static Vector2Int ScreenSize => ScreenOverride ?? new Vector2Int(Screen.width, Screen.height);

        private void Update()
        {
            var s = ScreenSize;
            var show = IsPortrait(s.x, s.y);
            if (portrait.gameObject.activeSelf != show)
            {
                portrait.gameObject.SetActive(show);
                if (show) ResetStick();
            }
        }

        /// <summary>押す・なぞる・離すを受け取る透明な面。</summary>
        private sealed class TouchArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IBeginDragHandler
        {
            public Action<PointerEventData> Down, Drag, Up;
            public void OnPointerDown(PointerEventData e) => Down?.Invoke(e);
            public void OnBeginDrag(PointerEventData e) { }
            public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
            public void OnPointerUp(PointerEventData e) => Up?.Invoke(e);
        }
    }
}
