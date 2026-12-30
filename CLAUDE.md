# DemonEye

Unity 6 game. This folder is both the Unity project and the git repository; code lives in `Assets/Scripts`.

## Architecture
Everything is `static partial class Game`, split into `Game.*.cs` files by feature. Each file owns its feature:

| File | Owns |
|---|---|
| Game.cs | Static data refs, top-level update loop, game state Enter/Exit/Update, InitRaid/DeinitRaid, raid enter/exit sequences |
| Game.Player.cs | `PlayerState`, movement, teleport/slide, shooting, healing, player damage, stats, souls and kill rewards, skill XP |
| Game.Enemies.cs | Enemies, attacks, bosses, waves, enemy death |
| Game.DemonEye.cs | Eye instances, upgrades and augments on an eye |
| Game.UI.cs | Menus, raid HUD, popups, notifications, currency, raid end animations |
| Game.Hideout.cs | Trader, eye forge, quests panel, skills panel |
| Game.Interactions.cs | Interact checks, pickups (items, souls), looting, altar |
| Game.Inventories.cs | `ItemInstance`, inventories, drag and drop, equipment changes, weight |
| Game.DamageHandling.cs | Damaging enemies, crit and damage math |
| Game.Projectiles.cs | Projectiles |
| Game.Pause.cs | `FreezeRaid` / `ResumeRaid`, pause menu |
| Game.DropPools.cs | Drop pools and item rolls |
| Game.Entities.cs | `Entity`, pools, spawn/destroy, effects, `Delay` |
| Game.Serialization.cs | Save/load |
| Game.Initialization.cs | Init, entity pools, button listeners |
| Game.Utility.cs | RNG, vectors, `Display*` formatters, state shortcuts (`InRaid`, `InHideout`) |

Other `Game.*.cs` files (Audio, Camera, Cutscenes, Maps, Quests, Tutorial, Settings, ...) are named for what they own.

## Placement
- Add code to the file that owns the feature, next to the code it extends.
- Never create a new `Game.X.cs` partial file without asking first. Say what would go in it and which existing file is the alternative.
- UI MonoBehaviours (like `MessagePopup.cs`) hold refs plus the state they display. Their logic goes in `Game.UI.cs` or the feature file.
- Inspector refs go in a `[Serializable]` class in `GameData.cs` and are assigned on the GameRunner.

## State
- No new loose `static` mutable fields.
- Per-raid state is a struct defined in its feature file and embedded in `CurrentRaid.Data` (GameData.cs), which resets at raid start. Examples: `DamagingData`, `InteractionData`, `TrinketData`.
- Game-wide state goes in a `GameData` class (`DemonEye`, `Trinkets`, ...).
- Consts are fine.
- Never use `static readonly`, collections included. The project uses Unity's fast enter play mode with static cleanup, and its code generation can't reset readonly statics. Where a static is unavoidable, write it plain: `static List<X> list = new();`.

## Reuse before writing
- Drop pools: `GetUniqueItemsFromDropPool`, `GetItemFromDropPool`, `GetDropChanceOfRarity` (Game.DropPools.cs)
- Entities: `SpawnEntity`, `CreateEntityPool`, `DestroyEntity`, `Delay`, `AddBounceEffect` (Game.Entities.cs)
- Utility: `RollProbability`, `Display*`, `TaperFloat`/`TaperInteger` (Game.Utility.cs); `IndexInRange`, `GetRandom`, `PopLast`, `Reset<T>` (Extensions.cs)
- Feedback: `PushNotification`, `ui.messagePopup.Show`, `PlayAudioClip`
- If an existing function almost fits, extend it instead of copying it.

## Style
- Write the simplest code for the actual case. No speculative guards or variants nobody uses.
- Sparse one-line "why" comments. `// ****` section banners only in files that already use them.
- Keep the codebase's names and spellings: `equiped`, and `Init*`/`Deinit*`, `Update*`, `On*`, `Spawn*`/`Destroy*`, `Show*`/`Close*`, `Animate*`, `Refresh*`.

## Workflow
- For anything beyond a small edit, use the `feature` skill: agree the shape before writing code.
- Check the build with `unity recompile` run in this folder (0 errors).
- Report changes with `git diff` run in this folder, one block per file.
- The game is released, so players have saves that must keep loading. Each time a change affects what's saved (`Game.Serialization.cs`, a saved type, or deleting or re-IDing an item, quest or map), ask the user whether to bump `gameStateSaveVersion`. Never bump it, or skip asking, on your own.
- `SaveFilesByVersion/` holds example saves for each version, for checking that old saves still load. Never edit or regenerate the ones from older versions.
