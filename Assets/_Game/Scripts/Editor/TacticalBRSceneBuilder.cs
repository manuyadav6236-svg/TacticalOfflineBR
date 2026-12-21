#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TacticalBR.AI;
using TacticalBR.Audio;
using TacticalBR.Combat;
using TacticalBR.Core;
using TacticalBR.Loot;
using TacticalBR.Match;
using TacticalBR.Persistence;
using TacticalBR.Player;
using TacticalBR.Tactical;
using TacticalBR.UI;
using TacticalBR.Vehicles;
using TacticalBR.VFX;

namespace TacticalBR.EditorTools
{
    /// <summary>
    /// 1-click Unity Editor builder that generates sample ScriptableObjects, shader materials,
    /// prefabs, and a fully wired SmokeTest_Arena.unity containing all polished TacticalOfflineBR systems.
    /// Menu: Tools -> TacticalBR -> Build Smoke-Test Scene
    /// </summary>
    public static class TacticalBRSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Maps/SmokeTest_Arena.unity";
        private const string WeaponAssetPath = "Assets/_Game/Config/Weapons/Weapon_M4Tac_Sample.asset";
        private const string LootTablePath = "Assets/_Game/Config/LootTables/LootTable_Default.asset";
        private const string GlooPrefabPath = "Assets/_Game/Prefabs/Tactical/GlooWall_Sample.prefab";
        private const string LootPrefabPath = "Assets/_Game/Prefabs/Weapons/GroundLoot_Sample.prefab";
        private const string ZoneMatPath = "Assets/_Game/Shaders/Mat_BlueZoneForcefield.mat";
        private const string GlooMatPath = "Assets/_Game/Shaders/Mat_GlooEnergyShield.mat";

        [MenuItem("Tools/TacticalBR/Build Smoke-Test Scene")]
        public static void BuildSmokeTestScene()
        {
            EnsureFolder("Assets/_Game/Config/Weapons");
            EnsureFolder("Assets/_Game/Config/LootTables");
            EnsureFolder("Assets/_Game/Prefabs/Tactical");
            EnsureFolder("Assets/_Game/Prefabs/Weapons");
            EnsureFolder("Assets/_Game/Scenes/Maps");
            EnsureFolder("Assets/_Game/Shaders");

            Material zoneMat = CreateOrLoadShaderMaterial(ZoneMatPath, "TacticalBR/BlueZoneForcefield", new Color(0.10f, 0.56f, 1f, 0.30f));
            Material glooMat = CreateOrLoadShaderMaterial(GlooMatPath, "TacticalBR/GlooEnergyShield", new Color(0.18f, 0.80f, 1f, 0.72f));

            WeaponDataSO sampleWeapon = CreateOrLoadSampleWeapon();
            GlooWallSegment glooPrefab = CreateOrLoadGlooPrefab(glooMat);
            GameObject lootPrefab = CreateOrLoadLootPrefab();
            LootTableSO lootTable = CreateOrLoadLootTable(sampleWeapon, lootPrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Golden-hour gritty BGMI lighting + procedural PBR materials (zero external assets)
            ConfigureLightingAndEnvironment();
            Material groundMat = ProceduralPBRGenerator.CreatePBRMaterial(ProceduralMaterialType.MilitaryGrassDirt, 128);
            Material concreteMat = ProceduralPBRGenerator.CreatePBRMaterial(ProceduralMaterialType.DistressedConcrete, 128);
            Material camoMat = ProceduralPBRGenerator.CreatePBRMaterial(ProceduralMaterialType.TacticalCamo, 128);
            Material gunmetalMat = ProceduralPBRGenerator.CreatePBRMaterial(ProceduralMaterialType.GunmetalSteel, 64);

            // Greybox Arena Ground + Distressed Concrete Cover Bunkers
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Arena_Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(120f, 1f, 120f);
            Renderer gRend = ground.GetComponent<Renderer>();
            if (gRend != null && groundMat != null) gRend.sharedMaterial = groundMat;
            ground.isStatic = true;

            CreateCoverBlock("Cover_North", new Vector3(0f, 1.1f, 10f), new Vector3(6f, 2.2f, 0.8f), concreteMat);
            CreateCoverBlock("Cover_East", new Vector3(9f, 1.1f, 4f), new Vector3(0.8f, 2.2f, 5f), concreteMat);
            CreateCoverBlock("Cover_West", new Vector3(-9f, 1.1f, 6f), new Vector3(4.5f, 2.2f, 0.8f), concreteMat);

            // Core Services: Save, Optimizer, Procedural Audio & Pooled VFX
            GameObject saveGo = new GameObject("OfflineSaveManager");
            OfflineSaveManager saveManager = saveGo.AddComponent<OfflineSaveManager>();

            GameObject perfGo = new GameObject("MobilePerformanceOptimizer");
            MobilePerformanceOptimizer perfOpt = perfGo.AddComponent<MobilePerformanceOptimizer>();
            SetObjectField(perfOpt, "saveManager", saveManager);

            GameObject audioGo = new GameObject("ProceduralAudioManager");
            audioGo.AddComponent<AudioSource>();
            ProceduralAudioManager audioMgr = audioGo.AddComponent<ProceduralAudioManager>();
            SetObjectField(audioMgr, "saveManager", saveManager);

            GameObject vfxGo = new GameObject("ProceduralVFXManager");
            vfxGo.AddComponent<ProceduralVFXManager>();

            // ZoneController + Forcefield Shader Cylinder
            GameObject zoneGo = new GameObject("ZoneController");
            ZoneController zoneController = zoneGo.AddComponent<ZoneController>();
            GameObject zoneVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            zoneVisual.name = "BlueZone_Visual";
            Collider zoneCol = zoneVisual.GetComponent<Collider>();
            if (zoneCol != null) Object.DestroyImmediate(zoneCol);
            Renderer zoneRend = zoneVisual.GetComponent<Renderer>();
            if (zoneRend != null && zoneMat != null) zoneRend.sharedMaterial = zoneMat;
            SetObjectField(zoneController, "zoneCylinderVisual", zoneVisual.transform);
            SetFloatField(zoneController, "initialRadius", 55f);

            // Player Assembly
            GameObject playerGo = new GameObject("Player");
            playerGo.transform.position = new Vector3(0f, 0.1f, 0f);
            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            PlayerVitals playerVitals = playerGo.AddComponent<PlayerVitals>();
            PlayerMovementController playerMove = playerGo.AddComponent<PlayerMovementController>();
            PlayerCameraController playerCamCtrl = playerGo.AddComponent<PlayerCameraController>();
            LootSpawnerAndAutoPickup lootSystem = playerGo.AddComponent<LootSpawnerAndAutoPickup>();
            AbilityController abilityController = playerGo.AddComponent<AbilityController>();
            GlooWallDeployer glooDeployer = playerGo.AddComponent<GlooWallDeployer>();
            ScorestreakManager scorestreakManager = playerGo.AddComponent<ScorestreakManager>();
            ThrowableSystem throwableSystem = playerGo.AddComponent<ThrowableSystem>();

            // Camera Pivot + Mobile-Optimized Main Camera (TPP over-the-shoulder + FPP ADS)
            GameObject camPivot = new GameObject("CameraPivot");
            camPivot.transform.SetParent(playerGo.transform, false);
            camPivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(camPivot.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            Camera playerCam = camGo.AddComponent<Camera>();
            playerCam.clearFlags = CameraClearFlags.SolidColor;
            playerCam.backgroundColor = new Color(0.50f, 0.72f, 0.92f, 1f);
            playerCam.fieldOfView = 68f;
            playerCam.nearClipPlane = 0.15f;
            playerCam.farClipPlane = 450f;
            camGo.AddComponent<AudioListener>();

            // Weapon Rig
            GameObject weaponRig = new GameObject("WeaponRig");
            weaponRig.transform.SetParent(camGo.transform, false);
            weaponRig.transform.localPosition = new Vector3(0.25f, -0.22f, 0.45f);
            GunsmithBuilder gunsmith = weaponRig.AddComponent<GunsmithBuilder>();
            WeaponSystem weaponSystem = weaponRig.AddComponent<WeaponSystem>();

            SetObjectField(gunsmith, "baseWeapon", sampleWeapon);
            SetObjectField(weaponSystem, "aimCameraTransform", camGo.transform);
            SetObjectField(weaponSystem, "aimCamera", playerCam);
            SetObjectField(weaponSystem, "movementController", playerMove);

            SetObjectField(playerMove, "cameraPivot", camPivot.transform);
            SetObjectField(playerCamCtrl, "yawBodyTransform", playerGo.transform);
            SetObjectField(playerCamCtrl, "pitchCameraPivot", camPivot.transform);
            SetObjectField(playerCamCtrl, "cameraTransform", camGo.transform);
            SetObjectField(playerCamCtrl, "weaponSystem", weaponSystem);
            SetObjectField(playerCamCtrl, "saveManager", saveManager);
            SetObjectField(throwableSystem, "throwOrigin", camGo.transform);

            // AirDrop with crimson-red smoke beacon
            GameObject airDropGo = new GameObject("AirDrop_CrimsonSmoke");
            AirDropController airDropCtrl = airDropGo.AddComponent<AirDropController>();
            airDropCtrl.LaunchAirDrop(new Vector3(4f, 0f, 14f));

            SetObjectField(glooDeployer, "shieldPrefab", glooPrefab);
            SetObjectField(glooDeployer, "aimTransform", camGo.transform);
            SetObjectField(glooDeployer, "lootInventory", lootSystem);
            SetObjectField(glooDeployer, "weaponSystem", weaponSystem);

            SetObjectField(abilityController, "movementController", playerMove);
            SetObjectField(abilityController, "weaponSystem", weaponSystem);
            SetObjectField(abilityController, "playerVitals", playerVitals);

            SetObjectField(scorestreakManager, "aimTransform", camGo.transform);
            SetObjectField(scorestreakManager, "playerVitals", playerVitals);
            SetObjectField(scorestreakManager, "lootInventory", lootSystem);

            // Sample Loot Spawn Points
            Transform[] spawnPoints = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject sp = new GameObject($"LootSpawn_{i + 1}");
                sp.transform.position = new Vector3(-3f + i * 3f, 0.1f, 4f);
                spawnPoints[i] = sp.transform;
            }
            SetObjectField(lootSystem, "biomeTable", lootTable);
            SetObjectField(lootSystem, "playerVitals", playerVitals);
            SetObjectField(lootSystem, "weaponSystem", weaponSystem);
            SetObjectField(lootSystem, "gunsmithBuilder", gunsmith);
            SetObjectArrayField(lootSystem, "spawnPoints", spawnPoints);

            // Drivable Vehicles (UAZ Jeep/SUV + Buggy + Dirt Bike)
            VehicleController jeep = CreateVehicle("Vehicle_UAZ_Jeep", new Vector3(14f, 0.9f, 8f), new Vector3(2.2f, 1.4f, 4.2f), VehicleType.JeepSUV, camoMat);
            CreateVehicle("Vehicle_Buggy", new Vector3(22f, 0.85f, 12f), new Vector3(2.0f, 1.15f, 3.6f), VehicleType.Buggy, gunmetalMat);
            CreateVehicle("Vehicle_DirtBike", new Vector3(-14f, 0.8f, 8f), new Vector3(0.9f, 1.1f, 2.3f), VehicleType.DirtBike, gunmetalMat);

            // Cargo Plane Drop Controller
            GameObject planeGo = new GameObject("CargoPlane_Placeholder");
            planeGo.transform.position = new Vector3(-30f, 45f, 0f);
            GameObject planeBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            planeBody.name = "Fuselage";
            planeBody.transform.SetParent(planeGo.transform, false);
            planeBody.transform.localScale = new Vector3(4f, 2f, 10f);
            PlaneDropController dropCtrl = planeGo.AddComponent<PlaneDropController>();
            SetObjectField(dropCtrl, "cargoPlaneTransform", planeGo.transform);
            SetObjectField(dropCtrl, "playerTransform", playerGo.transform);
            SetObjectField(dropCtrl, "playerMovement", playerMove);
            SetFloatField(dropCtrl, "cruiseAltitude", 45f);
            SetFloatField(dropCtrl, "mapHalfSize", 45f);

            // Bots + LOD Tick Scheduler
            BotAIStateMachine botTactical = CreateBot("Bot_Tactical", new Vector3(6f, 0.1f, 16f), BotDifficulty.Tactical, sampleWeapon, glooPrefab.gameObject);
            BotAIStateMachine botVeteran = CreateBot("Bot_Veteran", new Vector3(-7f, 0.1f, 20f), BotDifficulty.Veteran, sampleWeapon, glooPrefab.gameObject);

            GameObject botManagerGo = new GameObject("BotManager");
            BotManager botManager = botManagerGo.AddComponent<BotManager>();
            SetObjectField(botManager, "playerTransform", playerGo.transform);
            SetObjectField(botManager, "playerVitals", playerVitals);
            SetObjectField(botManager, "zoneController", zoneController);
            SetObjectArrayField(botManager, "prePlacedBots", new Object[] { botTactical, botVeteran });

            // EventSystem + Mobile HUD Canvas + Sound Indicator + Vehicle HUD + Scorestreak HUD
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            BuildHudCanvas(saveManager, weaponSystem, playerMove, playerCamCtrl, abilityController, scorestreakManager, botManager, playerVitals, jeep, playerGo.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[TacticalBR] Polished smoke-test scene built & registered in Build Settings: " + ScenePath);
        }

        private static VehicleController CreateVehicle(string name, Vector3 pos, Vector3 scale, VehicleType type, Material mat = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            Renderer vr = go.GetComponent<Renderer>();
            if (vr != null && mat != null) vr.sharedMaterial = mat;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            VehicleController vc = go.AddComponent<VehicleController>();
            SerializedObject so = new SerializedObject(vc);
            SerializedProperty prop = so.FindProperty("vehicleType");
            if (prop != null) { prop.enumValueIndex = (int)type; so.ApplyModifiedPropertiesWithoutUndo(); }

            GameObject seat = new GameObject("DriverSeat");
            seat.transform.SetParent(go.transform, false);
            seat.transform.localPosition = new Vector3(0f, 0.45f, 0.1f);
            SetObjectField(vc, "driverSeat", seat.transform);

            GameObject exhaust = new GameObject("ExhaustPoint");
            exhaust.transform.SetParent(go.transform, false);
            exhaust.transform.localPosition = new Vector3(0f, -0.25f, -0.55f);
            SetObjectField(vc, "exhaustPoint", exhaust.transform);

            return vc;
        }

        private static void ConfigureLightingAndEnvironment()
        {
            // Golden-hour BGMI sunset lighting + warm dust haze
            GameObject sunGo = new GameObject("Directional Light (Golden Hour)");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.35f;
            sun.color = new Color(1.0f, 0.80f, 0.56f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(22f, -42f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.56f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.39f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.62f, 0.46f);
            RenderSettings.fogStartDistance = 65f;
            RenderSettings.fogEndDistance = 280f;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        }

        private static void BuildHudCanvas(
            OfflineSaveManager saveManager,
            WeaponSystem weaponSystem,
            PlayerMovementController playerMove,
            PlayerCameraController playerCamCtrl,
            AbilityController abilityController,
            ScorestreakManager scorestreakManager,
            BotManager botManager,
            PlayerVitals playerVitals,
            VehicleController defaultVehicle,
            Transform listenerTransform)
        {
            GameObject canvasGo = new GameObject("Canvas_HUD");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            HUDEditorController hudEditor = canvasGo.AddComponent<HUDEditorController>();
            RectTransform rootRect = canvasGo.GetComponent<RectTransform>();

            // Directional Visual Sound Indicator Ring (Footsteps, Gunshots, Vehicles, Explosions)
            GameObject soundRingGo = new GameObject("VisualSoundIndicatorRing");
            soundRingGo.transform.SetParent(rootRect, false);
            RectTransform ringRt = soundRingGo.AddComponent<RectTransform>();
            ringRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringRt.sizeDelta = new Vector2(260f, 260f);
            ringRt.anchoredPosition = Vector2.zero;
            VisualSoundIndicatorUI soundUi = soundRingGo.AddComponent<VisualSoundIndicatorUI>();
            SetObjectField(soundUi, "listenerTransform", listenerTransform);
            SetObjectField(soundUi, "indicatorRingRoot", ringRt);

            // Draggable HUD Buttons
            HUDDraggableElement[] elements =
            {
                CreateHudButton(rootRect, "Right_Fire_Btn", new Vector2(0.840f, 0.265f), new Vector2(130f, 130f), new Color(0.95f, 0.35f, 0.25f, 0.78f)),
                CreateHudButton(rootRect, "ADS_Scope_Btn", new Vector2(0.925f, 0.430f), new Vector2(96f, 96f), new Color(0.25f, 0.65f, 0.95f, 0.78f)),
                CreateHudButton(rootRect, "Peek_Lean_Left", new Vector2(0.720f, 0.560f), new Vector2(78f, 78f), new Color(0.2f, 0.2f, 0.2f, 0.72f)),
                CreateHudButton(rootRect, "Peek_Lean_Right", new Vector2(0.785f, 0.560f), new Vector2(78f, 78f), new Color(0.2f, 0.2f, 0.2f, 0.72f)),
                CreateHudButton(rootRect, "Active_Skill_Btn", new Vector2(0.735f, 0.340f), new Vector2(90f, 90f), new Color(0.2f, 0.85f, 0.55f, 0.85f)),
                CreateHudButton(rootRect, "Scorestreak_UAV_Btn", new Vector2(0.895f, 0.815f), new Vector2(74f, 74f), new Color(0.95f, 0.75f, 0.20f, 0.85f))
            };

            Image skillRing = elements[4].GetComponent<Image>();
            if (skillRing != null)
            {
                skillRing.type = Image.Type.Filled;
                skillRing.fillMethod = Image.FillMethod.Radial360;
                SetObjectField(abilityController, "cooldownRingImage", skillRing);
            }

            // Scorestreak HUD Controller wired to named void method (UnityEvent safe)
            Button streakBtn = elements[5].gameObject.AddComponent<Button>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(streakBtn.onClick, scorestreakManager.TriggerUavFromUI);
            ScorestreakHUDController streakHud = canvasGo.AddComponent<ScorestreakHUDController>();
            SetObjectField(streakHud, "scorestreakManager", scorestreakManager);
            SetObjectField(streakHud, "uavButton", streakBtn);

            // Vehicle HUD Panel (hidden until player enters vehicle)
            GameObject vehPanel = new GameObject("VehicleHUDPanel");
            vehPanel.transform.SetParent(rootRect, false);
            RectTransform vRt = vehPanel.AddComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0.5f, 0.16f);
            vRt.anchorMax = new Vector2(0.5f, 0.16f);
            vRt.sizeDelta = new Vector2(280f, 70f);
            vehPanel.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.14f, 0.78f);

            GameObject exitBtnGo = new GameObject("ExitVehicleBtn");
            exitBtnGo.transform.SetParent(vehPanel.transform, false);
            RectTransform eRt = exitBtnGo.AddComponent<RectTransform>();
            eRt.sizeDelta = new Vector2(72f, 44f);
            eRt.anchoredPosition = new Vector2(96f, 0f);
            exitBtnGo.AddComponent<Image>().color = new Color(0.90f, 0.25f, 0.25f, 0.90f);
            Button exitBtn = exitBtnGo.AddComponent<Button>();
            vehPanel.SetActive(false);

            VehicleHUDController vehHud = canvasGo.AddComponent<VehicleHUDController>();
            SetObjectField(vehHud, "vehiclePanelRoot", vehPanel);
            SetObjectField(vehHud, "exitButton", exitBtn);
            SetObjectField(vehHud, "activeVehicle", defaultVehicle);

            SetObjectField(hudEditor, "canvasRoot", rootRect);
            SetObjectField(hudEditor, "saveManager", saveManager);
            SetObjectField(hudEditor, "weaponSystem", weaponSystem);
            SetObjectField(hudEditor, "movementController", playerMove);
            SetObjectField(hudEditor, "cameraController", playerCamCtrl);
            SetObjectArrayField(hudEditor, "managedElements", elements);

            // BGMI Tactical HUD Controller (Compass, Alive, Kills, Weapon Box, Helmet/Vest, Hitmarker, Vignette)
            BGMIHUDController bgmiHud = canvasGo.AddComponent<BGMIHUDController>();
            SetObjectField(bgmiHud, "playerTransform", listenerTransform);
            SetObjectField(bgmiHud, "playerVitals", playerVitals);
            SetObjectField(bgmiHud, "weaponSystem", weaponSystem);
            SetObjectField(bgmiHud, "botManager", botManager);
            SetObjectField(bgmiHud, "scorestreakManager", scorestreakManager);
        }

        private static HUDDraggableElement CreateHudButton(RectTransform parent, string id, Vector2 normPos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(id);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = normPos;
            rt.anchorMax = normPos;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            go.AddComponent<Image>().color = color;
            go.AddComponent<CanvasGroup>();
            HUDDraggableElement draggable = go.AddComponent<HUDDraggableElement>();
            SetStringField(draggable, "elementId", id);
            SetVector2Field(draggable, "defaultNormPos", normPos);
            return draggable;
        }

        private static BotAIStateMachine CreateBot(string botName, Vector3 position, BotDifficulty difficulty, WeaponDataSO weapon, GameObject glooPrefab)
        {
            GameObject botGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            botGo.name = botName;
            botGo.transform.position = position;
            botGo.AddComponent<NavMeshAgent>();
            botGo.AddComponent<PlayerVitals>();
            BotAIStateMachine ai = botGo.AddComponent<BotAIStateMachine>();
            ai.ApplyDifficultyProfile(difficulty);

            GameObject rig = new GameObject("WeaponRig");
            rig.transform.SetParent(botGo.transform, false);
            rig.transform.localPosition = new Vector3(0.25f, 0.3f, 0.5f);
            GunsmithBuilder gb = rig.AddComponent<GunsmithBuilder>();
            WeaponSystem ws = rig.AddComponent<WeaponSystem>();
            SetObjectField(gb, "baseWeapon", weapon);
            SetObjectField(ai, "weaponSystem", ws);
            SetObjectField(ai, "optionalGlooShieldPrefab", glooPrefab);
            return ai;
        }

        private static void CreateCoverBlock(string name, Vector3 pos, Vector3 scale, Material mat = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            go.isStatic = true;
        }

        private static Material CreateOrLoadShaderMaterial(string path, string shaderName, Color color)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;
            Material mat = new Material(shader);
            mat.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static WeaponDataSO CreateOrLoadSampleWeapon()
        {
            WeaponDataSO existing = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(WeaponAssetPath);
            if (existing != null) return existing;

            WeaponDataSO weapon = ScriptableObject.CreateInstance<WeaponDataSO>();
            weapon.weaponId = "m4_tac";
            weapon.displayName = "M4-Tac";
            weapon.tier = WeaponTier.Epic_Purple;
            AssetDatabase.CreateAsset(weapon, WeaponAssetPath);
            return weapon;
        }

        private static GlooWallSegment CreateOrLoadGlooPrefab(Material glooMat)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(GlooPrefabPath);
            if (existing != null) return existing.GetComponent<GlooWallSegment>();

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            temp.name = "GlooWall_Sample";
            temp.transform.localScale = new Vector3(3.6f, 2.2f, 0.35f);
            Renderer r = temp.GetComponent<Renderer>();
            if (r != null && glooMat != null) r.sharedMaterial = glooMat;
            temp.AddComponent<GlooWallSegment>();
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, GlooPrefabPath);
            Object.DestroyImmediate(temp);
            return saved.GetComponent<GlooWallSegment>();
        }

        private static GameObject CreateOrLoadLootPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(LootPrefabPath);
            if (existing != null) return existing;

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            temp.name = "GroundLoot_Sample";
            temp.transform.localScale = Vector3.one * 0.45f;
            Collider col = temp.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            temp.AddComponent<GroundLootItem>();
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, LootPrefabPath);
            Object.DestroyImmediate(temp);
            return saved;
        }

        private static LootTableSO CreateOrLoadLootTable(WeaponDataSO weapon, GameObject lootPrefab)
        {
            LootTableSO existing = AssetDatabase.LoadAssetAtPath<LootTableSO>(LootTablePath);
            if (existing != null) return existing;

            LootTableSO table = ScriptableObject.CreateInstance<LootTableSO>();
            table.entries = new[]
            {
                new LootTableSO.Entry { itemId = "ammo_556", category = LootCategory.Ammo, tier = WeaponTier.Common_Grey, quantity = 30, weight = 35, worldPrefab = lootPrefab },
                new LootTableSO.Entry { itemId = "medkit", category = LootCategory.Medkit, tier = WeaponTier.Rare_Blue, quantity = 1, weight = 25, worldPrefab = lootPrefab },
                new LootTableSO.Entry { itemId = "gloo_shield", category = LootCategory.GlooShield, tier = WeaponTier.Rare_Blue, quantity = 2, weight = 20, worldPrefab = lootPrefab },
                new LootTableSO.Entry { itemId = "vest_l2", category = LootCategory.ArmorVest, tier = WeaponTier.Rare_Blue, quantity = 1, weight = 12, worldPrefab = lootPrefab },
                new LootTableSO.Entry { itemId = "m4_tac", category = LootCategory.Weapon, tier = WeaponTier.Epic_Purple, quantity = 1, weight = 8, worldPrefab = lootPrefab, weaponData = weapon }
            };
            AssetDatabase.CreateAsset(table, LootTablePath);
            return table;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static void SetObjectField(Object target, string fieldName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetObjectArrayField(Object target, string fieldName, Object[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetFloatField(Object target, string fieldName, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.floatValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetStringField(Object target, string fieldName, string value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.stringValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetVector2Field(Object target, string fieldName, Vector2 value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.vector2Value = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
#endif
