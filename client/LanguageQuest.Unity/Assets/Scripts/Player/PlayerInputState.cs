using UnityEngine;

namespace LanguageQuest.Client.Player
{
    /// <summary>
    /// One frame of player intent, independent of the device that produced it
    /// (keyboard/mouse, gamepad, touch later, or a scripted source in tests).
    /// </summary>
    public readonly struct PlayerInputState
    {
        /// <summary>Movement: x = right, y = forward, length 0..1.</summary>
        public readonly Vector2 Move;

        /// <summary>Camera rotation for this frame in degrees: x = yaw right, y = pitch up.</summary>
        public readonly Vector2 LookDelta;

        public readonly bool Sprint;

        /// <summary>True only in the frame the interact button went down (used from Phase 4).</summary>
        public readonly bool InteractPressed;

        public PlayerInputState(Vector2 move, Vector2 lookDelta, bool sprint, bool interactPressed)
        {
            Move = move;
            LookDelta = lookDelta;
            Sprint = sprint;
            InteractPressed = interactPressed;
        }
    }

    /// <summary>
    /// Input abstraction: gameplay code (player controller, camera, interaction) reads this
    /// interface and never touches a device API directly.
    /// <see cref="Read"/> may be called by several components in the same frame and must return the same values.
    /// </summary>
    public interface IPlayerInput
    {
        PlayerInputState Read();
    }

    /// <summary>
    /// Implemented by input sources that can hand the pointer to UI: in UI mode gameplay input is muted
    /// (no movement, look or interact) and the cursor is free for clicking (e.g. while a dialogue is open).
    /// </summary>
    public interface IInputModeSwitch
    {
        bool UiMode { get; }

        void SetUiMode(bool uiMode);
    }

    /// <summary>Input source whose state is set from code: PlayMode tests, demos, cut-scenes.</summary>
    public sealed class ScriptedPlayerInput : IPlayerInput
    {
        public PlayerInputState State { get; set; }

        public PlayerInputState Read() => State;
    }
}
