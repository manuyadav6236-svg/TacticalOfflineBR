# TacticalOfflineBR — Full Unity URP Project + Live WebGL APK

Zero-dependency offline 3D Tactical Battle Royale & Shooter combining **Free Fire**, **BGMI**, and **Call of Duty: Mobile** mechanics.

---

## 1. Complete Connected Scripts (34 C# Files + 2 Custom Shaders)

### BGMI Overhaul Additions
- `VFX/ProceduralPBRGenerator.cs` — Seamless procedural PBR albedo + normal maps (`MilitaryGrassDirt`, `DistressedConcrete`, `TacticalCamo`, `GunmetalSteel`, `Level3HelmetPolymer`)
- `Tactical/AirDropController.cs` — Parachute supply drop + billowing crimson-red smoke column + Level 3 claim
- `Tactical/ThrowableSystem.cs` — Frag Grenade, Molotov (lingering fire DoT), and Smoke Grenade
- `UI/BGMIHUDController.cs` — Top compass (`N/NE/... 000°`), alive/kills, weapon box, Helmet/Vest bars, hitmarker X & blood damage vignette
- `Player/PlayerCameraController.cs` — **3rd-Person (TPP) / ADS FPP** toggle, procedural scope sway, gyroscope & sensitivity sync
- `WebPlayable/lobby.html` — Live BGMI-style sunset Loading Screen + Free Fire-style 3D Hero Lobby (`START → index.html`!)

### Core & Optimization
- `Core/CombatInterfaces.cs` — `IDamageable`, `DamageInfo`, `SoundEvent`, `VfxEvent`, `GameEvents`
- `Core/WeaponDataTypes.cs` — `WeaponDataSO`, `AttachmentDataSO`, `ComputedWeaponStats` (**25m** hitscan-to-projectile drop-off)
- `Core/MobilePerformanceOptimizer.cs` — `Smooth → Ultra` presets, dynamic LOD bias, shadow distance, texture mipmap limit & FPS auto-scaler

### Player, Combat & Tactical
- `Player/PlayerVitals.cs` — `IDamageable`, Vest/Helmet Tier 1–3 durability
- `Player/PlayerMovementController.cs` — Sprint Lock, Slide-Cancel, Peek & Lean, footstep events, `SetSpeedMultiplier`
- `Player/PlayerCameraController.cs` — Touch look, gyroscope toggle, recoil kick, sensitivity sync from `OfflineSaveManager`
- `Combat/GunsmithBuilder.cs` — 5-slot attachment stat builder + visual sockets
- `Combat/RecoilPatternSolver.cs` — Deterministic spray curve, stance dampening, recovery
- `Combat/WeaponSystem.cs` — Hybrid hitscan/projectile, muzzle flash/tracer/shell VFX, weapon-class sounds, empty click, bot hook
- `Tactical/GlooWallSegment.cs` — `IDamageable` energy shield segment (spawn/hit/shatter VFX & audio)
- `Tactical/GlooWallDeployer.cs` — Pooled Gloo Wall preview + instant deploy + ground snapping
- `Tactical/AbilityController.cs` — SpeedBoost / HealingAura / RadarScan + cooldown ring UI
- `Tactical/ScorestreakManager.cs` — Match cash economy → UAV Scan, Care Package, Precision Airstrike

### Vehicles, Loot, AI & Match Loop
- `Vehicles/VehicleController.cs` — Drivable **Jeep/SUV** & **Dirt Bike**, raycast suspension, handbrake drift, fuel, destructible tires, Enter/Exit control handoff, 0 HP explosion splash damage
- `Loot/GroundLootItem.cs` & `Loot/LootSpawnerAndAutoPickup.cs` — Tier-weighted loot + zero-GC auto-pickup
- `Match/ZoneController.cs` & `Match/PlaneDropController.cs` — 5-phase Blue Zone + Cargo Plane drop
- `AI/BotAIStateMachine.cs` — 4-tier FSM with cover-seeking retreat, Gloo Wall shield, sound/zone reaction
- `AI/BotManager.cs` — Round-robin LOD tick scheduler for 50–100 bots + Zone registration

### VFX, Shaders & Audio (Zero External Assets Required)
- `VFX/ProceduralVFXManager.cs` — Pooled `LineRenderer` tracers & `ParticleSystem` bursts (muzzle, shell, sparks, headshot, Gloo spawn/hit/shatter, exhaust smoke, explosion)
- `Shaders/BlueZoneForcefield.shader` — Lightweight pulsing grid forcefield shader
- `Shaders/GlooEnergyShield.shader` — Translucent Fresnel energy shield shader
- `Audio/ProceduralAudioManager.cs` — `AudioMixerGroup`-ready synthesized weapon classes (AR/SMG/Sniper/Shotgun/Suppressed), empty click, vehicle engine loop, tire screech, Blue Zone hum, Gloo deploy/shatter, hitmarker/headshot, kill chime, UI click
- `Audio/VisualSoundIndicatorUI.cs` — Directional HUD arcs for footsteps, gunshots, suppressed shots, vehicles, explosions

### UI, Persistence & Editor Builders
- `Persistence/OfflineSaveManager.cs` — Atomic JSON save/load for HUD layouts & settings
- `UI/HUDDraggableElement.cs` & `UI/HUDEditorController.cs` — 2/3/4-Finger presets, sliders, sensitivity linked to `PlayerCameraController`
- `UI/VehicleHUDController.cs` — Speed (km/h), HP, Fuel, Tires & Exit button
- `UI/ScorestreakHUDController.cs` — Cash readout, UAV / Care Package / Airstrike buttons + warning callout banner
- `_Game/Scripts/Editor/TacticalBRSceneBuilder.cs` — 1-click builder wiring **every system, shader material, lighting, camera & mobile HUD**
- `Assets/Editor/BuildAndroidAPK.cs` — Headless/Menu Unity Android APK builder (IL2CPP / ARM64 / OpenGLES3)

---

## 2. Two APK Build Pipelines Included

1. **Instant Playable 3D WebGL APK (NO Unity license needed):** `.github/workflows/build-web-apk.yml` packages `WebPlayable/index.html` inside `AndroidWebAPK/` (downloadable straight from Actions artifacts).
2. **Full Unity URP C# APK (Cloud GameCI):** `.github/workflows/build-apk.yml` builds `Assets/` via `game-ci/unity-builder@v4` once you add `UNITY_LICENSE`, `UNITY_EMAIL`, and `UNITY_PASSWORD` secrets under **Settings → Secrets and variables → Actions**.
