# Story script format

Write the story as plain text, then right-click the file → **Visual Novel → Compile Story Script**.
That creates one `DialogueLine` asset per line in `<Name>_Lines/` plus a `<Name>.asset` story.
Recompiling updates assets in place by id, so saves keep working as long as labels don't change.

```text
// comment
=== label_name                  start a node; the next dialogue line gets this id
MAYA (smirk): Text.             speaker (expression): text   (NARRATOR: for narration)
~ if closeness >= 4: Alt text.  variant of the previous line (first match wins)
-> label_name                   jump (otherwise lines fall through to the next one)
* (+2) Choice text -> label     choice with closeness change (max 3 per line)
* (+2) Bold choice -> label if closeness >= 3    only offered when the condition holds
if closeness >= 6 -> label      route after the previous line (checked in order)
@end Ending Title               story ends after the previous line, title card shown
```

Operators: `>= > <= < == !=`

## Stage commands

Commands run **before** the dialogue line that follows them. Durations are optional (seconds).

| Command | Does | Blocks text? |
|---|---|---|
| `@bg <id> [s]` | fade to black, swap background, fade in (`breakroom`, `alley`, `beach`) | yes |
| `@show <who> <left/center/right> [expr] [s]` | fade/slide a character in | no |
| `@hide <who> [s]` | fade a character out | no |
| `@expr <who> <expr>` | change expression (speaker lines do this automatically) | no |
| `@ambient <profile> [s]` | crossfade ambience (`silent`, `breakroom`, `alley`, `beach`) | no |
| `@ember <who/off> [hand/lips]` | give the shared cigarette to someone (she holds it out, the other reaches, it changes hands) or put it out; lighting it from nothing plays the pack and lighter; `lips` hangs it from their mouth (Maya has art for this) | yes, while it moves |
| `@light <who> [hand/lips/off]` | that character lights (or puts out) a cigarette of their own, so two people can smoke at once: slides one out of the pack, puts it in her lips, lights it with a lighter, then (for `hand`) takes it out | yes, while lighting |
| `@puff <who>` | brings the cigarette to her mouth, ember flares, lowers it, exhales smoke | yes |
| `@sfx <id>` | one-shot sound (`lighter`, `phone`) | no |
| `@wait <s>` | pause | yes |
| `@fadeout [s]` / `@fadein [s]` | manual fade to/from black | yes |
| `@closeness <+n/-n>` | change closeness without a choice | no |
