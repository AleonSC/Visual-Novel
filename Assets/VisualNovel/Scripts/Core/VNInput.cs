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

        public static int ChoiceKey()
        {
            if (Kb == null) return -1;
            if (Kb.digit1Key.wasPressedThisFrame || Kb.numpad1Key.wasPressedThisFrame) return 0;
            if (Kb.digit2Key.wasPressedThisFrame || Kb.numpad2Key.wasPressedThisFrame) return 1;
            if (Kb.digit3Key.wasPressedThisFrame || Kb.numpad3Key.wasPressedThisFrame) return 2;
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

        public static int ChoiceKey()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) return 0;
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) return 2;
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
