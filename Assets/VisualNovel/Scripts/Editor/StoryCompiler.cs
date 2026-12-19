using System;
using System.Collections.Generic;
using System.IO;
using NightShift.Core;
using NightShift.Dialogue;
using UnityEditor;
using UnityEngine;

namespace NightShift.EditorTools
{
    /// <summary>
    /// Turns a story script (.txt) into DialogueLine ScriptableObjects + one DialogueStory asset.
    /// Re-compiling updates assets in place (by id), so references and save files stay valid.
    /// Output: &lt;ScriptName&gt;.asset (the story) and a &lt;ScriptName&gt;_Lines/ folder next to the script.
    /// </summary>
    public static class StoryCompiler
    {
        private const string MenuPath = "Assets/Visual Novel/Compile Story Script";

        [MenuItem(MenuPath)]
        private static void CompileSelected()
        {
            foreach (var obj in Selection.objects)
                if (obj is TextAsset text) Compile(text);
        }

        [MenuItem(MenuPath, true)]
        private static bool CompileSelectedValidate() => Selection.activeObject is TextAsset;

        public static DialogueStory Compile(TextAsset script)
        {
            string scriptPath = AssetDatabase.GetAssetPath(script);
            var parsed = StoryScriptParser.Parse(script.text);
            if (!parsed.Ok)
            {
                foreach (var e in parsed.Errors) Debug.LogError($"[Story] {scriptPath} {e}", script);
                Debug.LogError($"[Story] Compile failed with {parsed.Errors.Count} error(s). Nothing was changed.");
                return null;
            }

            string dir = Path.GetDirectoryName(scriptPath)?.Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(scriptPath);
            string linesDir = $"{dir}/{name}_Lines";
            if (!AssetDatabase.IsValidFolder(linesDir)) AssetDatabase.CreateFolder(dir, name + "_Lines");

            // Pass 1: create or reuse an asset per line.
            var assets = new Dictionary<string, DialogueLine>();
            foreach (var pl in parsed.Lines)
            {
                string path = $"{linesDir}/{pl.Id}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<DialogueLine>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<DialogueLine>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                assets[pl.Id] = asset;
            }

            // Pass 2: fill in data and links.
            DialogueLine Get(string id) => id != null && assets.TryGetValue(id, out var a) ? a : null;
            foreach (var pl in parsed.Lines)
            {
                var a = assets[pl.Id];
                a.id = pl.Id;
                a.speaker = pl.Speaker;
                a.expression = pl.Expression;
                a.text = pl.Text;
                a.endingTitle = pl.EndingTitle;
                a.next = pl.IsEnd ? null : Get(pl.NextId);

                a.variants = new List<TextVariant>();
                foreach (var v in pl.Variants)
                    a.variants.Add(new TextVariant { condition = ToCondition(v.Condition), text = v.Text });

                a.choices = new List<DialogueChoice>();
                foreach (var c in pl.Choices)
                    a.choices.Add(new DialogueChoice
                    {
                        text = c.Text, closenessDelta = c.Delta, next = Get(c.TargetId), requires = ToCondition(c.Requires)
                    });

                a.routes = new List<AffinityRoute>();
                foreach (var r in pl.Routes)
                    a.routes.Add(new AffinityRoute { condition = ToCondition(r.Condition), target = Get(r.TargetId) });

                a.commands = new List<StageCommand>();
                foreach (var c in pl.Commands)
                {
                    if (!Enum.TryParse(c.Type, out StageCommandType type))
                    {
                        Debug.LogError($"[Story] line {c.SourceLine}: unsupported command type {c.Type}");
                        continue;
                    }
                    a.commands.Add(new StageCommand
                    {
                        type = type, target = c.Target, value = c.Value, position = c.Position, duration = c.Duration
                    });
                }
                EditorUtility.SetDirty(a);
            }

            // Remove line assets whose ids no longer exist in the script.
            foreach (var guid in AssetDatabase.FindAssets("t:DialogueLine", new[] { linesDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var line = AssetDatabase.LoadAssetAtPath<DialogueLine>(path);
                if (line != null && !assets.ContainsKey(line.id) && Path.GetDirectoryName(path)?.Replace('\\', '/') == linesDir)
                    AssetDatabase.DeleteAsset(path);
            }

            // The story asset.
            string storyPath = $"{dir}/{name}.asset";
            var story = AssetDatabase.LoadAssetAtPath<DialogueStory>(storyPath);
            if (story == null)
            {
                story = ScriptableObject.CreateInstance<DialogueStory>();
                AssetDatabase.CreateAsset(story, storyPath);
            }
            story.storyId = name;
            story.startLine = assets[parsed.Lines[0].Id];
            story.lines = new List<DialogueLine>();
            foreach (var pl in parsed.Lines) story.lines.Add(assets[pl.Id]);
            EditorUtility.SetDirty(story);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            // Refresh can reimport the asset and replace the object we were holding: hand back the live one,
            // otherwise a scene that references the returned object saves an empty Story field.
            story = AssetDatabase.LoadAssetAtPath<DialogueStory>(storyPath);
            Debug.Log($"[Story] Compiled {parsed.Lines.Count} lines -> {storyPath}", story);
            return story;
        }

        private static ClosenessCondition ToCondition(ParsedCondition c) =>
            c == null || string.IsNullOrEmpty(c.Op)
                ? new ClosenessCondition(Comparison.Always, 0)
                : new ClosenessCondition(ClosenessCondition.ParseOperator(c.Op), c.Value);
    }
}
