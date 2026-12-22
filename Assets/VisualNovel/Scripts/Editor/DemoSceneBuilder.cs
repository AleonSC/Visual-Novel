using System.Collections.Generic;
using System.Linq;
using System;
using NightShift.Ambient;
using NightShift.Characters;
using NightShift.Anthology;
using NightShift.ClipTree;
using NightShift.Core;
using NightShift.Dialogue;
using NightShift.Stage;
using NightShift.UI;
using NightShift.Util;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NightShift.EditorTools
{
    /// <summary>
    /// Tools > Visual Novel > Build All Scenes
    /// Builds the anthology: the main menu, Night Shift (compiles the story, builds the whole scene:
    /// camera, canvases, characters, dialogue box, choices, HUD, fader, ember + smoke, ambient audio,
    /// wires every reference, saves prefabs) and Clip Tree, then puts them in Build Settings
    /// with the menu first. Safe to re-run.
    /// </summary>
    public static class DemoSceneBuilder
    {
        private const string Root = "Assets/VisualNovel";
        private const string ScenePath = Root + "/Scenes/NightShift.unity";
        private const string BeachScenePath = Root + "/Scenes/BeachDay.unity";
        private const string PrefabDir = Root + "/Prefabs";
        private const string MenuScenePath = Root + "/Scenes/MainMenu.unity";
        private const string ClipTreeScenePath = Root + "/Scenes/ClipTree.unity";
        private const string CreatorScenePath = Root + "/Scenes/CharacterCreator.unity";

        /// <summary>One story-driven scene: its script, scene file, character art set and background art.</summary>
        private class StoryScene
        {
            public string Title, Script, Scene;
            public string ArtFolder = "";          // under Art/Characters/, e.g. "Beach/"
            public string[] Backgrounds = new string[0]; // ids with art in Art/Backgrounds/<id>.png
            public bool SavePrefabs;
            public string StoryAsset => Script.Substring(0, Script.Length - 4) + ".asset";
        }

        private static readonly StoryScene NightShiftScene = new StoryScene
        {
            Title = "Night Shift", Script = Root + "/Story/NightShift.txt", Scene = ScenePath, SavePrefabs = true,
            Backgrounds = new[] { "breakroom", "alley" },
        };

        private static readonly StoryScene BeachScene = new StoryScene
        {
            Title = "Beach Day", Script = Root + "/Story/BeachDay.txt", Scene = BeachScenePath,
            ArtFolder = "Beach/", Backgrounds = new[] { "beach" },
        };

        /// <summary>Which Art/Characters subfolder LoadCharacterSprite reads from ("" = the Night Shift set).</summary>
        private static string artFolder = "";

        private static string[] AllScenes => new[] { MenuScenePath, ScenePath, BeachScenePath, ClipTreeScenePath, CreatorScenePath };

        [MenuItem("Tools/Visual Novel/Build All Scenes")]
        public static void BuildAll()
        {
            if (!Prechecks()) return;
            if (!BuildStoryScene(NightShiftScene)) return;
            if (!BuildStoryScene(BeachScene)) return;
            BuildSelfBuildingScene(MenuScenePath, "Main Menu", typeof(MainMenu));
            BuildSelfBuildingScene(ClipTreeScenePath, "Clip Tree", typeof(ClipTreeGame));
            BuildSelfBuildingScene(CreatorScenePath, "Character Creator", typeof(CharacterCreator));
            SetBuildScenes(AllScenes);
            EditorSceneManager.OpenScene(MenuScenePath);
            Debug.Log("[VN] Built MainMenu, NightShift, BeachDay, ClipTree and CharacterCreator. Open MainMenu and press Play.");
        }

        [MenuItem("Tools/Visual Novel/Rebuild Night Shift Scene Only")]
        public static void Build()
        {
            if (!Prechecks()) return;
            if (!BuildStoryScene(NightShiftScene)) return;
            SetBuildScenes(AllScenes);
        }

        [MenuItem("Tools/Visual Novel/Rebuild Beach Day Scene Only")]
        public static void BuildBeach()
        {
            if (!Prechecks()) return;
            if (!BuildStoryScene(BeachScene)) return;
            SetBuildScenes(AllScenes);
        }

        private static bool Prechecks()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
            {
                EditorUtility.DisplayDialog("TextMeshPro needed",
                    "Import TMP Essentials first:\nWindow > TextMeshPro > Import TMP Essential Resources\n\nThen run this again.", "OK");
                return false;
            }
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        /// <summary>A scene with a camera, an EventSystem and one component that builds its own UI at runtime.</summary>
        private static void BuildSelfBuildingScene(string path, string objectName, Type component)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            CreateEventSystem();
            new GameObject(objectName, component);
            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>Puts the given scenes first in Build Settings, in order, keeping any others after them.</summary>
        private static void SetBuildScenes(params string[] paths)
        {
            var existing = EditorBuildSettings.scenes.Where(s => !paths.Contains(s.path)).ToList();
            var ordered = paths.Where(p => AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null)
                .Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            ordered.AddRange(existing);
            EditorBuildSettings.scenes = ordered.ToArray();
        }

        private static Camera CreateCamera()
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();
            return cam;
        }

        private static void CreateEventSystem()
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        private static bool BuildStoryScene(StoryScene spec)
        {
            var script = AssetDatabase.LoadAssetAtPath<TextAsset>(spec.Script);
            var story = script != null ? StoryCompiler.Compile(script) : null;
            if (story == null)
            {
                EditorUtility.DisplayDialog("Story failed", $"Could not compile {spec.Script}. See the Console.", "OK");
                return false;
            }
            artFolder = spec.ArtFolder;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- Camera + EventSystem ----------
            var cam = CreateCamera();
            CreateEventSystem();

            // ---------- Stage (background + characters), rendered by the camera ----------
            var stage = CreateCanvas("Stage Canvas", RenderMode.ScreenSpaceCamera, 0, cam, false);
            var bg = CreateImage("Background", stage.transform, Color.black);
            Stretch(bg.rectTransform);

            var charRoot = CreateRect("Characters", stage.transform);
            Stretch(charRoot);
            var maya = CreateCharacter(charRoot, "maya", "Maya",
                new Color(0.96f, 0.68f, 0.50f), new Color(0.62f, 0.38f, 0.36f), PlaceholderArt.HairStyle.Bob);
            var dana = CreateCharacter(charRoot, "dana", "Dana",
                new Color(0.62f, 0.80f, 0.98f), new Color(0.38f, 0.48f, 0.68f), PlaceholderArt.HairStyle.Ponytail);

            // ---------- Ember + smoke (world space, drawn above the stage canvas) ----------
            var emberGo = new GameObject("Cigarette Ember");
            emberGo.transform.position = new Vector3(0f, 0f, -1f);
            var smokeGo = new GameObject("Smoke", typeof(ParticleSystem));
            smokeGo.transform.SetParent(emberGo.transform, false);
            var psMain = smokeGo.GetComponent<ParticleSystem>().main;
            psMain.playOnAwake = false;
            var smoke = smokeGo.AddComponent<SmokeEffect>();
            var ember = emberGo.AddComponent<EmberGlow>();
            Set(ember, "smoke", smoke);

            // ---------- Ambient audio ----------
            var ambient = new GameObject("Ambient Audio").AddComponent<AmbientAudio>();

            // ---------- UI overlay ----------
            var ui = CreateCanvas("UI Canvas", RenderMode.ScreenSpaceOverlay, 10, null, true);
            var dialogueBox = CreateDialogueBox(ui.transform);
            var choicePanel = CreateChoicePanel(ui.transform);
            var hudRoot = CreateRect("HUD", ui.transform);
            Stretch(hudRoot);
            var fader = CreateFader(ui.transform);

            // ---------- Brain ----------
            var vn = new GameObject("Visual Novel");
            var affinity = vn.AddComponent<Affinity>();
            var director = vn.AddComponent<StageDirector>();
            var runner = vn.AddComponent<DialogueRunner>();

            Set(director, "backgroundImage", bg);
            Set(director, "fader", fader);
            Set(director, "ambient", ambient);
            Set(director, "ember", ember);
            Set(director, "smoke", smoke);
            SetList(director, "characters", new Object[] { maya, dana });
            AddBackgrounds(director, spec.Backgrounds);

            story = AssetDatabase.LoadAssetAtPath<DialogueStory>(spec.StoryAsset); // the live asset, not a stale copy
            Set(runner, "story", story);
            if (new SerializedObject(runner).FindProperty("story").objectReferenceValue == null)
                Debug.LogError($"[VN] Could not assign {spec.StoryAsset} to the runner's Story field.");
            Set(runner, "director", director);
            Set(runner, "affinity", affinity);
            Set(runner, "dialogueBox", dialogueBox);
            Set(runner, "choicePanel", choicePanel);

            CreateHud(hudRoot, runner, affinity);

            // ---------- Prefabs + save ----------
            if (spec.SavePrefabs)
            {
                EnsureFolder(PrefabDir);
                PrefabUtility.SaveAsPrefabAssetAndConnect(maya.gameObject, $"{PrefabDir}/Character_Maya.prefab", InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAssetAndConnect(dana.gameObject, $"{PrefabDir}/Character_Dana.prefab", InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAssetAndConnect(emberGo, $"{PrefabDir}/CigaretteEmber.prefab", InteractionMode.AutomatedAction);
            }

            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, spec.Scene);
            Selection.activeGameObject = vn;
            artFolder = "";
            Debug.Log($"[VN] {spec.Title} scene built: {spec.Scene}.");
            return true;
        }

        /// <summary>Adds (or fills in) StageDirector background entries from Art/Backgrounds/&lt;id&gt;.png.</summary>
        private static void AddBackgrounds(StageDirector director, string[] ids)
        {
            if (ids.Length == 0) return;
            var so = new SerializedObject(director);
            var list = so.FindProperty("backgrounds");
            foreach (var id in ids)
            {
                string path = $"{Root}/Art/Backgrounds/{id}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = 2048;
                    importer.SaveAndReimport();
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                SerializedProperty entry = null;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id)
                        entry = list.GetArrayElementAtIndex(i);
                if (entry == null)
                {
                    list.arraySize++;
                    entry = list.GetArrayElementAtIndex(list.arraySize - 1);
                    entry.FindPropertyRelative("id").stringValue = id;
                }
                entry.FindPropertyRelative("sprite").objectReferenceValue = sprite; // null keeps the generated placeholder
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =================================================================
        // Pieces
        // =================================================================

        /// <summary>Lit end of the cigarette in the *_smoke sprites, from the bottom-centre.</summary>
        private static readonly Vector2 CigaretteTip = new Vector2(201f, 473f);

        private static CharacterView CreateCharacter(Transform parent, string id, string display,
            Color nameColor, Color body, PlaceholderArt.HairStyle hair)
        {
            var go = new GameObject("Character_" + display, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(612f, 980f);
            rt.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            var group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            // Anchors are measured from the bottom-centre; X is mirrored automatically for the right side.
            var hand = CreateRect("HandAnchor", go.transform);
            hand.anchorMin = hand.anchorMax = new Vector2(0.5f, 0f);
            hand.sizeDelta = new Vector2(10f, 10f);
            hand.anchoredPosition = CigaretteTip;
            var mouth = CreateRect("MouthAnchor", go.transform);
            mouth.anchorMin = mouth.anchorMax = new Vector2(0.5f, 0f);
            mouth.sizeDelta = new Vector2(10f, 10f);
            mouth.anchoredPosition = new Vector2(10f, 614f);

            var label = CreateText("PlaceholderLabel", go.transform, display, 34, TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            label.rectTransform.sizeDelta = new Vector2(420f, 120f);
            label.rectTransform.anchoredPosition = new Vector2(0f, 230f);
            label.color = new Color(1f, 1f, 1f, 0.55f);

            var view = go.AddComponent<CharacterView>();
            view.characterId = id;
            view.displayName = display;
            view.nameColor = nameColor;
            view.handAnchor = hand;
            view.mouthAnchor = mouth;
            Set(view, "image", img);
            Set(view, "group", group);
            Set(view, "baseColor", body);
            Set(view, "placeholderHair", hair);
            Set(view, "placeholderLabel", label);

            // Expressions: use Art/Characters/<id>_<expression>.png when present,
            // otherwise the placeholder silhouette with a slight tint so changes are visible.
            var so = new SerializedObject(view);
            var list = so.FindProperty("expressions");
            var tints = new (string name, Color tint)[]
            {
                ("neutral", Color.white), ("tired", new Color(0.85f, 0.86f, 0.92f)), ("smirk", new Color(1.05f, 1f, 0.95f)),
                ("amused", new Color(1.08f, 1.02f, 0.95f)), ("soft", new Color(1.12f, 1.02f, 1.02f)), ("shy", new Color(1.15f, 0.95f, 0.95f)),
                ("laugh", new Color(1.12f, 1.08f, 0.95f)), ("curious", new Color(1.02f, 1.05f, 1.1f)), ("thoughtful", new Color(0.92f, 0.94f, 1f)),
                ("surprised", new Color(1.15f, 1.15f, 1.15f)),
            };
            list.arraySize = tints.Length;
            for (int i = 0; i < tints.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = tints[i].name;
                var sprite = LoadCharacterSprite(id, tints[i].name);
                e.FindPropertyRelative("sprite").objectReferenceValue = sprite;
                e.FindPropertyRelative("smokingSprite").objectReferenceValue = LoadCharacterSprite(id, tints[i].name + "_smoke");
                e.FindPropertyRelative("lipsSprite").objectReferenceValue = LoadCharacterSprite(id, tints[i].name + "_lips");
                e.FindPropertyRelative("tint").colorValue = sprite != null ? Color.white : tints[i].tint;
                if (sprite != null) so.FindProperty("baseColor").colorValue = Color.white; // real art: no body tint
            }
            AssignActionSprites(so, id);
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        /// <summary>
        /// Tools > Visual Novel > Apply Character Art
        /// Updates every CharacterView in the open scene with the sprites in Art/Characters,
        /// without rebuilding the scene.
        /// </summary>
        /// <summary>
        /// The smoking action frames ({id}_act_{name}_{n}.png) and where the cigarette's lit end is in each
        /// (Art/Characters/action_tips.txt, written by make_characters.py).
        /// </summary>
        private static void AssignActionSprites(SerializedObject so, string id)
        {
            string tipsPath = $"{Root}/Art/Characters/action_tips.txt";
            if (!System.IO.File.Exists(tipsPath)) return;
            var list = so.FindProperty("actions");
            list.arraySize = 0;
            foreach (var row in System.IO.File.ReadAllLines(tipsPath))
            {
                var parts = row.Trim().Split(' ');
                if (parts.Length < 2) continue;
                var frames = new List<Sprite>();
                var tips = new List<Vector2>();
                for (int k = 1; k < parts.Length; k++)
                {
                    var sprite = LoadCharacterSprite(id, $"act_{parts[0]}_{k}");
                    if (sprite == null) break;
                    frames.Add(sprite);
                    var xy = parts[k].Split(',');
                    tips.Add(xy.Length == 2
                        ? new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture))
                        : Vector2.zero);
                }
                if (frames.Count == 0) continue;
                list.arraySize++;
                var e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("name").stringValue = parts[0];
                var fp = e.FindPropertyRelative("frames");
                var tp = e.FindPropertyRelative("tips");
                fp.arraySize = tp.arraySize = frames.Count;
                for (int k = 0; k < frames.Count; k++)
                {
                    fp.GetArrayElementAtIndex(k).objectReferenceValue = frames[k];
                    tp.GetArrayElementAtIndex(k).vector2Value = tips[k];
                }
            }
        }

        [MenuItem("Tools/Visual Novel/Apply Character Art")]
        public static void ApplyCharacterArt()
        {
            var views = Object.FindObjectsOfType<CharacterView>(true);
            if (views.Length == 0)
            {
                EditorUtility.DisplayDialog("No characters", "Open the Night Shift scene first (or run Build All Scenes).", "OK");
                return;
            }

            // The Beach Day scene uses its own art set.
            artFolder = views[0].gameObject.scene.path == BeachScenePath ? BeachScene.ArtFolder : "";
            int assigned = 0;
            foreach (var view in views)
            {
                var so = new SerializedObject(view);
                var list = so.FindProperty("expressions");
                bool any = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    var e = list.GetArrayElementAtIndex(i);
                    string expression = e.FindPropertyRelative("name").stringValue;
                    var smoking = LoadCharacterSprite(view.characterId, expression + "_smoke");
                    if (smoking != null) e.FindPropertyRelative("smokingSprite").objectReferenceValue = smoking;
                    var lips = LoadCharacterSprite(view.characterId, expression + "_lips");
                    if (lips != null) e.FindPropertyRelative("lipsSprite").objectReferenceValue = lips;
                    var sprite = LoadCharacterSprite(view.characterId, expression);
                    if (sprite == null) continue;
                    e.FindPropertyRelative("sprite").objectReferenceValue = sprite;
                    e.FindPropertyRelative("tint").colorValue = Color.white;
                    any = true;
                    assigned++;
                }
                AssignActionSprites(so, view.characterId);
                if (any)
                {
                    so.FindProperty("baseColor").colorValue = Color.white;
                    if (view.handAnchor)
                    {
                        view.handAnchor.anchoredPosition = CigaretteTip;
                        EditorUtility.SetDirty(view.handAnchor);
                    }
                    if (view.mouthAnchor)
                    {
                        view.mouthAnchor.anchoredPosition = new Vector2(10f, 614f);
                        EditorUtility.SetDirty(view.mouthAnchor);
                    }
                }
                so.ApplyModifiedProperties();
                if (PrefabUtility.IsPartOfPrefabInstance(view))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(view);
            }

            EditorSceneManager.MarkSceneDirty(views[0].gameObject.scene);
            if (assigned == 0)
                EditorUtility.DisplayDialog("No sprites found",
                    $"Expected files like {Root}/Art/Characters/maya_neutral.png. Make sure the Art/Characters folder is in this project.", "OK");
            else
                Debug.Log($"[VN] Assigned {assigned} character sprites. Save the scene (Ctrl/Cmd+S) to keep them.");
        }

        /// <summary>Loads Art/Characters/{id}_{expression}.png, making sure it is imported as a Sprite.</summary>
        private static Sprite LoadCharacterSprite(string id, string expression)
        {
            string path = $"{Root}/Art/Characters/{artFolder}{id}_{expression}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return null;
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static DialogueBoxUI CreateDialogueBox(Transform parent)
        {
            var box = CreateImage("Dialogue Box", parent, new Color(0.03f, 0.035f, 0.05f, 0.86f));
            var rt = box.rectTransform;
            rt.anchorMin = new Vector2(0.08f, 0.03f);
            rt.anchorMax = new Vector2(0.92f, 0.29f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var group = box.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var nameBox = CreateImage("Name Box", box.transform, new Color(0.09f, 0.09f, 0.12f, 0.96f));
            var nrt = nameBox.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 1f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.sizeDelta = new Vector2(280f, 62f);
            nrt.anchoredPosition = new Vector2(40f, 0f);
            var nameText = CreateText("Name", nameBox.transform, "Maya", 34, TextAlignmentOptions.MidlineLeft);
            Stretch(nameText.rectTransform, new Vector2(24f, 0f), new Vector2(-12f, 0f));
            nameText.fontStyle = FontStyles.Bold;

            var body = CreateText("Body", box.transform, "", 38, TextAlignmentOptions.TopLeft);
            Stretch(body.rectTransform, new Vector2(60f, 36f), new Vector2(-70f, -52f));
            body.lineSpacing = 12f;
            var typewriter = body.gameObject.AddComponent<TypewriterText>();

            var indicator = CreateImage("Continue Indicator", box.transform, new Color(1f, 0.62f, 0.3f));
            var irt = indicator.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(1f, 0f);
            irt.sizeDelta = new Vector2(16f, 16f);
            irt.anchoredPosition = new Vector2(-40f, 34f);
            irt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var indicatorGroup = indicator.gameObject.AddComponent<CanvasGroup>();
            indicatorGroup.alpha = 0f;

            var ui = box.gameObject.AddComponent<DialogueBoxUI>();
            Set(ui, "group", group);
            Set(ui, "nameBox", nameBox.gameObject);
            Set(ui, "nameLabel", nameText);
            Set(ui, "bodyLabel", body);
            Set(ui, "typewriter", typewriter);
            Set(ui, "continueIndicator", indicatorGroup);
            return ui;
        }

        private static ChoicePanel CreateChoicePanel(Transform parent)
        {
            var root = CreateRect("Choice Panel", parent);
            root.anchorMin = new Vector2(0.24f, 0.34f);
            root.anchorMax = new Vector2(0.76f, 0.82f);
            root.offsetMin = root.offsetMax = Vector2.zero;
            var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // Button prefab
            var go = new GameObject("ChoiceButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(CanvasGroup));
            go.GetComponent<Image>().color = new Color(0.14f, 0.15f, 0.2f, 0.94f);
            go.GetComponent<LayoutElement>().preferredHeight = 84f;
            var button = go.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.62f, 0.62f, 0.66f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(0.62f, 0.62f, 0.66f);
            colors.pressedColor = new Color(0.85f, 0.7f, 0.55f);
            colors.fadeDuration = 0.15f;
            button.colors = colors;
            var label = CreateText("Label", go.transform, "1.  Choice", 34, TextAlignmentOptions.MidlineLeft);
            Stretch(label.rectTransform, new Vector2(32f, 0f), new Vector2(-32f, 0f));

            EnsureFolder(PrefabDir);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/ChoiceButton.prefab");
            Object.DestroyImmediate(go);

            var panel = root.gameObject.AddComponent<ChoicePanel>();
            Set(panel, "container", root);
            Set(panel, "buttonPrefab", prefab.GetComponent<Button>());
            return panel;
        }

        private static ScreenFader CreateFader(Transform parent)
        {
            var img = CreateImage("Fader", parent, Color.black);
            Stretch(img.rectTransform);
            img.raycastTarget = false;
            var group = img.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.blocksRaycasts = false;
            group.interactable = false;

            var title = CreateText("Title", img.transform, "", 64, TextAlignmentOptions.Center);
            Stretch(title.rectTransform);
            title.color = new Color(0.95f, 0.85f, 0.75f);
            title.characterSpacing = 8f;

            var fader = img.gameObject.AddComponent<ScreenFader>();
            Set(fader, "titleLabel", title);
            return fader;
        }

        private static void CreateHud(RectTransform root, DialogueRunner runner, Affinity affinity)
        {
            var save = CreateSmallButton("Save Button", root, "Save  F5", new Vector2(-250f, -40f));
            var load = CreateSmallButton("Load Button", root, "Load  F9", new Vector2(-90f, -40f));
            var menu = CreateSmallButton("Menu Button", root, "Menu  Esc", new Vector2(-410f, -40f));

            var toast = CreateText("Toast", root, "", 28, TextAlignmentOptions.MidlineRight);
            toast.rectTransform.anchorMin = toast.rectTransform.anchorMax = new Vector2(1f, 1f);
            toast.rectTransform.pivot = new Vector2(1f, 1f);
            toast.rectTransform.sizeDelta = new Vector2(400f, 50f);
            toast.rectTransform.anchoredPosition = new Vector2(-30f, -80f);

            var close = CreateText("Closeness (F1)", root, "closeness 0", 24, TextAlignmentOptions.MidlineLeft);
            close.rectTransform.anchorMin = close.rectTransform.anchorMax = new Vector2(0f, 1f);
            close.rectTransform.pivot = new Vector2(0f, 1f);
            close.rectTransform.sizeDelta = new Vector2(400f, 40f);
            close.rectTransform.anchoredPosition = new Vector2(30f, -24f);
            close.color = new Color(1f, 1f, 1f, 0.45f);

            var hud = root.gameObject.AddComponent<HudUI>();
            Set(hud, "runner", runner);
            Set(hud, "affinity", affinity);
            Set(hud, "saveButton", save);
            Set(hud, "loadButton", load);
            Set(hud, "menuButton", menu);
            Set(hud, "toastLabel", toast);
            Set(hud, "closenessLabel", close);
        }

        private static Button CreateSmallButton(string name, Transform parent, string text, Vector2 pos)
        {
            var img = CreateImage(name, parent, new Color(0.1f, 0.1f, 0.13f, 0.75f));
            img.raycastTarget = true;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(140f, 46f);
            rt.anchoredPosition = pos;
            var button = img.gameObject.AddComponent<Button>();
            var label = CreateText("Label", img.transform, text, 22, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            return button;
        }

        // =================================================================
        // Helpers
        // =================================================================

        private static Canvas CreateCanvas(string name, RenderMode mode, int order, Camera cam, bool raycaster)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = mode;
            canvas.sortingOrder = order;
            if (cam != null)
            {
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
            }
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            if (raycaster) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt) => Stretch(rt, Vector2.zero, Vector2.zero);

        private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        /// <summary>Assigns a (possibly private) [SerializeField] through the serialization system.</summary>
        private static void Set(Object target, string property, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null) { Debug.LogError($"[VN] {target.GetType().Name} has no serialized field '{property}'"); return; }
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case string s: p.stringValue = s; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case Color c: p.colorValue = c; break;
                case System.Enum e: p.enumValueIndex = System.Convert.ToInt32(e); break;
                case int i: p.intValue = i; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetList(Object target, string property, IList<Object> items)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            p.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
