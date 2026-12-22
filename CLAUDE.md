# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

Unity **6000.4.0f1** 2.5D local platform fighter (Batman, Joker, Red Hood) in C#. Uses the Input System and TextMeshPro. No test assemblies, no lint, no CLI build script: compile and play in the Unity Editor, starting from `Assets/Scenes/MainMenuScene.unity`. The `.csproj`/`.slnx` files are Unity-generated; don't hand-edit them.

Scene flow: `MainMenuScene` → `CharacterSelectionScene` → `StageSelectionScene` → `ControlsScene` → `FightScene`. The victory sequence runs inside `FightScene`; `VictoryScene` is unused. `TestScene` is for dev.

## Git

Commit messages must not include a `Co-Authored-By: Claude` trailer or any other Claude/AI attribution.

## Architecture

- **`Character` is one big `partial class`** split by topic. Each file's header comment documents its mechanics and controls; read it before changing behavior:
  - `Character.cs` — core movement, combos, damage/knockback, respawn, intro/victory animations
  - `CharacterPhysics.cs` — Smash Ultimate physics using Mario's numbers converted to game units (speed ×11.25, accel ×675); toggle "Smash Physics" on the component for legacy movement
  - `CharacterMoveset.cs` — directional Smash moveset (tilts, smashes, aerials, specials); all three fighters opt into the Attack moves via `UsesSmashMoveset` (same Batman clips and frame data) and into the Special directions via `UsesSmashSpecials`. Batman's specials live here; Joker (Snake's specials) and Red Hood (Persona 5 Joker's specials plus a Lazarus rage gauge) do their own through `CharacterOwnSpecials.cs`
  - `CharacterOwnSpecials.cs` — hooks for a fighter's own specials: `DoOwnSpecial`, `UpdateOwnSpecial`, `BeginOwnSpecial`/`EndOwnSpecial`, poses (throw clip, Batman's charge pose, mid-air), `SetOwnMotion`, hit/projectile interception for guards
  - `CharacterDefense.cs` — shield/parry, rolls, dodges, grabs, pummels, throws (frame data at 60 fps)
  - `CharacterStage.cs` — ledge hang/getup, one-way platforms (`OneWayPlatform`)
  - `CharacterRules.cs` — stale-move queue (`StaleMoveIds`), landing lag, revival platform, KO-check for finish zoom
  - `CharacterFeel.cs` — hit sparks, hitlag shake/SDI, screen shake, KO blast (uses `SmashFx`/`SmashFxRunner`)
- `Batman`, `Joker`, `RedHood` subclass `Character` for character-specific specials/projectiles (`Batarang`, `SonicWave`, `SonicChargeRing`, `Projectile`; Joker's `StickyBomb` and `BalloonBunch`; Red Hood's `GasCloud` and `GrappleLine`; shapes from `SpecialVisuals`).
- `Player` reads input and drives a `Character`; `NavMeshEnemyAI` drives the opponent in SinglePlayer (`Normal`/`Hard` via `EnemyDifficulty`).
- Input: separate `Player1Input`/`Player2Input` `.inputactions` assets plus `GeneralInput` for menus; `PlayerInputDeviceRouter` assigns devices (keyboard, gamepad, DualSense). `MenuInput`/`MenuPlayerLock` handle menu navigation and who may control menus. When adding a gameplay key, update both player assets and the controls screen (`ControlsSceneManager`).
- Persistent singletons (`DontDestroyOnLoad`): `GameManager.Instance` (game mode, selected characters/stage, spawning, match intro, victory) and `MusicManager.Instance` (music + SFX).
- `CameraController` frames both fighters with dynamic FOV and has intro/victory poses.
