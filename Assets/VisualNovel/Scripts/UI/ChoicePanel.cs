using System;
using System.Collections;
using System.Collections.Generic;
using NightShift.Core;
using NightShift.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.UI
{
    /// <summary>Spawns one button per available choice. Click, or press 1-3.</summary>
    public class ChoicePanel : MonoBehaviour
    {
        [SerializeField] private RectTransform container;
        [SerializeField] private Button buttonPrefab;
        [SerializeField] private float fadeInTime = 0.35f;

        private readonly List<Button> spawned = new List<Button>();
        private List<DialogueChoice> current;
        private Action<DialogueChoice> onPicked;

        public bool IsOpen => current != null;

        public void Show(List<DialogueChoice> choices, Action<DialogueChoice> picked)
        {
            Hide();
            current = choices;
            onPicked = picked;
            gameObject.SetActive(true);

            for (int i = 0; i < choices.Count; i++)
            {
                var choice = choices[i];
                var button = Instantiate(buttonPrefab, container);
                button.gameObject.SetActive(true);
                var label = button.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = $"{i + 1}.  {choice.text}";
                button.onClick.AddListener(() => Pick(choice));
                spawned.Add(button);
                StartCoroutine(FadeIn(button, i * 0.12f));
            }
        }

        public void Hide()
        {
            foreach (var b in spawned) if (b != null) Destroy(b.gameObject);
            spawned.Clear();
            current = null;
            onPicked = null;
            gameObject.SetActive(false);
        }

        private void Pick(DialogueChoice choice)
        {
            var callback = onPicked;
            Hide();
            VNInput.ClearSelection();
            callback?.Invoke(choice);
        }

        private void Update()
        {
            if (current == null) return;
            if (LineEditor.BlocksInput) return;
            int key = VNInput.ChoiceKey();
            if (key >= 0 && key < current.Count) Pick(current[key]);
        }

        private IEnumerator FadeIn(Button button, float delay)
        {
            var group = button.GetComponent<CanvasGroup>();
            if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            yield return new WaitForSeconds(delay);
            for (float t = 0; t < fadeInTime && group != null; t += Time.deltaTime)
            {
                group.alpha = t / fadeInTime;
                yield return null;
            }
            if (group != null) group.alpha = 1f;
        }
    }
}
