using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using MangoThiefAI;
using GardenOwnerAI;
using ThiefPlayer;

namespace OfflineCampaign
{
    public enum CampaignMatchState
    {
        LevelSelect = 0,
        Playing = 1,
        Paused = 2,
        Victory = 3,
        Defeat = 4,
        CardSelect = 5
    }

    /// <summary>
    /// Controls the 10-level Offline Mango Heist Campaign on MangoOrchardMap.
    /// Configures Owner AI, Watchtower Guards & Spotlights, Roaming Guard Dogs,
    /// Atmosphere, Objectives, Timer, Progress Saving, and Campaign UI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OfflineCampaignManager : MonoBehaviour
    {
        private const string PrefUnlockedLevelKey = "MangoOffline_UnlockedLevel";

        [Header("10-Level Campaign Config")]
        public OfflineLevelConfig[] levels;

        [Header("Scene References (Auto-found if unassigned)")]
        public ThiefPlayerController thiefPlayer;
        public GardenPlayer thiefGardenPlayer;
        public ThiefInventory thiefInventory;
        public ThiefCart thiefCart;
        public gardenOwner ownerController;
        public OwnerAI ownerAI;
        public OwnerPerception ownerPerception;
        public AStarGrid aStarGrid;
        public Light directionalLight;

        [Header("Spawn Transforms")]
        public Transform thiefSpawnPoint;
        public Transform ownerSpawnPoint;

        [Header("Prefabs for Escalating Difficulty")]
        public GameObject watchtowerGuardPrefab;
        public RuntimeAnimatorController guardAnimatorController;
        public GardenDog roamingDogPrefab;
        public GardenTrap trapPrefab;
        public SlipperProjectile slipperPrefab;
        public GardenDog summonDogPrefab;

        [Header("Scene & Startup")]
        [Tooltip("Level number (1-10) that this scene represents. Pressing Play launches this level directly.")]
        [Range(1, 10)] public int sceneLevelNumber = 1;
        [Tooltip("If true, selecting another level loads its dedicated scene via SceneManager.LoadScene.")]
        public bool useSeparateLevelScenes = true;
        [Tooltip("If true, keep level-specific lighting/atmosphere edited in this scene instead of overriding on Start.")]
        public bool preserveSceneLighting = true;
        [Tooltip("Name of the main menu scene to return to.")]
        public string mainMenuSceneName = "MenuScene";
        public bool openLevelSelectOnStart = false;

        [Header("UI Mode")]
        [Tooltip("Uses the Rustic Wood UGUI Prefab (Resources/UI_Wood/OfflineCampaignHUD) instead of legacy IMGUI.")]
        public bool useUGUI = true;

        public event System.Action<CampaignMatchState> MatchStateChanged;

        public CampaignMatchState MatchState { get; private set; } = CampaignMatchState.LevelSelect;
        public int CurrentLevelIndex { get; private set; }
        public int UnlockedLevelCount { get; private set; } = 1;
        public float TimeRemaining { get; private set; }
        public string EndReasonText { get; private set; } = string.Empty;
        public ThiefCardType SelectedCard { get; private set; } = ThiefCardType.None;
        public int DeliveredMangoes => thiefCart != null ? thiefCart.TotalMangoes : 0;
        public bool IsWatchtowerAlertActive => Time.time - WatchtowerAlert.LastGlobalAlertTime < 2.8f;
        public bool IsOwnerSeeingThief => ownerPerception != null && ownerPerception.CanSeeThief;

        private MangoHeist.UI.OfflineCampaignUGUI activeUGUI;
        private bool baseThiefStatsCached;
        private float baseWalkSpeed, baseRunSpeed, baseCrouchSpeed, baseJumpHeight, baseClimbSpeed, baseMaxStamina, baseStaminaRegen, baseMaxHealth;

        private readonly List<GardenDog> spawnedRoamingDogs = new List<GardenDog>();
        private readonly List<GardenDog> scenePlacedDogs = new List<GardenDog>();
        private readonly List<Vector3> sceneDogStartPositions = new List<Vector3>();
        private WatchtowerAlert[] watchtowers = new WatchtowerAlert[0];
        private Vector3 initialThiefPos;
        private Vector3 initialOwnerPos;

        // UI Styles
        private Texture2D solidTex;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle badgeStyle;
        private GUIStyle buttonStyle;
        private GUIStyle alertStyle;

        private void Awake()
        {
            if (levels == null || levels.Length == 0)
                levels = OfflineLevelConfig.CreateDefault10Levels();

            // Backfill per-level carry limit for scenes serialized before maxCarryMangoes existed
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null && levels[i].maxCarryMangoes <= 0)
                    levels[i].maxCarryMangoes = OfflineLevelConfig.GetDefaultCarryLimit(levels[i].levelNumber);
            }

            UnlockedLevelCount = Mathf.Clamp(PlayerPrefs.GetInt(PrefUnlockedLevelKey, 1), 1, levels.Length);
            FindSceneReferences();
        }

        private void Start()
        {
            if (thiefPlayer != null) initialThiefPos = thiefSpawnPoint != null ? thiefSpawnPoint.position : thiefPlayer.transform.position;
            if (ownerController != null) initialOwnerPos = ownerSpawnPoint != null ? ownerSpawnPoint.position : ownerController.transform.position;

            // Remember any GuardDogs pre-placed in this level scene so designer edits are preserved
            scenePlacedDogs.Clear();
            sceneDogStartPositions.Clear();
            foreach (GardenDog d in FindObjectsByType<GardenDog>(FindObjectsSortMode.None))
            {
                if (d != null && d.persistentGuard)
                {
                    scenePlacedDogs.Add(d);
                    sceneDogStartPositions.Add(d.transform.position);
                }
            }

            CurrentLevelIndex = Mathf.Clamp(sceneLevelNumber - 1, 0, levels.Length - 1);

            if (useUGUI)
                EnsureUGUI();

            if (openLevelSelectOnStart)
            {
                OpenLevelSelect();
            }
            else
            {
                StartLevel(CurrentLevelIndex);
            }
        }

        private void EnsureUGUI()
        {
            if (activeUGUI != null) return;
            activeUGUI = FindAnyObjectByType<MangoHeist.UI.OfflineCampaignUGUI>();
            if (activeUGUI == null)
            {
                MangoHeist.UI.OfflineCampaignUGUI prefab = Resources.Load<MangoHeist.UI.OfflineCampaignUGUI>("UI_Wood/OfflineCampaignHUD");
                if (prefab != null)
                    activeUGUI = Instantiate(prefab);
            }
            if (activeUGUI != null)
                activeUGUI.Bind(this);
        }

        private void FindSceneReferences()
        {
            if (thiefPlayer == null) thiefPlayer = FindFirstObjectByType<ThiefPlayerController>();
            if (thiefPlayer != null)
            {
                if (thiefGardenPlayer == null) thiefGardenPlayer = thiefPlayer.GetComponent<GardenPlayer>();
                if (thiefInventory == null) thiefInventory = thiefPlayer.GetComponent<ThiefInventory>();
            }
            if (thiefCart == null) thiefCart = FindFirstObjectByType<ThiefCart>();
            if (ownerController == null) ownerController = FindFirstObjectByType<gardenOwner>();
            if (ownerController != null)
            {
                if (ownerAI == null) ownerAI = ownerController.GetComponent<OwnerAI>();
                if (ownerPerception == null) ownerPerception = ownerController.GetComponent<OwnerPerception>();
            }
            if (aStarGrid == null) aStarGrid = FindFirstObjectByType<AStarGrid>();
            if (directionalLight == null)
            {
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional) { directionalLight = l; break; }
                }
            }

            if (ownerSpawnPoint == null)
            {
                GameObject os = GameObject.Find("Owner_Spawn");
                if (os != null) ownerSpawnPoint = os.transform;
            }

            watchtowers = FindObjectsByType<WatchtowerAlert>(FindObjectsSortMode.None);
            System.Array.Sort(watchtowers, (a, b) => string.CompareOrdinal(a.name, b.name));
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (MatchState == CampaignMatchState.Playing)
                    PauseGame();
                else if (MatchState == CampaignMatchState.Paused)
                    ResumeGame();
            }

            if (MatchState != CampaignMatchState.Playing) return;

            OfflineLevelConfig cfg = CurrentConfig;
            if (cfg == null) return;

            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                TriggerDefeat("Hết thời gian thực hiện phi vụ!");
                return;
            }

            if (thiefCart != null && thiefCart.TotalMangoes >= cfg.targetMangoes)
            {
                TriggerVictory();
                return;
            }

            if (thiefGardenPlayer != null && thiefGardenPlayer.IsTiedToTree)
            {
                TriggerDefeat("Bạn đã bị Chủ vườn bắt và trói vào cây!");
                return;
            }
        }

        public OfflineLevelConfig CurrentConfig =>
            levels != null && CurrentLevelIndex >= 0 && CurrentLevelIndex < levels.Length
                ? levels[CurrentLevelIndex]
                : null;

        public void OpenLevelSelect()
        {
            MatchState = CampaignMatchState.LevelSelect;
            Time.timeScale = 0f;
            MatchStateChanged?.Invoke(MatchState);
        }

        public void PauseGame()
        {
            MatchState = CampaignMatchState.Paused;
            Time.timeScale = 0f;
            MatchStateChanged?.Invoke(MatchState);
        }

        public void ResumeGame()
        {
            MatchState = CampaignMatchState.Playing;
            Time.timeScale = 1f;
            MatchStateChanged?.Invoke(MatchState);
        }

        public void RestartCurrentLevel() => StartLevel(CurrentLevelIndex);

        public void LoadNextLevel()
        {
            if (levels != null && CurrentLevelIndex + 1 < levels.Length)
                LoadOrStartLevel(CurrentLevelIndex + 1);
        }

        public void UnlockAllLevelsForTest()
        {
            if (levels == null) return;
            UnlockedLevelCount = levels.Length;
            PlayerPrefs.SetInt(PrefUnlockedLevelKey, UnlockedLevelCount);
            PlayerPrefs.Save();
        }

        public void LoadOrStartLevel(int index)
        {
            if (levels == null || levels.Length == 0) return;
            int targetIdx = Mathf.Clamp(index, 0, levels.Length - 1);
            OfflineLevelConfig targetCfg = levels[targetIdx];

            if (useSeparateLevelScenes && targetCfg != null && !string.IsNullOrEmpty(targetCfg.sceneName))
            {
                string currentSceneName = SceneManager.GetActiveScene().name;
                if (!string.Equals(currentSceneName, targetCfg.sceneName, System.StringComparison.OrdinalIgnoreCase))
                {
                    Time.timeScale = 1f;
                    MangoHeist.UI.MangoSceneTransition.LoadScene(targetCfg.sceneName);
                    return;
                }
            }

            StartLevel(targetIdx);
        }

        public void StartLevel(int index)
        {
            if (levels == null || levels.Length == 0) return;
            CurrentLevelIndex = Mathf.Clamp(index, 0, levels.Length - 1);
            OfflineLevelConfig cfg = levels[CurrentLevelIndex];

            Time.timeScale = 1f;
            WatchtowerAlert.ResetGlobalAlert();
            GardenTrap.ResetGlobalAlarm();
            ClearTemporaryObjects();

            // 1. Reset Mango Trees & Cart
            foreach (MangoThiefAI.MangoTree tree in MangoThiefAI.MangoTree.ActiveTrees)
                if (tree != null) tree.ResetStock();
            if (thiefCart != null) thiefCart.ResetCart();

            // 2. Reset Thief Player, restore base stats & apply per-level carry limit
            CacheAndResetThiefBaseStats();
            if (thiefInventory != null)
            {
                int carryLimit = cfg.maxCarryMangoes > 0
                    ? cfg.maxCarryMangoes
                    : OfflineLevelConfig.GetDefaultCarryLimit(cfg.levelNumber);
                thiefInventory.capacity = Mathf.Max(1, carryLimit);
                thiefInventory.Clear();
            }
            if (thiefCart != null && thiefInventory != null)
                thiefCart.BindPlayerInventory(thiefInventory);
            if (thiefGardenPlayer != null) thiefGardenPlayer.UntieAndRestore();
            if (thiefPlayer != null)
            {
                TeleportCharacter(thiefPlayer.transform, initialThiefPos, Quaternion.Euler(0f, 25f, 0f));
                thiefPlayer.cartTarget = thiefCart;
            }

            // 3. Configure & Reset Garden Owner AI
            ConfigureOwnerForLevel(cfg);

            // 4. Configure 4 Watchtowers (visible guard + spotlight sweep)
            ConfigureWatchtowersForLevel(cfg);

            // 5. Initialize pre-placed scene Guard Dogs OR spawn dynamically if none placed
            SetupRoamingDogsForLevel(cfg);

            // 6. Adjust Dusk/Night Lighting per level (unless scene lighting was hand-tuned)
            if (!preserveSceneLighting)
                ApplyAtmosphereForLevel(cfg);

            TimeRemaining = cfg.timeLimitSeconds;
            EndReasonText = string.Empty;
            SelectedCard = ThiefCardType.None;

            if (useUGUI && activeUGUI != null)
            {
                MatchState = CampaignMatchState.CardSelect;
                Time.timeScale = 0f;
            }
            else
            {
                MatchState = CampaignMatchState.Playing;
                Time.timeScale = 1f;
            }

            MatchStateChanged?.Invoke(MatchState);
        }

        public void SelectPowerCard(ThiefCardType card)
        {
            CacheAndResetThiefBaseStats();
            SelectedCard = card;

            if (thiefPlayer != null)
            {
                switch (card)
                {
                    case ThiefCardType.Speed:
                        thiefPlayer.walkSpeed = baseWalkSpeed * 1.20f;
                        thiefPlayer.runSpeed = baseRunSpeed * 1.20f;
                        thiefPlayer.crouchSpeed = baseCrouchSpeed * 1.20f;
                        break;

                    case ThiefCardType.OneHitGuard:
                        if (thiefGardenPlayer != null)
                        {
                            thiefGardenPlayer.maxHealth = baseMaxHealth + 50f;
                            thiefGardenPlayer.UntieAndRestore();
                        }
                        break;

                    case ThiefCardType.ExtraStamina:
                        thiefPlayer.maxStamina = baseMaxStamina + 35f;
                        thiefPlayer.staminaRegenPerSecond = baseStaminaRegen * 1.25f;
                        break;

                    case ThiefCardType.ObstacleVault:
                        thiefPlayer.jumpHeight = baseJumpHeight * 1.35f;
                        thiefPlayer.climbSpeed = baseClimbSpeed * 1.25f;
                        break;
                }
            }

            GameAudioManager.Play2D(GameSoundId.UiCardSelect);
            MatchState = CampaignMatchState.Playing;
            Time.timeScale = 1f;
            MatchStateChanged?.Invoke(MatchState);

            OfflineLevelConfig activeCfg = levels != null && CurrentLevelIndex >= 0 && CurrentLevelIndex < levels.Length
                ? levels[CurrentLevelIndex]
                : null;
            GameAudioManager.Play2D(GameSoundId.MatchStart);
            GameAudioManager.PlayMusic(GameSoundId.BgmGameplayStealth, 0.8f);
            GameAudioManager.PlayAmbience(
                activeCfg != null && activeCfg.nightFactor >= 0.45f ? GameSoundId.AmbOrchardNight : GameSoundId.AmbOrchardDay,
                1.0f);
        }

        private void CacheAndResetThiefBaseStats()
        {
            if (thiefPlayer != null)
            {
                if (!baseThiefStatsCached)
                {
                    baseWalkSpeed = thiefPlayer.walkSpeed;
                    baseRunSpeed = thiefPlayer.runSpeed;
                    baseCrouchSpeed = thiefPlayer.crouchSpeed;
                    baseJumpHeight = thiefPlayer.jumpHeight;
                    baseClimbSpeed = thiefPlayer.climbSpeed;
                    baseMaxStamina = thiefPlayer.maxStamina;
                    baseStaminaRegen = thiefPlayer.staminaRegenPerSecond;
                    baseMaxHealth = thiefGardenPlayer != null ? thiefGardenPlayer.maxHealth : 100f;
                    baseThiefStatsCached = true;
                }
                else
                {
                    thiefPlayer.walkSpeed = baseWalkSpeed;
                    thiefPlayer.runSpeed = baseRunSpeed;
                    thiefPlayer.crouchSpeed = baseCrouchSpeed;
                    thiefPlayer.jumpHeight = baseJumpHeight;
                    thiefPlayer.climbSpeed = baseClimbSpeed;
                    thiefPlayer.maxStamina = baseMaxStamina;
                    thiefPlayer.staminaRegenPerSecond = baseStaminaRegen;
                    if (thiefGardenPlayer != null)
                        thiefGardenPlayer.maxHealth = baseMaxHealth;
                }
            }
        }

        private void ClearTemporaryObjects()
        {
            foreach (GardenDog d in spawnedRoamingDogs)
                if (d != null) Destroy(d.gameObject);
            spawnedRoamingDogs.Clear();

            foreach (GardenDog d in FindObjectsByType<GardenDog>(FindObjectsSortMode.None))
            {
                if (d != null && !scenePlacedDogs.Contains(d))
                    Destroy(d.gameObject);
            }

            foreach (GardenTrap tr in FindObjectsByType<GardenTrap>(FindObjectsSortMode.None))
                if (tr != null) Destroy(tr.gameObject);

            foreach (SlipperProjectile sp in FindObjectsByType<SlipperProjectile>(FindObjectsSortMode.None))
                if (sp != null) Destroy(sp.gameObject);
        }

        private void ConfigureOwnerForLevel(OfflineLevelConfig cfg)
        {
            if (ownerController == null) return;

            ownerController.readKeyboardInput = false;
            ownerController.DropCarriedThief(false, 0f);
            TeleportCharacter(ownerController.transform, initialOwnerPos, Quaternion.Euler(0f, 180f, 0f));

            ownerController.walkSpeed = cfg.ownerWalkSpeed;
            ownerController.runSpeed = cfg.ownerRunSpeed;
            ownerController.slipperPrefab = cfg.ownerCanThrowSlipper ? slipperPrefab : null;
            ownerController.trapPrefab = cfg.ownerCanPlaceTrap ? trapPrefab : null;
            ownerController.dogPrefab = cfg.ownerCanSummonDog ? summonDogPrefab : null;
            if (aStarGrid != null) ownerController.navigationGrid = aStarGrid;

            GardenPlayer ownerPlayer = ownerController.GetComponent<GardenPlayer>();
            if (ownerPlayer != null) ownerPlayer.UntieAndRestore();

            if (ownerPerception != null)
            {
                ownerPerception.ClearMemory();
                ownerPerception.sightRadius = cfg.ownerSightRadius;
                ownerPerception.hearingRadius = cfg.ownerHearingRadius;
                ownerPerception.runHearingRadius = cfg.ownerHearingRadius + 6f;
            }

            if (ownerAI != null)
            {
                ownerAI.EnterState(OwnerStateId.Patrol);
            }
        }

        private void ConfigureWatchtowersForLevel(OfflineLevelConfig cfg)
        {
            if (watchtowers == null || watchtowers.Length == 0) return;

            // Activate watchtowers in balanced diagonal order: 0 (NW), 3 (SE), 1 (NE), 2 (SW)
            int[] priorityOrder = { 0, 3, 1, 2 };
            HashSet<int> activeSet = new HashSet<int>();
            for (int i = 0; i < Mathf.Min(cfg.activeWatchtowers, priorityOrder.Length); i++)
            {
                if (priorityOrder[i] < watchtowers.Length)
                    activeSet.Add(priorityOrder[i]);
            }

            for (int i = 0; i < watchtowers.Length; i++)
            {
                if (watchtowers[i] == null) continue;
                bool active = activeSet.Contains(i);
                watchtowers[i].ConfigureForLevel(
                    active,
                    cfg.watchtowerRange,
                    cfg.watchtowerSweepSpeed,
                    watchtowerGuardPrefab,
                    guardAnimatorController);
            }
        }

        private void SetupRoamingDogsForLevel(OfflineLevelConfig cfg)
        {
            if (ownerController == null || aStarGrid == null) return;
            GardenPlayer ownerPlayer = ownerController.GetComponent<GardenPlayer>();
            if (ownerPlayer == null) return;

            // If this dedicated level scene already has pre-placed persistent GuardDogs, reset & initialize them
            if (scenePlacedDogs.Count > 0)
            {
                for (int i = 0; i < scenePlacedDogs.Count; i++)
                {
                    GardenDog d = scenePlacedDogs[i];
                    if (d == null) continue;
                    TeleportCharacter(d.transform, sceneDogStartPositions[i], d.transform.rotation);
                    d.detectionRadius = cfg.dogDetectionRadius;
                    d.moveSpeed = cfg.dogMoveSpeed;
                    d.Initialize(ownerPlayer, aStarGrid);
                }
                return;
            }

            if (cfg.roamingDogCount <= 0 || roamingDogPrefab == null)
                return;

            // 4 orchard quadrant patrol loops
            Vector3[][] quadrantRoutes = new Vector3[][]
            {
                // Dog 1: South-West & West orchard
                new Vector3[] { new Vector3(-18f, 2f, -22f), new Vector3(-34f, 2f, -12f), new Vector3(-18f, 2f, -10f) },
                // Dog 2: South-East & East orchard
                new Vector3[] { new Vector3(18f, 2f, -22f), new Vector3(32f, 2f, -12f), new Vector3(18f, 2f, -10f) },
                // Dog 3: North-West orchard
                new Vector3[] { new Vector3(-18f, 2f, 12f), new Vector3(-34f, 2f, 34f), new Vector3(-12f, 2f, 35f) },
                // Dog 4: North-East orchard
                new Vector3[] { new Vector3(18f, 2f, 12f), new Vector3(32f, 2f, 34f), new Vector3(12f, 2f, 35f) }
            };

            Terrain terrain = Terrain.activeTerrain;
            for (int i = 0; i < Mathf.Min(cfg.roamingDogCount, quadrantRoutes.Length); i++)
            {
                Vector3 spawnPos = quadrantRoutes[i][0];
                if (terrain != null)
                    spawnPos.y = terrain.SampleHeight(spawnPos) + terrain.transform.position.y + 0.1f;

                GardenDog dog = Instantiate(roamingDogPrefab, spawnPos, Quaternion.identity);
                dog.name = $"GuardDog_{i + 1:00}";
                dog.persistentGuard = true;
                dog.detectionRadius = cfg.dogDetectionRadius;
                dog.moveSpeed = cfg.dogMoveSpeed;

                Vector3[] route = new Vector3[quadrantRoutes[i].Length];
                for (int k = 0; k < route.Length; k++)
                {
                    Vector3 wp = quadrantRoutes[i][k];
                    if (terrain != null) wp.y = terrain.SampleHeight(wp) + terrain.transform.position.y;
                    route[k] = wp;
                }
                dog.patrolPoints = route;
                dog.Initialize(ownerPlayer, aStarGrid);
                spawnedRoamingDogs.Add(dog);
            }
        }

        private void ApplyAtmosphereForLevel(OfflineLevelConfig cfg)
        {
            float n = Mathf.Clamp01(cfg.nightFactor);
            if (directionalLight != null)
            {
                directionalLight.intensity = Mathf.Lerp(1.10f, 0.32f, n);
                directionalLight.color = Color.Lerp(new Color(1.0f, 0.90f, 0.72f), new Color(0.55f, 0.68f, 0.95f), n);
                directionalLight.transform.rotation = Quaternion.Euler(Mathf.Lerp(36f, 20f, n), -35f, 0f);
            }
            RenderSettings.ambientIntensity = Mathf.Lerp(0.82f, 0.40f, n);
            RenderSettings.fogColor = Color.Lerp(new Color(0.45f, 0.58f, 0.68f), new Color(0.10f, 0.14f, 0.24f), n);
            RenderSettings.fogDensity = Mathf.Lerp(0.0033f, 0.0055f, n);
        }

        private void TriggerVictory()
        {
            MatchState = CampaignMatchState.Victory;
            Time.timeScale = 0f;
            GameAudioManager.StopMusic(0.5f);
            GameAudioManager.Play2D(GameSoundId.MatchVictory);

            int nextUnlock = Mathf.Min(levels.Length, CurrentLevelIndex + 2);
            if (nextUnlock > UnlockedLevelCount)
            {
                UnlockedLevelCount = nextUnlock;
                PlayerPrefs.SetInt(PrefUnlockedLevelKey, UnlockedLevelCount);
                PlayerPrefs.Save();
            }

            MatchStateChanged?.Invoke(MatchState);
        }

        private void TriggerDefeat(string reason)
        {
            EndReasonText = reason;
            MatchState = CampaignMatchState.Defeat;
            Time.timeScale = 0f;
            GameAudioManager.StopMusic(0.5f);
            GameAudioManager.Play2D(GameSoundId.MatchDefeat);
            MatchStateChanged?.Invoke(MatchState);
        }

        private static void TeleportCharacter(Transform t, Vector3 pos, Quaternion rot)
        {
            CharacterController cc = t.GetComponent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            t.position = pos;
            t.rotation = rot;
            if (cc != null) cc.enabled = wasEnabled;
        }

        // =========================================================================
        // CAMPAIGN UI (Level Select, Top Objective Bar, Alerts, Win/Lose)
        // =========================================================================
        private void EnsureStyles()
        {
            if (solidTex == null)
            {
                solidTex = new Texture2D(1, 1);
                solidTex.SetPixel(0, 0, Color.white);
                solidTex.Apply();
            }

            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 24,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                titleStyle.normal.textColor = new Color(1f, 0.88f, 0.38f);
            }

            if (subtitleStyle == null)
            {
                subtitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                subtitleStyle.normal.textColor = Color.white;
            }

            if (bodyStyle == null)
            {
                bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    richText = true
                };
                bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.96f);
            }

            if (badgeStyle == null)
            {
                badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    richText = true
                };
                badgeStyle.normal.textColor = Color.white;
            }

            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
            }

            if (alertStyle == null)
            {
                alertStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                alertStyle.normal.textColor = new Color(1f, 0.3f, 0.25f);
            }
        }

        private void OnGUI()
        {
            if (useUGUI && activeUGUI != null)
                return;

            EnsureStyles();

            if (MatchState == CampaignMatchState.Playing)
            {
                DrawTopObjectiveBar();
                DrawAlertBanner();
                DrawTopRightMenuButton();
                return;
            }

            // Dim background for menus
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.05f, 0.08f, 0.72f));

            if (MatchState == CampaignMatchState.LevelSelect) DrawLevelSelectUI();
            else if (MatchState == CampaignMatchState.Paused) DrawPauseUI();
            else if (MatchState == CampaignMatchState.Victory) DrawResultUI(true);
            else if (MatchState == CampaignMatchState.Defeat) DrawResultUI(false);
        }

        private void DrawTopObjectiveBar()
        {
            OfflineLevelConfig cfg = CurrentConfig;
            if (cfg == null) return;

            float w = 440f;
            float h = 58f;
            Rect r = new Rect((Screen.width - w) * 0.5f, 12f, w, h);
            DrawRect(r, new Color(0.07f, 0.09f, 0.14f, 0.85f));

            int delivered = thiefCart != null ? thiefCart.TotalMangoes : 0;
            int mins = Mathf.FloorToInt(TimeRemaining / 60f);
            int secs = Mathf.FloorToInt(TimeRemaining % 60f);
            string timeColor = TimeRemaining <= 30f ? "#FF5555" : "#FFE066";

            GUI.Label(new Rect(r.x, r.y + 4f, r.width, 24f),
                $"MÀN {cfg.levelNumber}/10: <color=#FFD966>{cfg.levelName}</color>", subtitleStyle);
            int carryCap = thiefInventory != null && thiefInventory.capacity > 0
                ? thiefInventory.capacity
                : OfflineLevelConfig.GetDefaultCarryLimit(cfg.levelNumber);
            GUI.Label(new Rect(r.x, r.y + 28f, r.width, 24f),
                $"Mục tiêu: <b><color=#7CFC88>{delivered}/{cfg.targetMangoes}</color></b>  |  Túi tối đa: <b><color=#FFD966>{carryCap}</color></b>  |  Giờ: <b><color={timeColor}>{mins:00}:{secs:00}</color></b>",
                bodyStyle);
        }

        private void DrawAlertBanner()
        {
            bool watchtowerAlert = Time.time - WatchtowerAlert.LastGlobalAlertTime < 2.8f;
            bool trapAlarm = Time.time - GardenTrap.LastGlobalAlarmTime < 3.5f;
            bool ownerSees = ownerPerception != null && ownerPerception.CanSeeThief;

            if (!watchtowerAlert && !trapAlarm && !ownerSees) return;

            string msg = trapAlarm
                ? "⚠ BẠN ĐÃ KÍCH HOẠT BẪY BÁO ĐỘNG! CHỦ VƯỜN ĐANG CHẠY TỚI!"
                : watchtowerAlert
                    ? "⚠ BỊ ĐÈN CHÒI CANH CHIẾU TRÚNG! CHỦ VƯỜN ĐANG CHẠY TỚI!"
                    : "⚠ CHỦ VƯỜN ĐÃ PHÁT HIỆN BẠN! MAU CHẠY HOẶC NÚP BỤI!";

            float w = 560f;
            Rect r = new Rect((Screen.width - w) * 0.5f, 78f, w, 34f);
            DrawRect(r, new Color(0.35f, 0.04f, 0.04f, 0.86f));
            GUI.Label(r, msg, alertStyle);
        }

        private void DrawTopRightMenuButton()
        {
            if (GUI.Button(new Rect(Screen.width - 146f, 14f, 130f, 34f), "Màn chơi [ESC]", buttonStyle))
                PauseGame();
        }

        private void DrawLevelSelectUI()
        {
            float w = Mathf.Min(880f, Screen.width - 40f);
            float h = Mathf.Min(540f, Screen.height - 40f);
            Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(panel, new Color(0.08f, 0.11f, 0.16f, 0.95f));

            GUI.Label(new Rect(panel.x, panel.y + 14f, panel.width, 34f), "CHIẾN DỊCH TRỘM XOÀI OFFLINE (10 MÀN)", titleStyle);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 48f, panel.width - 40f, 24f),
                "Chọn màn chơi bên dưới. Độ khó tăng dần từ Chủ vườn tuần tra → Chòi canh đèn rọi → Chó canh vườn!",
                bodyStyle);

            int cols = 5;
            float pad = 12f;
            float cardW = (panel.width - 40f - pad * (cols - 1)) / cols;
            float cardH = 165f;
            float startX = panel.x + 20f;
            float startY = panel.y + 84f;

            for (int i = 0; i < levels.Length; i++)
            {
                OfflineLevelConfig cfg = levels[i];
                int row = i / cols;
                int col = i % cols;
                Rect card = new Rect(startX + col * (cardW + pad), startY + row * (cardH + pad), cardW, cardH);

                bool unlocked = (i + 1) <= UnlockedLevelCount;
                DrawRect(card, unlocked ? new Color(0.14f, 0.20f, 0.28f, 0.96f) : new Color(0.10f, 0.11f, 0.14f, 0.85f));

                GUI.Label(new Rect(card.x + 6f, card.y + 8f, card.width - 12f, 22f),
                    $"<b>MÀN {cfg.levelNumber}</b>", subtitleStyle);
                GUI.Label(new Rect(card.x + 6f, card.y + 30f, card.width - 12f, 34f),
                    $"<color=#FFD966>{cfg.levelName}</color>", badgeStyle);
                int cardCarry = cfg.maxCarryMangoes > 0 ? cfg.maxCarryMangoes : OfflineLevelConfig.GetDefaultCarryLimit(cfg.levelNumber);
                GUI.Label(new Rect(card.x + 6f, card.y + 66f, card.width - 12f, 52f),
                    $"Xoài: <b>{cfg.targetMangoes}</b> (túi <b>{cardCarry}</b>) | {Mathf.RoundToInt(cfg.timeLimitSeconds)}s\nTháp: <b>{cfg.activeWatchtowers}</b> | Chó: <b>{cfg.roamingDogCount}</b>",
                    badgeStyle);

                GUI.enabled = unlocked;
                if (GUI.Button(new Rect(card.x + 12f, card.y + card.height - 40f, card.width - 24f, 30f),
                    unlocked ? "Chơi" : "Chưa mở", buttonStyle))
                {
                    LoadOrStartLevel(i);
                }
                GUI.enabled = true;
            }

            // Bottom utility bar: Unlock All for testing
            float btnY = panel.y + panel.height - 46f;
            if (UnlockedLevelCount < levels.Length)
            {
                if (GUI.Button(new Rect(panel.x + 20f, btnY, 210f, 32f), "Mở khóa cả 10 màn (Test)", buttonStyle))
                {
                    UnlockedLevelCount = levels.Length;
                    PlayerPrefs.SetInt(PrefUnlockedLevelKey, UnlockedLevelCount);
                    PlayerPrefs.Save();
                }
            }
            if (GUI.Button(new Rect(panel.x + panel.width - 350f, btnY, 156f, 32f), "Về Menu chính", buttonStyle))
            {
                ReturnToMainMenu();
            }
            if (GUI.Button(new Rect(panel.x + panel.width - 180f, btnY, 160f, 32f), "Tiếp tục màn này", buttonStyle))
            {
                ResumeGame();
            }
        }

        private void DrawPauseUI()
        {
            OfflineLevelConfig cfg = CurrentConfig;
            Rect panel = new Rect((Screen.width - 380f) * 0.5f, (Screen.height - 304f) * 0.5f, 380f, 304f);
            DrawRect(panel, new Color(0.08f, 0.11f, 0.16f, 0.95f));

            GUI.Label(new Rect(panel.x, panel.y + 18f, panel.width, 32f),
                cfg != null ? $"TẠM DỪNG — MÀN {cfg.levelNumber}" : "TẠM DỪNG", titleStyle);
            if (cfg != null)
                GUI.Label(new Rect(panel.x + 20f, panel.y + 54f, panel.width - 40f, 44f), cfg.description, bodyStyle);

            if (GUI.Button(new Rect(panel.x + 60f, panel.y + 112f, 260f, 36f), "Tiếp tục chơi", buttonStyle))
                ResumeGame();
            if (GUI.Button(new Rect(panel.x + 60f, panel.y + 156f, 260f, 36f), "Chơi lại màn này", buttonStyle))
                StartLevel(CurrentLevelIndex);
            if (GUI.Button(new Rect(panel.x + 60f, panel.y + 200f, 260f, 36f), "Về bảng chọn 10 màn", buttonStyle))
                OpenLevelSelect();
            if (GUI.Button(new Rect(panel.x + 60f, panel.y + 244f, 260f, 36f), "Về Menu chính", buttonStyle))
                ReturnToMainMenu();
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(mainMenuSceneName))
                MangoHeist.UI.MangoSceneTransition.LoadScene(mainMenuSceneName);
        }

        private void DrawResultUI(bool victory)
        {
            OfflineLevelConfig cfg = CurrentConfig;
            Rect panel = new Rect((Screen.width - 440f) * 0.5f, (Screen.height - 290f) * 0.5f, 440f, 290f);
            DrawRect(panel, new Color(0.08f, 0.11f, 0.16f, 0.96f));

            GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 36f),
                victory ? $"HOÀN THÀNH MÀN {cfg.levelNumber}!" : $"THẤT BẠI — MÀN {cfg.levelNumber}", titleStyle);

            int delivered = thiefCart != null ? thiefCart.TotalMangoes : 0;
            string detail = victory
                ? $"Bạn đã giao đủ <b>{delivered}/{cfg.targetMangoes}</b> quả xoài!\nThời gian còn lại: <b>{Mathf.CeilToInt(TimeRemaining)}s</b>"
                : $"{EndReasonText}\nXoài đã giao: <b>{delivered}/{cfg.targetMangoes}</b>";
            GUI.Label(new Rect(panel.x + 24f, panel.y + 68f, panel.width - 48f, 64f), detail, bodyStyle);

            float y = panel.y + 148f;
            if (victory && CurrentLevelIndex + 1 < levels.Length)
            {
                if (GUI.Button(new Rect(panel.x + 70f, y, 300f, 38f), $"Qua Màn {CurrentLevelIndex + 2} →", buttonStyle))
                    LoadOrStartLevel(CurrentLevelIndex + 1);
                y += 46f;
            }
            if (GUI.Button(new Rect(panel.x + 70f, y, 300f, 36f), victory ? "Chơi lại màn này" : "Thử lại màn này", buttonStyle))
                StartLevel(CurrentLevelIndex);
            y += 44f;
            if (GUI.Button(new Rect(panel.x + 70f, y, 300f, 34f), "Bảng chọn 10 màn", buttonStyle))
                OpenLevelSelect();
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, solidTex);
            GUI.color = prev;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (solidTex != null) Destroy(solidTex);
        }
    }
}
