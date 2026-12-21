# TacticalOfflineBR — Complete Unity URP Project (Ready-to-Build)

Zero-dependency offline 3D Tactical Battle Royale & Shooter starter project combining **Free Fire**, **BGMI**, and **Call of Duty: Mobile** mechanics.

---

## 1. Complete Connected Scripts (24 C# Files)

| File | Namespace | Purpose |
| :--- | :--- | :--- |
| `Core/CombatInterfaces.cs` | `TacticalBR.Core` | `IDamageable`, `DamageInfo`, `SoundEvent`, `GameEvents` |
| `Core/WeaponDataTypes.cs` | `TacticalBR.Combat` | `WeaponDataSO`, `AttachmentDataSO`, `ComputedWeaponStats` |
| `Player/PlayerVitals.cs` | `TacticalBR.Player` | `IDamageable`, Vest/Helmet Tier 1–3 durability |
| `Player/PlayerMovementController.cs` | `TacticalBR.Player` | Sprint Lock, Slide-Cancel, Peek & Lean, footstep events, `SetSpeedMultiplier` |
| `Combat/GunsmithBuilder.cs` | `TacticalBR.Combat` | 5-slot attachment stat builder + visual sockets |
| `Combat/RecoilPatternSolver.cs` | `TacticalBR.Combat` | Deterministic spray curve, stance dampening, recovery |
| `Combat/WeaponSystem.cs` | `TacticalBR.Combat` | Hybrid hitscan + bullet drop, reload cancel, bot fire hook |
| `Loot/GroundLootItem.cs` | `TacticalBR.Loot` | World ground-loot pickup prefab component |
| `Loot/LootSpawnerAndAutoPickup.cs` | `TacticalBR.Loot` | Tier-weighted spawns + zero-GC auto-pickup + manual list |
| `Tactical/GlooWallSegment.cs` | `TacticalBR.Tactical` | `IDamageable` energy shield segment with damage tint & auto-expire |
| `Tactical/GlooWallDeployer.cs` | `TacticalBR.Tactical` | Pooled Gloo Wall preview + instant deploy + ground snapping |
| `Tactical/AbilityController.cs` | `TacticalBR.Tactical` | SpeedBoost / HealingAura / RadarScan + cooldown ring UI |
| `Tactical/ScorestreakManager.cs` | `TacticalBR.Tactical` | Match cash economy → UAV Scan, Care Package, Precision Airstrike |
| `Match/ZoneController.cs` | `TacticalBR.Match` | 5-phase shrinking Blue Zone + `GameEvents.OnZoneUpdated` + DPS |
| `Match/PlaneDropController.cs` | `TacticalBR.Match` | Cargo plane route, skydive, parachute, movement handoff |
| `AI/BotAIStateMachine.cs` | `TacticalBR.AI` | 4-tier FSM listening to sound + zone + `WeaponSystem` |
| `AI/BotManager.cs` | `TacticalBR.AI` | Round-robin distance LOD tick scheduler for 50–100 bots + Zone registration |
| `Audio/ProceduralAudioManager.cs` | `TacticalBR.Audio` | In-memory synthesized Gunshot, Gloo Wall, Reload, Footstep, Explosion, Hitmarker |
| `Audio/VisualSoundIndicatorUI.cs` | `TacticalBR.Audio` | Radial directional HUD ticks for Footsteps, Gunshots & Explosions |
| `Persistence/OfflineSaveManager.cs` | `TacticalBR.Persistence` | Atomic JSON save/load for HUD layouts & settings |
| `UI/HUDDraggableElement.cs` | `TacticalBR.UI` | Draggable/resizable (`50–200%`)/alpha (`10–100%`) HUD element |
| `UI/HUDEditorController.cs` | `TacticalBR.UI` | 2/3/4-Finger presets, safe-area layout, sliders, Reset/Save |
| `_Game/Scripts/Editor/TacticalBRSceneBuilder.cs` | `TacticalBR.EditorTools` | 1-click builder for `SmokeTest_Arena.unity` (auto-wires all systems) |
| `Assets/Editor/BuildAndroidAPK.cs` | `TacticalBR.EditorTools` | Headless/Menu Android APK builder (IL2CPP / ARM64 / OpenGLES3) |

---

## 2. Cloud Android APK Build (Bina PC ke — GitHub Actions)

This repository includes `.github/workflows/build-apk.yml` using **GameCI (`game-ci/unity-builder@v4`)**.

1. **Create a new GitHub repo** and push the **contents of `TacticalOfflineBR/`** to `main` (so `Assets/`, `Packages/`, `ProjectSettings/`, and `.github/` are at the repo root).
2. **Add Unity License Secrets** (`GitHub Repo → Settings → Secrets and variables → Actions`):
   - `UNITY_EMAIL` — your Unity ID email.
   - `UNITY_PASSWORD` — your Unity ID password.
   - `UNITY_LICENSE` — contents of your free Unity Personal `.ulf` license file (generated via GameCI's activation workflow or Unity Hub on any machine once).
3. **Trigger the build:** Push to `main` or open **Actions → Build Android APK (Unity Cloud) → Run workflow**.
4. **Download APK:** When the workflow completes, open the run → **Artifacts → `TacticalOfflineBR-Android-APK`** → download & install `.apk` directly on your Android phone!

*Build settings baked into `BuildAndroidAPK.cs`:*
- **Backend:** IL2CPP · **Arch:** ARM64 · **Min SDK:** API 24
- **Graphics API:** OpenGLES3 (best stability on budget GPUs)
- **Orientation:** Landscape Left/Right only
- **Auto-scene safety:** Automatically invokes `TacticalBRSceneBuilder.BuildSmokeTestScene()` on fresh CI checkouts if `SmokeTest_Arena.unity` hasn't been committed yet!

---

## 3. Optional PC/Mac Unity Editor Steps

1. Open `TacticalOfflineBR/` via **Unity Hub → Add → Add project from disk** (`2022.3.42f1` LTS or Unity 6 LTS).
2. Click **`Tools → TacticalBR → Build Smoke-Test Scene`** (auto-creates lighting, camera, Mobile Canvas Scaler, Loot, Player, Bots, Blue Zone, Scorestreaks, Procedural Audio, Visual Sound Indicator & HUD Editor).
3. Bake NavMesh (`Window → AI → Navigation → Bake`) and press **Play** (or run **`Tools → TacticalBR → Build Android APK`**).

> **Compile safety:** Zero external packages required (`TMP`, `Cinemachine`, `Addressables`, `InputSystem`, `Newtonsoft` not needed).
