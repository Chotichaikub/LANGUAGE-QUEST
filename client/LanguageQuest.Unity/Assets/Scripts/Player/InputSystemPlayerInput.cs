using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Player
{
    /// <summary>
    /// <see cref="IPlayerInput"/> backed by the Unity Input System (keyboard/mouse + gamepad).
    /// Mouse look is used only while the cursor is locked: click the Game view to lock, Esc to release.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InputSystemPlayerInput : MonoBehaviour, IPlayerInput, IInputModeSwitch
    {
        [Tooltip("Mouse look: degrees per pixel of mouse movement.")]
        [Range(0.01f, 1f)]
        [SerializeField] private float mouseSensitivity = 0.12f;

        [Tooltip("Gamepad look: degrees per second at full right-stick deflection.")]
        [Range(10f, 360f)]
        [SerializeField] private float stickLookSpeed = 160f;

        [SerializeField] private bool invertY = false;

        [Tooltip("Lock and hide the cursor while playing (PC). Esc releases it, clicking the game locks it again.")]
        [SerializeField] private bool lockCursor = true;

        private PlayerInputActions _actions;

        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        public bool UiMode { get; private set; }

        public void SetUiMode(bool uiMode)
        {
            UiMode = uiMode;
            if (lockCursor) SetCursorLocked(!uiMode);
        }

        private void Awake() => _actions = PlayerInputActions.Create();

        private void OnEnable()
        {
            _actions?.Map.Enable();
            if (lockCursor) SetCursorLocked(true);
        }

        private void OnDisable()
        {
            _actions?.Map.Disable();
            if (lockCursor) SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            _actions?.Dispose();
            _actions = null;
        }

        private void Update()
        {
            if (!lockCursor || UiMode) return;

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
            }
            else if (!CursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }
        }

        public PlayerInputState Read()
        {
            if (_actions == null || !_actions.Map.enabled || UiMode) return default;

            Vector2 move = Vector2.ClampMagnitude(_actions.Move.ReadValue<Vector2>(), 1f);

            Vector2 look = Vector2.zero;
            if (!lockCursor || CursorLocked)
            {
                look += _actions.LookPointer.ReadValue<Vector2>() * mouseSensitivity;
            }
            look += _actions.LookStick.ReadValue<Vector2>() * (stickLookSpeed * Time.deltaTime);
            if (invertY) look.y = -look.y;

            return new PlayerInputState(
                move,
                look,
                _actions.Sprint.IsPressed(),
                _actions.Interact.WasPressedThisFrame());
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
