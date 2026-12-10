using System;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Player
{
    /// <summary>
    /// The "Player" action map, built in code so bindings are reviewable in source control and testable
    /// without a generated wrapper or an .inputactions asset.
    /// Keyboard/mouse and gamepad now; touch controls attach to the same actions in a later phase.
    /// </summary>
    public sealed class PlayerInputActions : IDisposable
    {
        public const string MapName = "Player";

        public InputActionMap Map { get; }
        public InputAction Move { get; }
        public InputAction LookPointer { get; }
        public InputAction LookStick { get; }
        public InputAction Sprint { get; }
        public InputAction Interact { get; }

        private PlayerInputActions(InputActionMap map)
        {
            Map = map;
            Move = map.FindAction("Move", throwIfNotFound: true);
            LookPointer = map.FindAction("LookPointer", throwIfNotFound: true);
            LookStick = map.FindAction("LookStick", throwIfNotFound: true);
            Sprint = map.FindAction("Sprint", throwIfNotFound: true);
            Interact = map.FindAction("Interact", throwIfNotFound: true);
        }

        public static PlayerInputActions Create()
        {
            var map = new InputActionMap(MapName);

            var move = map.AddAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            // Mouse delta (pixels per frame) and right stick (-1..1) are scaled differently, so keep them apart.
            var lookPointer = map.AddAction("LookPointer", InputActionType.Value, expectedControlType: "Vector2");
            lookPointer.AddBinding("<Mouse>/delta");

            var lookStick = map.AddAction("LookStick", InputActionType.Value, expectedControlType: "Vector2");
            lookStick.AddBinding("<Gamepad>/rightStick");

            var sprint = map.AddAction("Sprint", InputActionType.Button);
            sprint.AddBinding("<Keyboard>/leftShift");
            sprint.AddBinding("<Gamepad>/leftStickPress");

            var interact = map.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonSouth");

            return new PlayerInputActions(map);
        }

        public void Dispose()
        {
            Map.Disable();
            Map.Dispose();
        }
    }
}
