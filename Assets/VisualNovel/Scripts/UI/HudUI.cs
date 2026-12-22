using System.Collections;
using NightShift.Anthology;
using NightShift.Core;
using NightShift.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.UI
{
    /// <summary>Save/Load buttons (also F5/F9), a Menu button (also Esc), a toast message, and a closeness readout (F1 toggles).</summary>
    public class HudUI : MonoBehaviour
    {
        [SerializeField] private DialogueRunner runner;
        [SerializeField] private Affinity affinity;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button menuButton;
        [SerializeField] private TMP_Text toastLabel;
        [SerializeField] private TMP_Text closenessLabel;
        [SerializeField] private bool showCloseness = true;

        private Coroutine toast;

        private void Start()
        {
            if (saveButton) saveButton.onClick.AddListener(Save);
            if (loadButton) loadButton.onClick.AddListener(Load);
            if (menuButton) menuButton.onClick.AddListener(Menu);
            if (menuButton) menuButton.gameObject.SetActive(SceneNav.HasMenu);
            if (affinity) affinity.Changed += (_, __) => RefreshCloseness();
            if (toastLabel) toastLabel.alpha = 0f;
            RefreshCloseness();
        }

        private void Update()
        {
            if (LineEditor.BlocksInput) return; // typing in the line editor
            if (VNInput.SaveKey) Save();
            if (VNInput.LoadKey) Load();
            if (VNInput.BackKey) Menu();
            if (VNInput.DebugKey) { showCloseness = !showCloseness; RefreshCloseness(); }
        }

        private void Save()
        {
            VNInput.ClearSelection();
            Toast(runner.SaveGame() ? "Saved." : "Can't save right now.");
        }

        private void Load()
        {
            VNInput.ClearSelection();
            Toast(runner.LoadGame() ? "Loaded." : "No save found.");
        }

        private void Menu()
        {
            VNInput.ClearSelection();
            SceneNav.ToMenu();
        }

        private void RefreshCloseness()
        {
            if (closenessLabel == null) return;
            closenessLabel.gameObject.SetActive(showCloseness);
            if (affinity) closenessLabel.text = $"closeness  {affinity.Closeness}";
        }

        private void Toast(string message)
        {
            if (toastLabel == null) return;
            if (toast != null) StopCoroutine(toast);
            toast = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            toastLabel.text = message;
            toastLabel.alpha = 1f;
            yield return new WaitForSeconds(1.2f);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                toastLabel.alpha = 1f - t / 0.6f;
                yield return null;
            }
            toastLabel.alpha = 0f;
        }
    }
}
