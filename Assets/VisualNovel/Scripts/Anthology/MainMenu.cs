using System;
using System.Collections.Generic;
using NightShift.ClipTree;
using NightShift.Core;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.Anthology
{
    /// <summary>
    /// The anthology's front page: one button per scenario, then one per Clip Tree story you've made.
    /// Builds its own UI at runtime. Click an entry or press its number. Esc quits (in a build).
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
            new Scenario("Beach Day", "Their day off, at sunset. Maya's smoking; this time Dana asks for one.", "BeachDay"),
            new Scenario("Clip Tree  (custom)", "Load your own video clips and branch them into a story you play.", "ClipTree"),
            new Scenario("Character Creator", "Build characters out of basic shapes. They appear in Clip Tree dialogue.", "CharacterCreator"),
        };

        private const string ClipTreeScene = "ClipTree";
        private readonly List<System.Action> entries = new List<System.Action>();

        private void Start()
        {
            RuntimeUI.EnsureCameraAndEventSystem();
            Build();
        }

        private void Update()
        {
            int key = VNInput.ChoiceKey();
            if (key >= 0 && key < entries.Count) entries[key]();
#if !UNITY_EDITOR
            if (VNInput.BackKey) Application.Quit();
#endif
        }

        private void Launch(int index)
        {
            var s = scenarios[index];
            if (SceneNav.CanLoad(s.sceneName)) SceneNav.Load(s.sceneName);
        }

        private static void PlayStory(ClipTreeData story)
        {
            ClipTreeLaunch.TreeId = story.id;
            ClipTreeLaunch.PlayOnStart = true;
            SceneNav.Load(ClipTreeScene);
        }

        private void AddEntry(Transform list, string title, string blurb, bool available, System.Action action)
        {
            int n = entries.Count + 1;
            entries.Add(available ? action : () => { });
            string number = n <= 9 ? $"{n}.  " : "";
            var button = RuntimeUI.MakeButton("Entry " + n, list,
                $"<b>{number}{title}</b>\n<size=70%><alpha=#99>{blurb}</size>",
                () => action(), 38f, TextAlignmentOptions.MidlineLeft);
            RuntimeUI.LabelOf(button).margin = new Vector4(22f, 0f, 0f, 0f);
            button.interactable = available;
            RuntimeUI.Size(button, preferredHeight: 130f);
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

            var scroll = RuntimeUI.MakeScroll("Scenarios", canvas.transform, out var list, true);
            RuntimeUI.Anchor((RectTransform)scroll.transform, 0.27f, 0.12f, 0.73f, 0.66f);
            scroll.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 20f;
            layout.padding = new RectOffset(0, 0, 0, 0);

            for (int i = 0; i < scenarios.Count; i++)
            {
                int index = i;
                var s = scenarios[i];
                bool available = SceneNav.CanLoad(s.sceneName);
                AddEntry(list, s.title, available ? s.blurb : "Scene missing. Run Tools > Visual Novel > Build All Scenes.",
                    available, () => Launch(index));
            }

            // Every Clip Tree story with a start clip gets its own entry.
            if (SceneNav.CanLoad(ClipTreeScene))
            {
                foreach (var story in ClipTreeStore.LoadAll())
                {
                    if (story.Root == null) continue;
                    var st = story;
                    int clips = st.ClipCount;
                    AddEntry(list, st.title, $"Your Clip Tree story  -  {clips} clip{(clips == 1 ? "" : "s")}", true, () => PlayStory(st));
                }
            }

            var hint = RuntimeUI.MakeText("Hint", canvas.transform,
                Application.isEditor ? "click a story or press its number" : "click a story or press its number  -  Esc to quit",
                24, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(hint.rectTransform, 0f, 0.04f, 1f, 0.1f);
            hint.color = new Color(1f, 1f, 1f, 0.35f);
        }
    }
}
