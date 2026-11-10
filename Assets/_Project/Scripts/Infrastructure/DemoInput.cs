using UnityEngine;
using UnityEngine.InputSystem;

namespace Ascend.Infrastructure
{
    /// <summary>
    /// Reads the keyboard and the mouse for the demo's controls:
    /// - WASD / arrows: move. Shift: run. Space: jump.
    /// - Mouse: turn the camera (with the cursor locked). Esc: release the cursor. Click: lock it again.
    /// - C: view cutaway on / off (the camera moves back and cuts the dungeon open in front of Link).
    /// - E: Ascend (or noclip, depending on the mode). N: switch mode.
    /// - R: Link returns to the starting point (also to get him out of the rock after a noclip).
    /// - 1-4: gizmo layers (beam, thickness, ghost capsule, verdict). G: all at once.
    /// </summary>
    public static class DemoInput
    {
        static Keyboard CurrentKeyboard => Keyboard.current;
        static Mouse CurrentMouse => Mouse.current;

        public static Vector2 Move
        {
            get
            {
                if (CurrentKeyboard == null) return Vector2.zero;
                var move = Vector2.zero;
                if (CurrentKeyboard.wKey.isPressed || CurrentKeyboard.upArrowKey.isPressed) move.y += 1f;
                if (CurrentKeyboard.sKey.isPressed || CurrentKeyboard.downArrowKey.isPressed) move.y -= 1f;
                if (CurrentKeyboard.dKey.isPressed || CurrentKeyboard.rightArrowKey.isPressed) move.x += 1f;
                if (CurrentKeyboard.aKey.isPressed || CurrentKeyboard.leftArrowKey.isPressed) move.x -= 1f;
                // Moving diagonally isn't faster.
                return Vector2.ClampMagnitude(move, 1f);
            }
        }

        public static bool Run => CurrentKeyboard != null && CurrentKeyboard.shiftKey.isPressed;

        public static bool JumpPressed => CurrentKeyboard != null && CurrentKeyboard.spaceKey.wasPressedThisFrame;

        /// <summary>How far the mouse moved this frame, in pixels.</summary>
        public static Vector2 Look => CurrentMouse != null ? CurrentMouse.delta.ReadValue() : Vector2.zero;

        public static bool CutawayPressed => CurrentKeyboard != null && CurrentKeyboard.cKey.wasPressedThisFrame;

        public static bool AscendPressed => CurrentKeyboard != null && CurrentKeyboard.eKey.wasPressedThisFrame;

        public static bool SwitchModePressed => CurrentKeyboard != null && CurrentKeyboard.nKey.wasPressedThisFrame;

        public static bool RestartPressed => CurrentKeyboard != null && CurrentKeyboard.rKey.wasPressedThisFrame;

        /// <summary>Gizmo layer pressed this frame: 1-4, 5 = all (G), 0 = none.</summary>
        public static int LayerPressed
        {
            get
            {
                if (CurrentKeyboard == null) return 0;
                if (CurrentKeyboard.digit1Key.wasPressedThisFrame) return 1;
                if (CurrentKeyboard.digit2Key.wasPressedThisFrame) return 2;
                if (CurrentKeyboard.digit3Key.wasPressedThisFrame) return 3;
                if (CurrentKeyboard.digit4Key.wasPressedThisFrame) return 4;
                if (CurrentKeyboard.gKey.wasPressedThisFrame) return 5;
                return 0;
            }
        }

        public static bool ReleaseCursorPressed => CurrentKeyboard != null && CurrentKeyboard.escapeKey.wasPressedThisFrame;

        public static bool LockCursorPressed => CurrentMouse != null && CurrentMouse.leftButton.wasPressedThisFrame;
    }
}
