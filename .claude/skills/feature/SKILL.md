---
name: feature
description: Use when adding or reworking a gameplay or UI feature in DemonEye (new mechanic, pickup, panel, progression, enemy behaviour), anything beyond a small edit. Agrees the shape with the user before code is written.
---

# Adding a feature to DemonEye

Follow the rules in CLAUDE.md. This is the order of work.

1. **Find the closest existing feature** and read it. Soul drops mirror item drops and pickups; a new per-raid counter mirrors `InteractionData`; a new popup mirrors `MessagePopup`. New code copies that shape.
2. **List what you will reuse.** Check the CLAUDE.md helper list and grep the owner files. If an existing function almost fits, plan to extend it.
3. **Post the shape and wait for the user's OK.** A short list, nothing written yet:
   - each new function or field, and the file it goes in (from the CLAUDE.md ownership table)
   - the struct each piece of state lives in, and where that struct is embedded
   - the helpers it reuses
   - the open design questions
   - any new `Game.X.cs` file, asked as a question with the existing-file alternative
4. **Build one piece at a time**: data, then hooks, then UI. Run `unity recompile` in the repo folder after each piece.
5. **Self-review before reporting**:
   - no new `Game.X.cs` the user didn't approve
   - no new loose `static` fields and no `static readonly`
   - no logic copied from somewhere it already exists
   - every function sits in the file that owns it
   - the diff is about the size the shape suggested; if it grew, say why
6. **Report**: a `git diff` block per changed file (run in the repo folder), then the Unity setup the user has to do (prefabs, UI refs, assets to fill in).

If the user changes the design partway, stop and re-post the shape for the changed part before continuing.
