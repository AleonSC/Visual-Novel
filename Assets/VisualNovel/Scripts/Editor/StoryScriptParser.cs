using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

// Pure C# (no UnityEngine) so it can be unit-tested outside Unity.
namespace NightShift.EditorTools
{
    public class ParsedCondition
    {
        public string Op = "";   // "" = always
        public int Value;
    }

    public class ParsedCommand
    {
        public string Type;      // matches a StageCommandType name
        public string Target = "";
        public string Value = "";
        public string Position = "";
        public float Duration = -1f;
        public int SourceLine;
    }

    public class ParsedChoice
    {
        public string Text;
        public int Delta;
        public string TargetId;
        public ParsedCondition Requires = new ParsedCondition();
    }

    public class ParsedRoute
    {
        public ParsedCondition Condition;
        public string TargetId;
    }

    public class ParsedVariant
    {
        public ParsedCondition Condition;
        public string Text;
    }

    public class ParsedLine
    {
        public string Id;
        public string Speaker = "";
        public string Expression = "";
        public string Text = "";
        public string NextId;
        public string EndingTitle = "";
        public bool IsEnd;
        public int SourceLine;
        public List<ParsedCommand> Commands = new List<ParsedCommand>();
        public List<ParsedVariant> Variants = new List<ParsedVariant>();
        public List<ParsedChoice> Choices = new List<ParsedChoice>();
        public List<ParsedRoute> Routes = new List<ParsedRoute>();
    }

    public class ParsedStory
    {
        public List<ParsedLine> Lines = new List<ParsedLine>();
        public List<string> Errors = new List<string>();
        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Parses the plain-text story format (see Story/README_StoryFormat.md) into an intermediate model.
    /// </summary>
    public static class StoryScriptParser
    {
        private const string Op = @"(>=|<=|==|!=|>|<)";
        private static readonly Regex Label = new Regex(@"^===\s*([A-Za-z0-9_]+)\s*$");
        private static readonly Regex Dialogue = new Regex(@"^([A-Z][A-Z0-9_]*)\s*(?:\(\s*([A-Za-z0-9_]+)\s*\))?\s*:\s*(.*)$");
        private static readonly Regex Variant = new Regex(@"^~\s*if\s+closeness\s*" + Op + @"\s*(-?\d+)\s*:\s*(.+)$");
        private static readonly Regex Choice = new Regex(@"^\*\s*(?:\(\s*([+-]?\d+)\s*\))?\s*(.+?)\s*->\s*([A-Za-z0-9_]+)(?:\s+if\s+closeness\s*" + Op + @"\s*(-?\d+))?\s*$");
        private static readonly Regex Route = new Regex(@"^if\s+closeness\s*" + Op + @"\s*(-?\d+)\s*->\s*([A-Za-z0-9_]+)\s*$");
        private static readonly Regex Jump = new Regex(@"^->\s*([A-Za-z0-9_]+)\s*$");
        private static readonly Regex Command = new Regex(@"^@([a-z]+)\s*(.*)$");

        private static readonly HashSet<string> Positions = new HashSet<string> { "left", "center", "right" };
        private const string NarratorName = "NARRATOR";

        public static ParsedStory Parse(string source)
        {
            var story = new ParsedStory();
            var ids = new HashSet<string>();
            var pendingCommands = new List<ParsedCommand>();
            ParsedLine last = null;          // most recent dialogue line
            ParsedLine fallthrough = null;   // line whose "next" is still the following line
            string section = "line";
            int sectionCount = 0;
            string pendingLabel = null;

            string[] rows = source.Replace("\r\n", "\n").Split('\n');
            for (int n = 0; n < rows.Length; n++)
            {
                int lineNo = n + 1;
                string row = rows[n].Trim();
                if (row.Length == 0 || row.StartsWith("//") || row.StartsWith("#")) continue;

                void Error(string msg) => story.Errors.Add($"line {lineNo}: {msg}  >>  {row}");

                Match m;
                if ((m = Label.Match(row)).Success)
                {
                    if (pendingLabel != null) Error($"label '{pendingLabel}' has no dialogue line under it");
                    pendingLabel = m.Groups[1].Value;
                    section = pendingLabel;
                    sectionCount = 0;
                    continue;
                }

                if ((m = Command.Match(row)).Success)
                {
                    string name = m.Groups[1].Value;
                    string args = m.Groups[2].Value.Trim();
                    if (name == "end")
                    {
                        if (last == null) { Error("@end before any dialogue line"); continue; }
                        last.IsEnd = true;
                        last.EndingTitle = args;
                        last.NextId = null;
                        fallthrough = null;
                        continue;
                    }
                    var cmd = ParseCommand(name, args, lineNo, Error);
                    if (cmd != null) pendingCommands.Add(cmd);
                    continue;
                }

                if ((m = Variant.Match(row)).Success)
                {
                    if (last == null) { Error("variant before any dialogue line"); continue; }
                    last.Variants.Add(new ParsedVariant { Condition = Cond(m.Groups[1].Value, m.Groups[2].Value), Text = m.Groups[3].Value.Trim() });
                    continue;
                }

                if ((m = Choice.Match(row)).Success)
                {
                    if (last == null) { Error("choice before any dialogue line"); continue; }
                    var choice = new ParsedChoice
                    {
                        Delta = m.Groups[1].Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0,
                        Text = m.Groups[2].Value.Trim(),
                        TargetId = m.Groups[3].Value
                    };
                    if (m.Groups[4].Success) choice.Requires = Cond(m.Groups[4].Value, m.Groups[5].Value);
                    last.Choices.Add(choice);
                    if (fallthrough == last) fallthrough = null;
                    continue;
                }

                if ((m = Route.Match(row)).Success)
                {
                    if (last == null) { Error("route before any dialogue line"); continue; }
                    last.Routes.Add(new ParsedRoute { Condition = Cond(m.Groups[1].Value, m.Groups[2].Value), TargetId = m.Groups[3].Value });
                    continue;
                }

                if ((m = Jump.Match(row)).Success)
                {
                    if (last == null) { Error("jump before any dialogue line"); continue; }
                    last.NextId = m.Groups[1].Value;
                    if (fallthrough == last) fallthrough = null;
                    continue;
                }

                if ((m = Dialogue.Match(row)).Success)
                {
                    string id = pendingLabel ?? $"{section}_{++sectionCount:00}";
                    if (pendingLabel != null) { sectionCount = 1; pendingLabel = null; }
                    if (!ids.Add(id)) Error($"duplicate id '{id}'");

                    string who = m.Groups[1].Value;
                    var line = new ParsedLine
                    {
                        Id = id,
                        Speaker = who == NarratorName ? "" : who.ToLowerInvariant(),
                        Expression = m.Groups[2].Success ? m.Groups[2].Value : "",
                        Text = m.Groups[3].Value.Trim(),
                        SourceLine = lineNo,
                        Commands = new List<ParsedCommand>(pendingCommands)
                    };
                    pendingCommands.Clear();

                    if (fallthrough != null) fallthrough.NextId = id;
                    story.Lines.Add(line);
                    last = line;
                    fallthrough = line;
                    continue;
                }

                Error("could not understand this line");
            }

            if (pendingCommands.Count > 0)
                story.Errors.Add($"line {pendingCommands[0].SourceLine}: commands at the end of the file must be followed by a dialogue line");
            if (pendingLabel != null)
                story.Errors.Add($"label '{pendingLabel}' has no dialogue line under it");

            // Validate targets.
            foreach (var l in story.Lines)
            {
                void Check(string target, string what)
                {
                    if (target != null && !ids.Contains(target))
                        story.Errors.Add($"line {l.SourceLine}: {what} points to unknown label '{target}'");
                }
                Check(l.NextId, "jump");
                foreach (var c in l.Choices) Check(c.TargetId, "choice");
                foreach (var r in l.Routes) Check(r.TargetId, "route");
                if (l.Choices.Count > 0 && l.Choices.Count > 3)
                    story.Errors.Add($"line {l.SourceLine}: more than 3 choices (UI supports 1-3 hotkeys)");
            }
            return story;
        }

        private static ParsedCondition Cond(string op, string value) =>
            new ParsedCondition { Op = op, Value = int.Parse(value, CultureInfo.InvariantCulture) };

        private static ParsedCommand ParseCommand(string name, string argString, int lineNo, System.Action<string> error)
        {
            var a = argString.Length == 0 ? new string[0] : Regex.Split(argString, @"\s+");
            var cmd = new ParsedCommand { SourceLine = lineNo };

            bool Need(int count, string usage)
            {
                if (a.Length >= count) return true;
                error($"@{name} needs: {usage}");
                return false;
            }
            bool TryNum(string s, out float f) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f);
            void OptDuration(int index)
            {
                if (a.Length > index)
                {
                    if (TryNum(a[index], out float f)) cmd.Duration = f;
                    else error($"'{a[index]}' is not a number");
                }
            }

            switch (name)
            {
                case "bg":
                    if (!Need(1, "@bg <id> [seconds]")) return null;
                    cmd.Type = "Background"; cmd.Target = a[0]; OptDuration(1);
                    break;
                case "show":
                    if (!Need(2, "@show <who> <left|center|right> [expression] [seconds]")) return null;
                    cmd.Type = "ShowCharacter"; cmd.Target = a[0]; cmd.Position = a[1];
                    if (!Positions.Contains(a[1])) error($"position must be left, center or right (got '{a[1]}')");
                    for (int i = 2; i < a.Length; i++)
                    {
                        if (TryNum(a[i], out float f)) cmd.Duration = f;
                        else cmd.Value = a[i];
                    }
                    break;
                case "hide":
                    if (!Need(1, "@hide <who> [seconds]")) return null;
                    cmd.Type = "HideCharacter"; cmd.Target = a[0]; OptDuration(1);
                    break;
                case "expr":
                    if (!Need(2, "@expr <who> <expression>")) return null;
                    cmd.Type = "Expression"; cmd.Target = a[0]; cmd.Value = a[1];
                    break;
                case "ambient":
                    if (!Need(1, "@ambient <profile> [seconds]")) return null;
                    cmd.Type = "Ambient"; cmd.Target = a[0]; OptDuration(1);
                    break;
                case "ember":
                    if (!Need(1, "@ember <who|off> [hand|lips]")) return null;
                    cmd.Type = "Ember"; cmd.Target = a[0];
                    if (a.Length > 1)
                    {
                        if (a[1] != "hand" && a[1] != "lips") error($"@ember pose must be hand or lips (got '{a[1]}')");
                        cmd.Value = a[1];
                    }
                    break;
                case "light":
                    if (!Need(1, "@light <who> [hand|lips|off]")) return null;
                    cmd.Type = "Light"; cmd.Target = a[0]; cmd.Value = a.Length > 1 ? a[1] : "hand";
                    if (cmd.Value != "hand" && cmd.Value != "lips" && cmd.Value != "off")
                        error($"@light must be hand, lips or off (got '{cmd.Value}')");
                    break;
                case "puff":
                    if (!Need(1, "@puff <who>")) return null;
                    cmd.Type = "Puff"; cmd.Target = a[0];
                    break;
                case "sfx":
                    if (!Need(1, "@sfx <id>")) return null;
                    cmd.Type = "Sfx"; cmd.Target = a[0];
                    break;
                case "wait":
                    if (!Need(1, "@wait <seconds>")) return null;
                    cmd.Type = "Wait"; OptDuration(0);
                    break;
                case "fadeout":
                    cmd.Type = "FadeOut"; OptDuration(0);
                    break;
                case "fadein":
                    cmd.Type = "FadeIn"; OptDuration(0);
                    break;
                case "closeness":
                    if (!Need(1, "@closeness <+n|-n>")) return null;
                    if (!int.TryParse(a[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    { error($"'{a[0]}' is not a whole number"); return null; }
                    cmd.Type = "Closeness"; cmd.Value = a[0];
                    break;
                default:
                    error($"unknown command @{name}");
                    return null;
            }
            return cmd;
        }
    }
}
