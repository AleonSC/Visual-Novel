using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace NightShift.Core
{
    /// <summary>
    /// Thin input wrapper that works with either the legacy Input Manager
    /// or the new Input System package (whichever the project uses).
    /// </summary>
    public static class VNInput
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        private static Keyboard Kb => Keyboard.current;

        public static bool AdvanceKey => Kb != null &&
            (Kb.spaceKey.wasPressedThisFrame || Kb.enterKey.wasPressedThisFrame || Kb.numpadEnterKey.wasPressedThisFrame);
        public static bool PointerClicked => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static Vector2 PointerPosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static bool SaveKey => Kb != null && Kb.f5Key.wasPressedThisFrame;
        public static bool LoadKey => Kb != null && Kb.f9Key.wasPressedThisFrame;
        public static bool DebugKey => Kb != null && Kb.f1Key.wasPressedThisFrame;
        public static bool EditKey => Kb != null && Kb.f2Key.wasPressedThisFrame;
        public static bool BackKey => Kb != null && Kb.escapeKey.wasPressedThisFrame;
        public static bool DeleteKey => Kb != null && (Kb.deleteKey.wasPressedThisFrame || Kb.backspaceKey.wasPressedThisFrame);

        private static readonly Key[] Digits =
            { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        private static readonly Key[] Numpad =
            { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        /// <summary>0-based index of the number key (1-9) pressed this frame, or -1.</summary>
        public static int ChoiceKey()
        {
            if (Kb == null) return -1;
            for (int i = 0; i < Digits.Length; i++)
                if (Kb[Digits[i]].wasPressedThisFrame || Kb[Numpad[i]].wasPressedThisFrame) return i;
            return -1;
        }
#else
        public static bool AdvanceKey =>
            Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        public static bool PointerClicked => Input.GetMouseButtonDown(0);
        public static Vector2 PointerPosition => Input.mousePosition;
        public static bool SaveKey => Input.GetKeyDown(KeyCode.F5);
        public static bool LoadKey => Input.GetKeyDown(KeyCode.F9);
        public static bool DebugKey => Input.GetKeyDown(KeyCode.F1);
        public static bool EditKey => Input.GetKeyDown(KeyCode.F2);
        public static bool BackKey => Input.GetKeyDown(KeyCode.Escape);
        public static bool DeleteKey => Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace);

        /// <summary>0-based index of the number key (1-9) pressed this frame, or -1.</summary>
        public static int ChoiceKey()
        {
            for (int i = 0; i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) return i;
            return -1;
        }
#endif

        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        /// <summary>True if the pointer is over a button (so a click there should not advance dialogue).</summary>
        public static bool PointerOverInteractable()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = PointerPosition };
            Hits.Clear();
            es.RaycastAll(data, Hits);
            foreach (var hit in Hits)
                if (hit.gameObject.GetComponentInParent<Selectable>() != null) return true;
            return false;
        }

        /// <summary>Stops Space/Enter from re-"submitting" the last clicked button.</summary>
        public static void ClearSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
