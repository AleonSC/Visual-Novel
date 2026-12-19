using System;
using System.Collections.Generic;
using NightShift.Core;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.Anthology
{
    /// <summary>
    /// The anthology's front page: one button per scenario. Builds its own UI at runtime.
    /// Click a scenario or press its number. Esc quits (in a build).
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Serializable]
        public class Scenario
        {
            public string title;
            [TextArea] public string blurb;
            [Tooltip("Scene name as listed in Build Settings.")]
            public string sceneName;

            public Scenario() { }
            public Scenario(string title, string blurb, string sceneName)
            {
                this.title = title;
                this.blurb = blurb;
                this.sceneName = sceneName;
            }
        }

        [SerializeField] private string heading = "AFTER HOURS";
        [SerializeField] private string subheading = "an anthology  -  pick a story";
        [SerializeField] private List<Scenario> scenarios = new List<Scenario>
        {
            new Scenario("Night Shift", "Two coworkers, one cigarette break. A short visual novel.", "NightShift"),
            new Scenario("Clip Tree  (custom)", "Load your own video clips and branch them into a story you play.", "ClipTree"),
        };

        private void Start()
        {
            RuntimeUI.EnsureCameraAndEventSystem();
            Build();
        }

        private void Update()
        {
            int key = VNInput.ChoiceKey();
            if (key >= 0 && key < scenarios.Count) Launch(key);
#if !UNITY_EDITOR
            if (VNInput.BackKey) Application.Quit();
#endif
        }

        private void Launch(int index)
        {
            var s = scenarios[index];
            if (SceneNav.CanLoad(s.sceneName)) SceneNav.Load(s.sceneName);
        }

        private void Build()
        {
            var canvas = RuntimeUI.MakeCanvas("Menu Canvas", 0);
            var bg = RuntimeUI.MakeImage("Background", canvas.transform, RuntimeUI.Backdrop);
            RuntimeUI.Stretch(bg.rectTransform);

            var title = RuntimeUI.MakeText("Title", canvas.transform, heading, 92, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(title.rectTransform, 0f, 0.74f, 1f, 0.9f);
            title.color = new Color(0.95f, 0.85f, 0.75f);
            title.characterSpacing = 14f;

            var sub = RuntimeUI.MakeText("Subtitle", canvas.transform, subheading, 30, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(sub.rectTransform, 0f, 0.68f, 1f, 0.74f);
            sub.color = RuntimeUI.Dim;

            var list = RuntimeUI.MakeRect("Scenarios", canvas.transform);
            RuntimeUI.Anchor(list, 0.28f, 0.16f, 0.72f, 0.64f);
            RuntimeUI.VerticalLayout(list, 0, 22f, TextAnchor.UpperCenter);

            for (int i = 0; i < scenarios.Count; i++)
            {
                int index = i;
                var s = scenarios[i];
                bool available = SceneNav.CanLoad(s.sceneName);
                string blurb = available ? s.blurb : "Scene missing. Run Tools > Visual Novel > Build All Scenes.";
                var button = RuntimeUI.MakeButton("Scenario " + (i + 1), list,
                    $"<b>{i + 1}.  {s.title}</b>\n<size=70%><alpha=#99>{blurb}</size>",
                    () => Launch(index), 38f, TextAlignmentOptions.MidlineLeft);
                RuntimeUI.LabelOf(button).margin = new Vector4(22f, 0f, 0f, 0f);
                button.interactable = available;
                RuntimeUI.Size(button, preferredHeight: 140f);
            }

            var hint = RuntimeUI.MakeText("Hint", canvas.transform,
                Application.isEditor ? "click a story or press its number" : "click a story or press its number  -  Esc to quit",
                24, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(hint.rectTransform, 0f, 0.04f, 1f, 0.1f);
            hint.color = new Color(1f, 1f, 1f, 0.35f);
        }
    }
}
