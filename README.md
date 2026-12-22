# After Hours — an anthology (Unity 2022 LTS+)

A main menu where you pick a story:

1. **Night Shift** — two coworkers, Maya and Dana, step outside on a night-shift break and share a cigarette.
2. **Beach Day** — their day off at sunset. Maya is already smoking; this time Dana asks for one (`Story/BeachDay.txt`, 3 endings).
3. **Clip Tree (custom)** — import your own video clips in-game and branch them into playable stories.
4. **Character Creator** — build characters out of basic shapes; they show up next to their lines in Clip Tree.

Each Clip Tree story you make also gets its own entry on the menu (it plays straight away).

This repo is a reusable VN core plus a full placeholder run of Night Shift. Every asset
(character silhouettes, backgrounds, ambient audio, smoke) is generated at runtime, so it
runs before you have any art.

## Quick start (about 2 minutes)

1. Unity Hub → **New project → 2D (Built-In Render Pipeline)**, Unity 2022.3 LTS or newer.
2. Copy `Assets/VisualNovel/` from this repo into the new project's `Assets/`.
3. **Window → TextMeshPro → Import TMP Essential Resources.**
4. **Tools → Visual Novel → Build All Scenes.**
5. Press Play (the `MainMenu` scene opens after step 4).

**Menu:** click a story or press its number · Esc quits (in a build).

**Night Shift controls:** click / Space / Enter to advance (a press while text is typing finishes the line) ·
1–3 to pick choices · F5 save · F9 load · F2 (or **Edit line**) rewrites the line on screen · F1 shows/hides the closeness readout · Esc back to the menu ·
click on an ending card to return to the menu.

Step 4 compiles the stories, builds the `MainMenu`, `NightShift`, `BeachDay`, `ClipTree` and `CharacterCreator` scenes, saves the prefabs and
puts the scenes in Build Settings (menu first). Run it again at any time to rebuild (and after updating
the scripts, so new menu entries appear). **Rebuild Night Shift Scene Only** / **Rebuild Beach Day Scene Only** leave the others alone.

## Clip Tree (custom scenario)

1. **Import folder…** opens an in-game folder browser (type/paste a path, or click through folders;
   in the Editor there's also a **System dialog…** button). It lists the video clips in the folder.
   Or click **Pick files…** to open the Windows Explorer dialog and Ctrl/Shift-click specific clips
   (Windows builds and the Editor; on macOS/Linux builds use Import folder).
   Imported clips are **copied into the game** (`persistentDataPath/ClipLibrary`, shared by all stories),
   so you can move or delete the originals. A progress screen shows while big files copy.
2. **First import:** the first clip (by file name) becomes the **start**; every other clip becomes a
   choice shown when the start clip ends.
3. **Branch further:** click any clip in the tree to select it, then either import another folder
   (its clips become choices under the selected clip) or click clips in the **Clip Pool** to add them
   one at a time. Clips can be reused anywhere.
4. **Dialogue:** type lines in the selected clip's **Dialogue** box. After the clip ends they show one
   text box at a time (click/Space to advance), then its choices appear. One box per line;
   `Name: text` shows a speaker name, anything else is narration.
5. Edit a choice's text in the sidebar. **Remove branch** deletes a clip and everything under it.
6. **Rejoining branches:** select a clip, click **Link to a clip already in the tree…**, then click the clip
   the new choice should jump to (any clip, even an earlier one for loops; Esc cancels). Links show in blue
   with "-> jumps to"; select one to rename it or change where it jumps.
7. **Stories:** the title at the top is the story's name (click to rename). **Stories…** lists all your
   stories: open, play, delete or start a new one. Each is a separate tree.
8. **Play from start** (or **Play from here**). Each clip plays; when it ends (and its dialogue is done), its branches appear as
   choices (click or press 1–9). A clip with no branches is an ending. Space/click skips a clip, Esc goes back.

The tree is drawn left-to-right from the start clip. Stories save automatically to
`persistentDataPath/ClipTrees/<id>.json`; a `clip_tree.json` from an older version becomes "My first story".
Clips that older versions linked by path (not copied) still play from where they are. Missing files show in red.

## Character Creator

Add shapes (circle, square, rounded square, triangle, dome, ring, star, heart, diamond), drag them on the
stage, and use the right panel for colour (swatches or hue/colour/light sliders), width, height, rotation,
layer order, duplicate, mirror copy (puts a copy on the other side, for eyes/ears/arms) and delete
(or press Delete). New characters start from a simple figure. Characters save automatically to
`persistentDataPath/Characters`; **Save as PNG** writes a picture there too.

**In Clip Tree:** a dialogue line `Name: text` shows the character called *Name* (case doesn't matter)
beside the dialogue box.

**Formats:** Unity's VideoPlayer plays mp4 (H.264) and webm (VP8) on Windows and macOS; mov/avi/wmv
depend on the OS. On Linux, use VP8 webm.

## Folder structure

```
Assets/VisualNovel/
├─ Scripts/
│  ├─ Anthology/  MainMenu.cs (self-building menu), SceneNav.cs
│  ├─ ClipTree/   ClipTreeGame*.cs (custom scenario, split by area), ClipTreeData.cs (stories, clip library),
│  │              FolderBrowser.cs, NativeFileDialog.cs
│  ├─ Characters/ CharacterCreator.cs, CharacterData.cs (+ store), CharacterRenderer.cs, ShapeSprites.cs
│  ├─ Core/       Affinity.cs (closeness), ClosenessCondition.cs, VNInput.cs (old + new Input System)
│  ├─ Dialogue/   DialogueLine.cs (ScriptableObject), DialogueStory.cs, StageCommand.cs, DialogueRunner.cs
│  ├─ Stage/      StageDirector.cs (scene manager), CharacterView.cs, ScreenFader.cs
│  ├─ Ambient/    AmbientAudio.cs, SmokeEffect.cs, EmberGlow.cs
│  ├─ Save/       SaveData.cs, SaveSystem.cs
│  ├─ UI/         DialogueBoxUI.cs, TypewriterText.cs, ChoicePanel.cs, HudUI.cs, RuntimeUI.cs, PointerRelay.cs
│  ├─ Util/       PlaceholderArt.cs, ProceduralAudio.cs
│  └─ Editor/     StoryScriptParser.cs, StoryCompiler.cs, DemoSceneBuilder.cs
├─ Story/         NightShift.txt (sample story), README_StoryFormat.md
│                 NightShift.asset + NightShift_Lines/ (82 pre-built DialogueLine assets)
├─ Prefabs/       → generated: ChoiceButton, Character_Maya, Character_Dana, CigaretteEmber
├─ Scenes/        → generated: MainMenu.unity, NightShift.unity, BeachDay.unity, ClipTree.unity, CharacterCreator.unity
├─ Art/           Characters/: Maya + Dana sprites, 10 expressions each, relaxed + smoking · Backgrounds/ (drop real art here)
└─ Audio/         (drop real loops/SFX here)
```

## How the systems fit

| # | System | Where | Notes |
|---|---|---|---|
| 1 | Dialogue | `DialogueLine`, `DialogueRunner`, `TypewriterText`, `DialogueBoxUI` | Each line holds a speaker, expression, text, next line and stage commands. Punctuation adds short pauses to the typing. Other characters are dimmed while someone speaks. |
| 2 | Choices | `DialogueChoice` on a line, `ChoicePanel` | Each choice has text, a closeness delta and a next line, and can require a minimum closeness. |
| 3 | Affinity | `Affinity` | One `closeness` int (0–10). It picks text variants, unlocks choices and routes to the endings. |
| 4 | Scene manager | `StageDirector` | Background swaps under a fade, character show/hide/expression, ambience, the cigarette. |
| 5 | Ambient | `AmbientAudio`, `SmokeEffect`, `EmberGlow` | Hum and traffic loops crossfade per location (traffic is muffled inside). A particle smoke trail comes off the ember. The ember drifts and flickers, flares on a drag and glides between hands. |
| 6 | Save/Load | `SaveSystem`, `DialogueRunner.Save/LoadGame` | JSON in `Application.persistentDataPath/nightshift_save_0.json`: line id, closeness and a stage snapshot. |

Flow for each line: run its commands (the text box hides during fades) → apply the speaker's
expression → type the text → wait for a click or a choice → go to the next line through
choices, then routes, then `next`. If there's no next line, the ending card shows.

## Story (sample asset)

`Story/NightShift.txt` holds the full outline in 10 nodes, with 5 choice points and 3 endings:

1. Break room, slow night → 2. "I'm stepping out" → 3. the alley → 4. Maya lights up →
5. Dana hesitates → 6. Maya offers it (take it / stand in the smoke / decline) →
7. Work → 8. Life → 9. The moment (one choice needs closeness ≥ 3) → 10. The break ends →
**One More Minute** (≥ 6) · **Same Time Tomorrow** (≥ 3) · **Back Inside** (otherwise).

To edit it, change the text and recompile (right-click → Visual Novel → Compile Story Script).
The syntax is in `Story/README_StoryFormat.md`. You can also edit any `DialogueLine` asset in
the Inspector, but a recompile overwrites lines that came from the script.

## Manual setup (if you don't use the builder)

1. **Camera:** orthographic, size 5, position z −10, solid black background.
2. **Stage Canvas:** Screen Space – Camera (that camera, plane distance 10, order 0), CanvasScaler 1920×1080.
   - `Background`: a stretched Image.
   - One `CharacterView` per character: Image + CanvasGroup, anchored bottom-centre, about 612×980,
     with child RectTransforms `HandAnchor` (≈ 205, 400) and `MouthAnchor` (≈ 45, 655).
     Set `characterId` to the id the script uses (`maya`, `dana`).
3. **Cigarette Ember** (world space, z −1): `EmberGlow`, with a child `Smoke` (ParticleSystem + `SmokeEffect`).
   Assign the smoke to the ember.
4. **Ambient Audio:** an empty object with `AmbientAudio`.
5. **UI Canvas:** Screen Space – Overlay, order 10, GraphicRaycaster, plus an EventSystem. Children, in this order:
   - Dialogue Box: Image + CanvasGroup + `DialogueBoxUI` → Name Box (Image + TMP), Body (TMP + `TypewriterText`), Continue Indicator (CanvasGroup).
   - Choice Panel: VerticalLayoutGroup + `ChoicePanel` → a button prefab (Button + child TMP).
   - HUD: `HudUI` with Save/Load buttons, a toast TMP and a closeness TMP.
   - Fader (last child, so it covers everything): black Image + CanvasGroup + `ScreenFader` → Title TMP.
6. **Visual Novel** object: `Affinity` + `StageDirector` + `DialogueRunner`. Fill in every reference, and assign the compiled `NightShift.asset` to the runner.

## Character art

`Art/Characters/{maya|dana}_{expression}.png`: detailed painted-style busts (strand hair, modelled skin, textured clothes), 612×980 at 2×, transparent background.
The `_smoke` versions (cigarette in hand) show only while that character has the cigarette: `@ember maya`, `@ember dana`, `@ember off`.
The `_lips` versions (Maya only) hang it from her mouth: `@ember maya lips`.
**Build All Scenes** imports them as sprites and assigns them automatically. For a scene you already built, use **Tools → Visual Novel → Apply Character Art**, then save the scene. Preview: `Tools/CharacterArt/preview.png`.
To tweak the art, edit `Tools/CharacterArt/make_characters.py`, then:

```bash
python3 Tools/CharacterArt/make_characters.py /tmp/svg && node Tools/CharacterArt/render.js /tmp/svg Assets/VisualNovel/Art/Characters
```

**Editing lines in-game:** press F2 (or the **Edit line** button) while a line is on screen, type your version, Save.
It replaces that line every time it plays (per story, kept in `persistentDataPath/LineEdits/`); **Back to original** undoes it.

**Backgrounds:** `Art/Backgrounds/breakroom.png` and `alley.png` (the store's staff break room and back loading dock) and `beach.png`,
assigned by **Build All Scenes**. Regenerate with `python3 Tools/BackgroundArt/make_store.py /tmp/bg` (or `make_beach.py`) and `node Tools/BackgroundArt/render_bg.js <svg> <png>`.

Beach Day uses the bikini set in `Art/Characters/Beach/` (same names and anchors) and `Art/Backgrounds/beach.png`:

```bash
python3 Tools/CharacterArt/make_characters.py /tmp/beach --beach && node Tools/CharacterArt/render.js /tmp/beach Assets/VisualNovel/Art/Characters/Beach
python3 Tools/BackgroundArt/make_beach.py /tmp/beach.svg && node Tools/BackgroundArt/render_bg.js /tmp/beach.svg Assets/VisualNovel/Art/Backgrounds/beach.png
```

## Replacing the placeholders

- **Characters:** on each `CharacterView`, set a `sprite` (and optionally a `smokingSprite`) on each expression entry
  (neutral, tired, smirk, amused, soft, shy, laugh, curious, thoughtful, surprised), then move the Hand/Mouth anchors to fit the art.
  If an expression has no sprite, the placeholder silhouette and its label are used.
- **Backgrounds:** `StageDirector → Backgrounds`: set a sprite on `breakroom` and `alley`, or add new ids.
- **Audio:** `AmbientAudio`: set the hum/traffic loops and add SFX ids. Tune the volume and muffling for each location under Profiles.
- **Smoke:** untick `Configure In Code` on `SmokeEffect` to tune the ParticleSystem by hand, or assign your own material.
  If you use URP and the smoke shows pink, assign a URP particle material.

## Adding another story to the anthology

Make the scene, add it to Build Settings, then add an entry (title, blurb, scene name) to the
**Scenarios** list on the `Main Menu` object in `MainMenu.unity`. The defaults live in `MainMenu.cs`.

## Notes

- Works with the old Input Manager, the new Input System, or both.
- Save files point at line ids. Renaming a `=== label` breaks saves made on lines in that node.
- Content: a quiet, flirty, PG-13 scene between two adults. Nothing explicit.
