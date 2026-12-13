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
            map.Enable();
        }

        public Vector2 Move => move.ReadValue<Vector2>();
        /// <summary>視点の変化量（度）。</summary>
        public Vector2 LookDegrees => look.ReadValue<Vector2>() * MouseSensitivity;
        public bool Run => run.IsPressed();
        public bool InteractPressed => interact.WasPressedThisFrame();
        public bool ToggleViewPressed => toggleView.WasPressedThisFrame();
        public bool BackPressed => back.WasPressedThisFrame();

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }
    }
}
