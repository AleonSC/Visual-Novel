using System.Collections;
using System.Collections.Generic;
using System.IO;
using NightShift.Anthology;
using NightShift.Core;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NightShift.Characters
{
    /// <summary>
    /// Build characters out of basic shapes: add shapes, drag them around, size/rotate/recolour them,
    /// reorder layers. Characters save automatically; one whose name matches a speaker in a Clip Tree
    /// story appears next to that speaker's lines. Builds its own UI at runtime.
    /// </summary>
    public class CharacterCreator : MonoBehaviour
    {
        private static readonly Color[] Swatches =
        {
            new Color(0.99f, 0.87f, 0.77f), new Color(0.96f, 0.78f, 0.64f), new Color(0.83f, 0.6f, 0.45f), new Color(0.55f, 0.36f, 0.25f),
            new Color(0.32f, 0.2f, 0.15f), new Color(0.12f, 0.1f, 0.12f), new Color(0.96f, 0.86f, 0.5f), new Color(0.85f, 0.35f, 0.2f),
            new Color(0.9f, 0.3f, 0.38f), new Color(0.98f, 0.62f, 0.75f), new Color(0.6f, 0.4f, 0.8f), new Color(0.36f, 0.5f, 0.78f),
            new Color(0.4f, 0.78f, 0.9f), new Color(0.35f, 0.7f, 0.45f), new Color(0.6f, 0.6f, 0.62f), Color.white,
        };

        private List<CharacterData> characters = new List<CharacterData>();
        private CharacterData current;
        private int selected = -1;
        private bool dirty;
        private float dirtySince;
        private Vector2 dragOffset;
        private bool inputWasFocused;
        private float deleteArmedUntil;

        // UI
        private Canvas canvas;
        private CharacterRenderer view;
        private TMP_InputField nameInput;
        private RectTransform characterList;
        private TMP_Text inspectorTitle, toastLabel;
        private Slider widthSlider, heightSlider, rotationSlider, hueSlider, satSlider, valSlider;
        private CanvasGroup inspectorGroup;
        private Coroutine toastRoutine;

        private ShapePart Part => current != null && selected >= 0 && selected < current.parts.Count ? current.parts[selected] : null;

        private void Start()
        {
            RuntimeUI.EnsureCameraAndEventSystem();
            BuildUI();
            characters = CharacterStore.LoadAll();
            if (characters.Count == 0) characters.Add(CharacterStore.Create("Alex"));
            Open(characters[0]);
        }

        private void OnDestroy() => SaveNow();
        private void OnApplicationQuit() => SaveNow();

        // =================================================================
        // Input
        // =================================================================

        private void Update()
        {
            if (dirty && Time.unscaledTime - dirtySince > 0.5f) SaveNow();
            if (inputWasFocused) return;
            if (VNInput.BackKey)
            {
                if (selected >= 0) Select(-1);
                else
                {
                    SaveNow();
                    SceneNav.ToMenu();
                }
            }
            else if (VNInput.DeleteKey && Part != null) DeletePart();
        }

        private void LateUpdate()
        {
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            var field = sel != null ? sel.GetComponent<TMP_InputField>() : null;
            inputWasFocused = field != null && field.isFocused;
        }

        // =================================================================
        // Characters
        // =================================================================

        private void Open(CharacterData c)
        {
            SaveNow();
            current = c;
            selected = -1;
            nameInput.SetTextWithoutNotify(c.name);
            RebuildStage();
            RebuildList();
            RefreshInspector();
        }

        private void NewCharacter()
        {
            var c = CharacterStore.Create("Character " + (characters.Count + 1));
            characters.Add(c);
            Open(c);
            Toast("New character. Rename it at the top.");
        }

        private void DeleteCharacter()
        {
            if (current == null) return;
            if (Time.unscaledTime > deleteArmedUntil)
            {
                deleteArmedUntil = Time.unscaledTime + 3f;
                Toast($"Click again to delete \"{current.name}\".");
                return;
            }
            deleteArmedUntil = 0f;
            CharacterStore.Delete(current.id);
            characters.Remove(current);
            current = null;
            dirty = false;
            if (characters.Count == 0) characters.Add(CharacterStore.Create("Alex"));
            Open(characters[0]);
        }

        private void Rename(string text)
        {
            if (current == null) return;
            text = text.Trim();
            current.name = string.IsNullOrEmpty(text) ? "Unnamed" : text;
            nameInput.SetTextWithoutNotify(current.name);
            MarkDirty();
            RebuildList();
        }

        private void MarkDirty()
        {
            if (!dirty) dirtySince = Time.unscaledTime;
            dirty = true;
        }

        private void SaveNow()
        {
            if (!dirty || current == null) return;
            CharacterStore.Save(current);
            dirty = false;
        }

        // =================================================================
        // Shapes
        // =================================================================

        private void RebuildStage()
        {
            view.Show(current, true);
            for (int i = 0; i < view.Images.Count; i++) Hook(view.Images[i], i);
            ApplySelectionOutline();
        }

        private void Hook(Image img, int index)
        {
            var relay = img.gameObject.AddComponent<PointerRelay>();
            relay.Down = e =>
            {
                Select(index);
                if (TryLocal(e, out var p)) dragOffset = current.parts[index].position - p;
            };
            relay.Drag = e =>
            {
                if (selected != index || !TryLocal(e, out var p)) return;
                var half = CharacterData.StageSize * 0.5f;
                var pos = p + dragOffset;
                current.parts[index].position = new Vector2(Mathf.Clamp(pos.x, -half.x, half.x), Mathf.Clamp(pos.y, -half.y, half.y));
                CharacterRenderer.Apply(img, current.parts[index]);
                MarkDirty();
            };
        }

        /// <summary>Pointer position in stage units (origin at the stage centre).</summary>
        private bool TryLocal(PointerEventData e, out Vector2 p)
        {
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(view.Stage, e.position, e.pressEventCamera, out p);
            p -= new Vector2(0f, CharacterData.StageSize.y * 0.5f); // stage pivot is bottom-centre; parts are centre-relative
            return ok;
        }

        private void AddShape(string shape)
        {
            if (current == null) return;
            var part = new ShapePart { shape = shape, position = Vector2.zero, size = new Vector2(140f, 140f), color = Swatches[11] };
            current.parts.Add(part);
            MarkDirty();
            RebuildStage();
            Select(current.parts.Count - 1);
        }

        private void Select(int index)
        {
            selected = current != null && index >= 0 && index < current.parts.Count ? index : -1;
            ApplySelectionOutline();
            RefreshInspector();
        }

        private void ApplySelectionOutline()
        {
            for (int i = 0; i < view.Images.Count; i++)
            {
                var outline = view.Images[i].GetComponent<Outline>();
                if (i == selected)
                {
                    if (outline == null) outline = view.Images[i].gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(1f, 0.62f, 0.3f, 0.95f);
                    outline.effectDistance = new Vector2(4f, -4f);
                }
                else if (outline != null) Destroy(outline);
            }
        }

        private void DeletePart()
        {
            if (Part == null) return;
            current.parts.RemoveAt(selected);
            selected = -1;
            MarkDirty();
            RebuildStage();
            RefreshInspector();
        }

        private void DuplicatePart()
        {
            if (Part == null) return;
            var copy = Part.Clone();
            copy.position += new Vector2(30f, -30f);
            current.parts.Insert(selected + 1, copy);
            MarkDirty();
            RebuildStage();
            Select(selected + 1);
        }

        private void MoveLayer(int dir)
        {
            if (Part == null) return;
            int to = Mathf.Clamp(selected + dir, 0, current.parts.Count - 1);
            if (to == selected) return;
            var p = current.parts[selected];
            current.parts.RemoveAt(selected);
            current.parts.Insert(to, p);
            MarkDirty();
            RebuildStage();
            Select(to);
        }

        private void MirrorPart()
        {
            if (Part == null) return;
            var copy = Part.Clone();
            copy.position = new Vector2(-copy.position.x, copy.position.y);
            copy.rotation = -copy.rotation;
            current.parts.Insert(selected + 1, copy);
            MarkDirty();
            RebuildStage();
            Select(selected + 1);
            Toast("Mirrored copy added on the other side.");
        }

        private void EditPart(System.Action<ShapePart> change)
        {
            var part = Part;
            if (part == null) return;
            change(part);
            CharacterRenderer.Apply(view.Images[selected], part);
            MarkDirty();
        }

        private void SetColor(Color c)
        {
            EditPart(p => p.color = c);
            RefreshInspector();
        }

        private void SetHsv()
        {
            var c = Color.HSVToRGB(hueSlider.value, satSlider.value, valSlider.value);
            EditPart(p => p.color = c);
        }

        private void RefreshInspector()
        {
            var part = Part;
            inspectorGroup.interactable = part != null;
            inspectorGroup.alpha = part != null ? 1f : 0.4f;
            inspectorTitle.text = part != null ? $"SHAPE  -  {part.shape}" : "SHAPE  -  click one to edit it";
            if (part == null) return;
            widthSlider.SetValueWithoutNotify(part.size.x);
            heightSlider.SetValueWithoutNotify(part.size.y);
            rotationSlider.SetValueWithoutNotify(Mathf.Repeat(part.rotation + 180f, 360f) - 180f);
            Color.RGBToHSV(part.color, out float h, out float s, out float v);
            hueSlider.SetValueWithoutNotify(h);
            satSlider.SetValueWithoutNotify(s);
            valSlider.SetValueWithoutNotify(v);
        }

        // =================================================================
        // Export
        // =================================================================

        private IEnumerator ExportPng()
        {
            if (current == null) yield break;
            SaveNow();
            int keep = selected;
            Select(-1);
            yield return new WaitForEndOfFrame();

            var corners = new Vector3[4];
            ((RectTransform)view.transform).GetWorldCorners(corners); // overlay canvas: world = screen pixels
            float x0 = Mathf.Clamp(corners[0].x, 0, Screen.width), y0 = Mathf.Clamp(corners[0].y, 0, Screen.height);
            float x1 = Mathf.Clamp(corners[2].x, 0, Screen.width), y1 = Mathf.Clamp(corners[2].y, 0, Screen.height);
            int w = Mathf.RoundToInt(x1 - x0), h = Mathf.RoundToInt(y1 - y0);
            if (w > 0 && h > 0)
            {
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(x0, y0, w, h), 0, 0);
                tex.Apply();
                string safe = string.Join("_", current.name.Split(Path.GetInvalidFileNameChars()));
                string path = Path.Combine(CharacterStore.Dir, safe + ".png");
                Directory.CreateDirectory(CharacterStore.Dir);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                Toast("Saved picture: " + path, 5f);
            }
            Select(keep);
        }

        // =================================================================
        // Toast
        // =================================================================

        private void Toast(string message, float seconds = 2.6f)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message, seconds));
        }

        private IEnumerator ToastRoutine(string message, float seconds)
        {
            toastLabel.text = message;
            toastLabel.alpha = 1f;
            yield return new WaitForSeconds(seconds);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                toastLabel.alpha = 1f - t / 0.6f;
                yield return null;
            }
            toastLabel.alpha = 0f;
        }

        // =================================================================
        // UI construction
        // =================================================================

        private void RebuildList()
        {
            RuntimeUI.ClearChildren(characterList);
            foreach (var c in characters)
            {
                var ch = c;
                var b = RuntimeUI.MakeButton("Character", characterList, c.name, () => Open(ch), 22f, TextAlignmentOptions.MidlineLeft);
                RuntimeUI.Size(b, preferredHeight: 48f);
                if (c == current) b.GetComponent<Image>().color = new Color(0.58f, 0.36f, 0.18f, 1f);
            }
        }

        private void BuildUI()
        {
            canvas = RuntimeUI.MakeCanvas("Creator Canvas", 0);
            var root = canvas.transform;
            RuntimeUI.Stretch(RuntimeUI.MakeImage("Background", root, RuntimeUI.Backdrop).rectTransform);

            // ---------- top bar ----------
            var bar = RuntimeUI.MakeRect("Top Bar", root);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0f, 96f);
            RuntimeUI.HorizontalLayout(bar, 20, 14f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Menu", bar, "< Menu  (Esc)", () => { SaveNow(); SceneNav.ToMenu(); }, 24f), preferredWidth: 190f);
            var title = RuntimeUI.MakeText("Title", bar, "CHARACTER CREATOR", 36);
            title.characterSpacing = 6f;
            title.color = new Color(0.95f, 0.85f, 0.75f);
            RuntimeUI.Size(title, preferredWidth: 440f);
            var nameCaption = RuntimeUI.MakeText("Name Caption", bar, "Name", 22, TextAlignmentOptions.MidlineRight);
            nameCaption.color = RuntimeUI.Dim;
            RuntimeUI.Size(nameCaption, preferredWidth: 70f);
            nameInput = RuntimeUI.MakeInput("Name", bar, "Character name", 26f);
            nameInput.onEndEdit.AddListener(Rename);
            RuntimeUI.Size(nameInput, preferredWidth: 320f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Export", bar, "Save as PNG", () => StartCoroutine(ExportPng()), 24f), preferredWidth: 200f);
            var hint = RuntimeUI.MakeText("Hint", bar,
                "Give a character the same name as a speaker in a Clip Tree story to show them beside their lines.", 19,
                TextAlignmentOptions.MidlineRight);
            hint.color = RuntimeUI.Dim;
            RuntimeUI.Size(hint, flexibleWidth: 1f);

            // ---------- left: shapes + characters ----------
            var left = RuntimeUI.MakeImage("Left Panel", root, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(left.rectTransform, 0f, 0f, 0.22f, 1f, 24f, 24f, 12f, 104f);
            RuntimeUI.VerticalLayout(left, 20, 10f);
            Header(left.transform, "ADD A SHAPE");
            var grid = RuntimeUI.MakeRect("Shapes", left.transform);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(112f, 96f);
            gl.spacing = new Vector2(10f, 10f);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 3;
            RuntimeUI.Size(grid, preferredHeight: 3 * 96f + 2 * 10f);
            foreach (var shape in ShapeSprites.All)
            {
                string s = shape;
                var b = RuntimeUI.MakeButton("Add " + s, grid, "", () => AddShape(s));
                var icon = RuntimeUI.MakeImage("Icon", b.transform, new Color(0.95f, 0.85f, 0.75f));
                icon.sprite = ShapeSprites.Get(s);
                icon.preserveAspect = true;
                RuntimeUI.Stretch(icon.rectTransform, 26f, 20f, 26f, 20f);
            }
            var spacer = RuntimeUI.MakeRect("Spacer", left.transform);
            RuntimeUI.Size(spacer, preferredHeight: 10f);
            Header(left.transform, "CHARACTERS");
            var listScroll = RuntimeUI.MakeScroll("Characters", left.transform, out characterList, true);
            RuntimeUI.Size(listScroll, flexibleHeight: 1f);
            var row = RuntimeUI.MakeRect("Character Buttons", left.transform);
            RuntimeUI.HorizontalLayout(row, 0, 10f).childForceExpandWidth = true;
            RuntimeUI.Size(row, preferredHeight: 50f);
            RuntimeUI.MakeButton("New", row, "New", NewCharacter, 22f);
            RuntimeUI.MakeButton("Delete", row, "Delete", DeleteCharacter, 22f);

            // ---------- centre: stage ----------
            var stageFrame = RuntimeUI.MakeImage("Stage Frame", root, new Color(0.09f, 0.1f, 0.13f, 1f), true);
            RuntimeUI.Anchor(stageFrame.rectTransform, 0.22f, 0f, 0.72f, 1f, 12f, 24f, 12f, 104f);
            stageFrame.gameObject.AddComponent<PointerRelay>().Down = _ => Select(-1); // click empty space to deselect
            var floor = RuntimeUI.MakeImage("Floor", stageFrame.transform, new Color(1f, 1f, 1f, 0.06f));
            RuntimeUI.Anchor(floor.rectTransform, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f);
            floor.rectTransform.sizeDelta = new Vector2(0f, 26f);
            var viewArea = RuntimeUI.MakeRect("View Area", stageFrame.transform);
            RuntimeUI.Stretch(viewArea, 30f, 26f, 30f, 30f);
            view = CharacterRenderer.Create(viewArea);
            var stageHint = RuntimeUI.MakeText("Stage Hint", stageFrame.transform,
                "Drag shapes to move them.  Delete removes the selected shape.", 20, TextAlignmentOptions.Top);
            RuntimeUI.Anchor(stageHint.rectTransform, 0f, 1f, 1f, 1f, 0f, 0f, 0f, 14f);
            stageHint.rectTransform.sizeDelta = new Vector2(0f, 30f);
            stageHint.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            stageHint.color = new Color(1f, 1f, 1f, 0.3f);

            // ---------- right: inspector ----------
            var right = RuntimeUI.MakeImage("Inspector", root, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(right.rectTransform, 0.72f, 0f, 1f, 1f, 12f, 24f, 24f, 104f);
            RuntimeUI.VerticalLayout(right, 22, 10f);
            inspectorGroup = right.gameObject.AddComponent<CanvasGroup>();
            inspectorTitle = Header(right.transform, "SHAPE");

            var swatches = RuntimeUI.MakeRect("Swatches", right.transform);
            var sg = swatches.gameObject.AddComponent<GridLayoutGroup>();
            sg.cellSize = new Vector2(54f, 44f);
            sg.spacing = new Vector2(8f, 8f);
            sg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            sg.constraintCount = 8;
            RuntimeUI.Size(swatches, preferredHeight: 2 * 44f + 8f);
            foreach (var c in Swatches)
            {
                var col = c;
                var b = RuntimeUI.MakeButton("Swatch", swatches, "", () => SetColor(col));
                b.GetComponent<Image>().color = col;
                var colors = b.colors;
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
                colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f);
                b.colors = colors;
            }
            hueSlider = SliderRow(right.transform, "Hue", 0f, 1f, _ => SetHsv());
            satSlider = SliderRow(right.transform, "Colour", 0f, 1f, _ => SetHsv());
            valSlider = SliderRow(right.transform, "Light", 0f, 1f, _ => SetHsv());
            widthSlider = SliderRow(right.transform, "Width", 8f, 600f, v => EditPart(p => p.size.x = v));
            heightSlider = SliderRow(right.transform, "Height", 8f, 800f, v => EditPart(p => p.size.y = v));
            rotationSlider = SliderRow(right.transform, "Rotate", -180f, 180f, v => EditPart(p => p.rotation = v));

            var r1 = ButtonRow(right.transform);
            RuntimeUI.MakeButton("Forward", r1, "Bring forward", () => MoveLayer(1), 21f);
            RuntimeUI.MakeButton("Back", r1, "Send back", () => MoveLayer(-1), 21f);
            var r2 = ButtonRow(right.transform);
            RuntimeUI.MakeButton("Duplicate", r2, "Duplicate", DuplicatePart, 21f);
            RuntimeUI.MakeButton("Mirror", r2, "Mirror copy", MirrorPart, 21f);
            var r3 = ButtonRow(right.transform);
            var del = RuntimeUI.MakeButton("Delete Shape", r3, "Delete shape", DeletePart, 21f);
            del.GetComponent<Image>().color = new Color(0.4f, 0.14f, 0.14f, 0.96f);

            // ---------- toast ----------
            var overlay = RuntimeUI.MakeCanvas("Toast Canvas", 100);
            toastLabel = RuntimeUI.MakeText("Toast", overlay.transform, "", 26, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(toastLabel.rectTransform, 0.1f, 0.86f, 0.9f, 0.9f);
            toastLabel.color = new Color(1f, 0.85f, 0.7f);
            toastLabel.alpha = 0f;
        }

        private static TMP_Text Header(Transform parent, string text)
        {
            var t = RuntimeUI.MakeText("Header", parent, text, 22);
            t.color = RuntimeUI.Accent;
            t.characterSpacing = 6f;
            RuntimeUI.Size(t, preferredHeight: 30f);
            return t;
        }

        private static Slider SliderRow(Transform parent, string label, float min, float max, System.Action<float> onChange)
        {
            var s = RuntimeUI.MakeSlider(label, parent, label, min, max, onChange, 100f);
            RuntimeUI.Size(s.transform.parent.GetComponent<RectTransform>(), preferredHeight: 44f);
            return s;
        }

        private static RectTransform ButtonRow(Transform parent)
        {
            var row = RuntimeUI.MakeRect("Buttons", parent);
            RuntimeUI.HorizontalLayout(row, 0, 10f).childForceExpandWidth = true;
            RuntimeUI.Size(row, preferredHeight: 50f);
            return row;
        }
    }
}
