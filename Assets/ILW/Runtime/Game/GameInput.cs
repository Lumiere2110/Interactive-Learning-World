using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ILW.Game
{
    /// <summary>
    /// キーボード・マウスの入力（Input System）。キャラクターやカメラはこのクラスを知らず、
    /// Game Core がここで読んだ値を渡す。キー割り当ては1か所（ここ）にまとめる。
    /// </summary>
    public sealed class GameInput : IDisposable
    {
        /// <summary>マウス 1 ピクセルあたりの視点の回転（度）。</summary>
        public float MouseSensitivity { get; set; } = 0.12f;

        private readonly InputActionMap map;
        private readonly InputAction move;
        private readonly InputAction look;
        private readonly InputAction run;
        private readonly InputAction interact;
        private readonly InputAction toggleView;
        private readonly InputAction back;
        private readonly InputAction orbitHold;
        private readonly InputAction zoom;
        private readonly InputAction jump;
        private readonly InputAction click;
        private readonly InputAction tablet;

        public GameInput()
        {
            map = new InputActionMap("ILW");
            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            look = map.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            run = map.AddAction("Run", InputActionType.Button, "<Keyboard>/leftShift");
            interact = map.AddAction("Interact", InputActionType.Button, "<Keyboard>/e");
            toggleView = map.AddAction("ToggleView", InputActionType.Button, "<Keyboard>/v");
            back = map.AddAction("Back", InputActionType.Button, "<Keyboard>/escape");
            orbitHold = map.AddAction("OrbitHold", InputActionType.Button, "<Mouse>/rightButton");
            zoom = map.AddAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y");
            jump = map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            click = map.AddAction("Click", InputActionType.Button, "<Mouse>/leftButton");
            tablet = map.AddAction("Tablet", InputActionType.Button, "<Keyboard>/g");
            map.Enable();
        }

        /// <summary>スマホのタッチの操作（無ければ null。docs/MOBILE_DESIGN.md の M1）。タッチのボタンの「押した」は、読むと消える。</summary>
        public TouchControls Touch { get; set; }

        public Vector2 Move => Touch == null ? move.ReadValue<Vector2>() : Vector2.ClampMagnitude(move.ReadValue<Vector2>() + Touch.Move, 1f);
        /// <summary>視点の変化量（度）。タッチのときは指でなぞった分だけ（指からできるマウスの動きは使わない）。</summary>
        public Vector2 LookDegrees => Touch != null ? Touch.TakeLook() : look.ReadValue<Vector2>() * MouseSensitivity;
        public bool Run => run.IsPressed() || (Touch != null && Touch.RunOn);
        public bool InteractPressed => interact.WasPressedThisFrame() | (Touch != null && Touch.TakeInteract());
        public bool ToggleViewPressed => toggleView.WasPressedThisFrame() | (Touch != null && Touch.TakeToggleView());
        public bool BackPressed => back.WasPressedThisFrame() | (Touch != null && Touch.TakeMenu());
        public bool JumpPressed => jump.WasPressedThisFrame() | (Touch != null && Touch.TakeJump());
        /// <summary>ゲームパッド（G キー・スマホの「パッド」）。</summary>
        public bool TabletPressed => tablet.WasPressedThisFrame() | (Touch != null && Touch.TakeTablet());
        /// <summary>マウスの左ボタンを押した（Web 版：画面をクリックしたらマウスを閉じ込める。タッチのときは閉じ込めないので false）。</summary>
        public bool ClickPressed => Touch == null && click.WasPressedThisFrame();
        /// <summary>右ボタンを押している間だけ、観察の視点を回す。</summary>
        public bool OrbitHeld => orbitHold.IsPressed();

        /// <summary>貼り付け（Ctrl+V・Mac は Command+V）を押している（コード実験室で日本語の貼り付けだけを受け付けるため）。</summary>
        public bool PasteHeld
        {
            get
            {
                var k = Keyboard.current;
                return k != null && (k.ctrlKey.isPressed || k.leftCommandKey.isPressed || k.rightCommandKey.isPressed) && k.vKey.isPressed;
            }
        }

        /// <summary>ホイール1目盛りで 0.5 m（目盛りの値の大きさは環境で違う（±1 か ±120）ので向きだけ使う）。</summary>
        public float ZoomAmount => Mathf.Clamp(zoom.ReadValue<float>(), -1f, 1f) * 0.5f;

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }
    }
}
