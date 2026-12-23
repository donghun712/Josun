using System.Collections.Generic;
using Joseon.Core.Flow;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Pooling;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Run;
using Joseon.Gameplay.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Prototype
{
    public sealed class CombatPrototypeController : MonoBehaviour
    {
        [SerializeField] private PrototypeStageData stageData;
        [SerializeField] private PrototypeStageData[] stageOptions;

        private readonly List<EnemyActor> enemies = new List<EnemyActor>(64);
        private readonly List<EnemyProjectile> enemyProjectiles = new List<EnemyProjectile>(32);
        private readonly List<ExperienceGem> activeGems = new List<ExperienceGem>(64);
        private ReusablePool<EnemyActor> enemyPool;
        private ReusablePool<ExperienceGem> gemPool;
        private ReusablePool<EnemyProjectile> enemyProjectilePool;
        private ReusablePool<FieldPickup> fieldPickupPool;
        private Transform player;
        private StageWorld stageWorld;
        public StageWorld World => stageWorld;
        private Health playerHealth;
        public PrototypeColdExposure ColdExposure { get; private set; }
        private PlayerProgression playerProgression;
        private PlayerArsenal playerArsenal;
        private WeaponCollectionRunTracker weaponCollectionTracker;
        private WaveTimeline waveTimeline;
        private bool historicalBlockerPhaseStarted;
        public TutorialBattleProgress TutorialProgress { get; private set; }
        private TimedStageEvent miniBossTrigger;
        private TimedStageEvent secondMiniBossTrigger;
        private bool secondMiniBossEncounterSpawned;
        private readonly List<CollectibleRewardEntry> runCollectibles = new List<CollectibleRewardEntry>();
        private float rewardNoticeUntil;
        private float nextCollectibleSaveAttempt;
        private bool resultSaved;
        private int fieldDuplicateCurrency;
        private readonly FractionalRewardAccumulator fieldCurrencyRewards = new FractionalRewardAccumulator();
        private EnemyActor activeMiniBoss;
        private EnemyActor activeMainBoss;
        private RewardChest activeRewardChest;
        private bool miniBossEncounterSpawned;
        private bool mainBossEncounterSpawned;
        private bool survivalComplete;
        private float nextSpawnStageSeconds;
        private int formationNumber, formationOrdinal;
        public CampaignEncounter Encounter => CampaignEncounter.At(SelectedStageIndex,StageElapsedSeconds);
        public int FormationSpawnCount { get; private set; }
        private bool stageComplete;
        private int kills;
        private RunResult runResult;
        private ProfileSaveData savedProfile;
        private ProfileSaveService profileSaveService;
        private PrototypeSettingsService settingsService;
        private bool hasUsedRevive;
        public bool HasPendingRevive { get; private set; }
        public bool IsShowingStageIntro { get; private set; }
        public string ReviveMessage { get; private set; } = string.Empty;
        private bool isPaused;
        private float reviveNoticeUntil;

        public FieldOrders Orders { get; } = new FieldOrders();
        public int Kills => kills;
        public int EnemyCount => enemies.Count;
        public Health PlayerHealth => playerHealth;
        public PlayerProgression PlayerProgression => playerProgression;
        public PlayerArsenal PlayerArsenal => playerArsenal;
        public bool IsGameOver => playerHealth != null && !playerHealth.IsAlive;
        public bool HasRunResult => runResult != null;
        public RunResult Result => runResult;
        public IReadOnlyList<PrototypeWeaponMetricsData> ResultDamage { get; private set; }
            = System.Array.Empty<PrototypeWeaponMetricsData>();
        public int RunCurrencyReward { get; private set; }
        public bool NewKillRecord { get; private set; }
        public bool NewLevelRecord { get; private set; }
        public int TotalTemporaryCurrency => savedProfile == null ? 0 : savedProfile.TemporaryCurrency;
        public int CollectibleAwardIndex { get; private set; } = -1;
        public IReadOnlyList<CollectibleRewardEntry> RunCollectibles => runCollectibles;
        public int RunDuplicateCurrency { get; private set; }
        public string RewardNotice { get; private set; } = string.Empty;
        public bool IsRewardNoticeVisible => Time.unscaledTime < rewardNoticeUntil;
        public bool HasPendingResultSave => runResult != null && !resultSaved;
        public string SaveErrorMessage { get; private set; } = string.Empty;
        public int MiniBossSpawnCount => (miniBossEncounterSpawned ? 1 : 0) + (secondMiniBossEncounterSpawned ? 1 : 0);
        public int RunFieldCurrency { get; private set; }
        public bool HasUsedRevive => hasUsedRevive;
        public bool IsReviveAvailable => !hasUsedRevive && runResult == null;
        public bool IsReviveNoticeVisible => Time.unscaledTime < reviveNoticeUntil;
        public bool IsPaused => isPaused;
        public bool IsPreparingCombat { get; private set; }
        public int SelectedCharacterIndex => IsBalanceTestStage ? BalanceTestSession.CharacterIndex : savedProfile == null ? 0 : savedProfile.SelectedCharacterIndex;
        public int SelectedStageIndex => IsBalanceTestStage ? 0 : savedProfile == null ? 0 : savedProfile.SelectedStageIndex;
        public string StageId => stageData == null ? string.Empty : stageData.Id.Value;
        public StageEnvironmentData Environment => stageData == null ? null : stageData.Environment;
        public HistoricalScenarioData HistoricalScenario => stageData == null ? null : stageData.HistoricalScenario;
        public bool IsHistoricalTutorial => HistoricalScenario != null;
        public bool IsNavalStage => stageData != null && stageData.IsNavalStage;
        public bool IsBalanceTestStage => stageData != null && stageData.IsBalanceTestStage;
        public int StartingExperienceGranted { get; private set; }
        public string ActiveCharacterName => IsHistoricalTutorial
            ? PrototypeLocalization.Get(HistoricalScenario.HeroNameKey, "이성계")
            : IsNavalStage ? PrototypeLocalization.Get("hero.yisunsin.name", "이순신") : string.Empty;
        public event System.Action<StagePresentationCue, Vector2> PresentationCue;
        public string StartingWeaponId { get; private set; } = string.Empty;
        public bool FullScreen => savedProfile != null && savedProfile.FullScreen;
        public int MasterVolumeStep => savedProfile == null ? 10 : savedProfile.MasterVolumeStep;
        public GameFlowState CurrentFlowState
        {
            get
            {
                if (runResult != null) return GameFlowState.RunResult;
                if (HasPendingRevive) return GameFlowState.ReviveSelection;
                if (IsPreparingCombat || IsShowingStageIntro) return GameFlowState.LoadingRun;
                if (isPaused) return GameFlowState.Paused;
                if (playerProgression != null && playerProgression.IsSelecting)
                    return playerProgression.IsChestRewardSelecting
                        ? GameFlowState.ChestReward
                        : GameFlowState.LevelUpSelection;
                return GameFlowState.Playing;
            }
        }
        public int PooledEnemiesCreated => enemyPool == null ? 0 : enemyPool.TotalCreated;
        public int PooledGemsCreated => gemPool == null ? 0 : gemPool.TotalCreated;
        public int ActiveGems => gemPool == null ? 0 : gemPool.ActiveCount;
        public int AvailableGems => gemPool == null ? 0 : gemPool.AvailableCount;
        public int PooledEnemyProjectilesCreated => enemyProjectilePool == null ? 0 : enemyProjectilePool.TotalCreated;
        public int ActiveEnemyProjectiles => enemyProjectilePool == null ? 0 : enemyProjectilePool.ActiveCount;
        public int PooledFieldPickupsCreated => fieldPickupPool == null ? 0 : fieldPickupPool.TotalCreated;
        public int ActiveFieldPickups => fieldPickupPool == null ? 0 : fieldPickupPool.ActiveCount;
        public float StageElapsedSeconds => TutorialProgress != null ? TutorialProgress.ElapsedSeconds : waveTimeline == null ? 0f : waveTimeline.ElapsedSeconds;
        public float StageRemainingSeconds => TutorialProgress != null ? TutorialProgress.RemainingSurvivalSeconds : waveTimeline == null ? 0f : waveTimeline.RemainingSeconds;
        public int CurrentWaveNumber => waveTimeline == null ? 0 : waveTimeline.CurrentWaveIndex + 1;
        public int WaveCount => waveTimeline == null ? 0 : waveTimeline.WaveCount;
        public string CurrentWaveName => waveTimeline == null
            ? string.Empty
            : IsBalanceTestStage ? PrototypeLocalization.Format("balance.pressure", "테스트 부하 {0}", CurrentWaveNumber) : PrototypeLocalization.Get(
                (TemporaryStageCatalog.IsCampaign(SelectedStageIndex) ? StageId + ".wave." : SelectedStageIndex == 1 ? "wave.tutorial.segment." : "wave.segment.") +
                (waveTimeline.CurrentWaveIndex + 1) + ".name",
                waveTimeline.CurrentSegment.DebugName);
        public bool IsStageComplete => stageComplete;
        public bool IsSurvivalComplete => survivalComplete;
        public bool HasMiniBossSpawned => miniBossEncounterSpawned;
        public bool IsMiniBossAlive => activeMiniBoss != null && activeMiniBoss.Health.IsAlive;
        public string MiniBossName => stageData == null
            ? string.Empty
            : PrototypeLocalization.Get(activeMiniBoss != null ? activeMiniBoss.Definition.NameLocalizationKey : stageData.Wave.MiniBossEvent.Enemy.NameLocalizationKey, stageData.Wave.MiniBossEvent.DebugName);
        public float MiniBossNormalizedHealth => IsMiniBossAlive ? activeMiniBoss.Health.NormalizedHealth : 0f;
        public float MiniBossCurrentHealth => IsMiniBossAlive ? activeMiniBoss.Health.CurrentHealth : 0f;
        public float MiniBossMaxHealth => IsMiniBossAlive ? activeMiniBoss.Health.MaxHealth : 0f;
        public bool HasMainBossSpawned => mainBossEncounterSpawned;
        public bool IsMainBossAlive => activeMainBoss != null && activeMainBoss.Health.IsAlive;
        public BossPatternStyle MainBossPattern => stageData.Wave.MainBossEvent.Enemy.BossPatternStyle;
        public string MainBossName => stageData == null
            ? string.Empty
            : PrototypeLocalization.Get(stageData.Wave.MainBossEvent.Enemy.NameLocalizationKey, stageData.Wave.MainBossEvent.DebugName);
        public float MainBossNormalizedHealth => IsMainBossAlive ? activeMainBoss.Health.NormalizedHealth : 0f;
        public float MainBossCurrentHealth => IsMainBossAlive ? activeMainBoss.Health.CurrentHealth : 0f;
        public float MainBossMaxHealth => IsMainBossAlive ? activeMainBoss.Health.MaxHealth : 0f;
        public bool HasActiveRewardChest => activeRewardChest != null && activeRewardChest.gameObject.activeSelf;
        public RewardChest ActiveRewardChest => activeRewardChest;

        private float previousMaxStep;
        private System.Collections.IEnumerator Start()
        {
#if !UNITY_EDITOR
            // Bound physics catch-up after a presentation stall. Keep normal 50 Hz ticks.
            previousMaxStep = Time.maximumDeltaTime;
            Time.maximumDeltaTime = Mathf.Min(previousMaxStep, 5f * Time.fixedDeltaTime);
#endif
            var covered = PrototypeSceneTransition.IsEnteringCombat;
            IsPreparingCombat = covered;
            var initialScale = Time.timeScale;
            var completed = false;
            if (covered) Time.timeScale = 0f;
            try
            {
                var setup = PrepareCombat(covered, initialScale);
                while (setup.MoveNext()) yield return setup.Current;
                completed = true;
            }
            finally
            {
                IsPreparingCombat = false;
                if (covered && !completed) Time.timeScale = initialScale;
            }
        }

        private System.Collections.IEnumerator PrepareCombat(bool covered, float initialScale)
        {
            EntryTiming.Mark("controller.start");
            if (GetComponent<PrototypeExitDialog>() == null) gameObject.AddComponent<PrototypeExitDialog>();
            enemyPool = new ReusablePool<EnemyActor>(CreateEnemyInstance, ActivateEnemy, DeactivateEnemy);
            gemPool = new ReusablePool<ExperienceGem>(CreateGemInstance, ActivateGem, DeactivateGem);
            enemyProjectilePool = new ReusablePool<EnemyProjectile>(
                CreateEnemyProjectileInstance,
                ActivateEnemyProjectile,
                DeactivateEnemyProjectile);
            fieldPickupPool = new ReusablePool<FieldPickup>(CreateFieldPickupInstance, ActivateFieldPickup, DeactivateFieldPickup);
            profileSaveService = ProfileSaveService.CreateDefault();
            settingsService = new PrototypeSettingsService(profileSaveService);
            try
            {
                savedProfile = profileSaveService.Load();
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Temporary profile could not be loaded: " + exception.Message, this);
                savedProfile = new ProfileSaveData();
            }
            if (stageOptions != null && stageOptions.Length > 0)
            {
                var stageIndex = Mathf.Clamp(savedProfile.SelectedStageIndex, 0, stageOptions.Length - 1);
                if (stageOptions[stageIndex] != null) stageData = stageOptions[stageIndex];
            }
            if (BalanceTestSession.Active) stageData = BalanceTestSession.Stage;
            if (stageData == null || !stageData.IsConfigured)
            {
                Debug.LogError("Combat prototype requires a configured PrototypeStageData asset.", this);
                enabled = false;
                if (covered) Time.timeScale = initialScale;
                yield break;
            }
            EntryTiming.Mark("stage-audio.begin");
            GetComponent<PrototypeAmbientAudio>()?.ConfigureForStage(Environment, IsNavalStage);
            EntryTiming.Mark("stage-audio.end");
            waveTimeline = stageData.Wave.CreateTimeline();
            var firstWaveArt = covered && !IsNavalStage
                ? StartCoroutine(EnemyAnimationCatalog.WarmInitialUnits(this, stageData, waveTimeline.CurrentSegment)) : null;
            if (covered)
            {
                var requests = IsNavalStage ? NavalArtCatalog.LoadSheetsAsync() :
                    PlayerAnimationCatalog.LoadSheetsAsync(TemporaryCharacterCatalog.Get(IsHistoricalTutorial ? 0 : SelectedCharacterIndex));
                yield return null;
                foreach (var request in requests) if (!request.isDone) yield return request;
            }
            if (IsNavalStage) NavalArtCatalog.Prewarm();
            if (IsHistoricalTutorial)
                TutorialProgress = new TutorialBattleProgress(HistoricalScenario.SurvivalSeconds, HistoricalScenario.RequiredBlockerKills);
            EntryTiming.Mark("naval-art.end");
            if (covered && IsNavalStage) yield return null;
            stageWorld = gameObject.AddComponent<StageWorld>();
            stageWorld.Initialize(Environment);
            miniBossTrigger = new TimedStageEvent(stageData.Wave.MiniBossEvent.TriggerSeconds);
            if (stageData.Wave.SecondMiniBossEvent.IsConfigured)
                secondMiniBossTrigger = new TimedStageEvent(stageData.Wave.SecondMiniBossEvent.TriggerSeconds);
            EntryTiming.Mark("player.begin");
            DecorativeLoad.Reset();
            var actorSetup = CreatePlayer();
            var slice = Time.realtimeSinceStartupAsDouble;
            while (actorSetup.MoveNext())
            {
                if (!covered || Time.realtimeSinceStartupAsDouble - slice < .006) continue;
                yield return null;
                slice = Time.realtimeSinceStartupAsDouble;
            }
            if (covered && !IsNavalStage)
                StartCoroutine(PrototypeItemIcons.WarmStartingIcons(playerProgression));
            EntryTiming.Mark("player.end");
            // Subscribe after scripted tutorial/naval loadouts, never to the developer test stage.
            if (!IsBalanceTestStage && !IsHistoricalTutorial && SelectedStageIndex != 1)
            {
                weaponCollectionTracker = player.gameObject.AddComponent<WeaponCollectionRunTracker>();
                weaponCollectionTracker.Initialize(playerArsenal, profileSaveService);
                weaponCollectionTracker.Saved += OnWeaponCollectionSaved;
            }
            SpriteDepthVisual.SetFocus(player);
            // Finish terrain/solid geometry before the first enemy spawn or playable frame.
            if (covered) yield return null;
            EntryTiming.Mark("arena.begin");
            var arena = GetComponent<PrototypeArenaPresentation>();
            if (arena != null)
            {
                var terrain = arena.PrepareTerrain(Environment);
                slice = Time.realtimeSinceStartupAsDouble;
                while (terrain.MoveNext())
                {
                    if (!covered || Time.realtimeSinceStartupAsDouble - slice < .006) continue;
                    yield return null;
                    slice = Time.realtimeSinceStartupAsDouble;
                }
            }
            EntryTiming.Mark("arena.end");
            if (covered) yield return null;
            ColdExposure = gameObject.AddComponent<PrototypeColdExposure>();
            ColdExposure.Initialize(Environment, stageWorld.Traversal, playerHealth, player.GetComponent<PlayerMotor>());
            gameObject.AddComponent<QualityWorldAtmosphere>().Initialize(Environment, player, IsNavalStage);
            if (!IsNavalStage) GroundedActorVisual.Configure(player.gameObject, 1.15f);
            stageWorld.SetTarget(player);
            playerHealth.Died += OnPlayerDied;
            Health.AnyDamaged += RecordFatalHit;
            playerHealth.AutomaticallyRevived += OnPhoenixRevived;
            var cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
            cameraFollow.SetTarget(player);
            if (IsNavalStage) Camera.main.orthographicSize = 9.5f;
            if (Environment != null && !Environment.IsRepeating) cameraFollow.SetBounds(Environment.BackgroundBounds);
            else cameraFollow.SetUnbounded();

            if (firstWaveArt != null) yield return firstWaveArt;
            EntryTiming.Mark("initial-enemies.begin");
            var spawnSliceStart = Time.realtimeSinceStartupAsDouble;
            for (var i = 0; i < stageData.Wave.InitialEnemyCount; i++)
            {
                if (covered && i > 0 && Time.realtimeSinceStartupAsDouble - spawnSliceStart >= .003)
                {
                    yield return null;
                    spawnSliceStart = Time.realtimeSinceStartupAsDouble;
                }
                EntryTiming.Mark("initial-unit.begin");
                SpawnEnemy(
                    i * Mathf.PI * 2f / stageData.Wave.InitialEnemyCount,
                    stageData.Wave.MinimumSpawnDistance + i % 3,
                    waveTimeline.CurrentSegment,
                    IsHistoricalTutorial ? HistoricalScenario.Pursuer : waveTimeline.CurrentSegment.EnemyWeights != null && waveTimeline.CurrentSegment.EnemyWeights.Length > 0
                        ? ChooseEnemyData() : stageData.EnemyPool[i % stageData.EnemyPool.Length]);
                EntryTiming.Mark("initial-unit.end");
            }

            EntryTiming.Mark("initial-enemies.end");
            nextSpawnStageSeconds = 1f;
            IsShowingStageIntro = !IsBalanceTestStage && (IsHistoricalTutorial || TemporaryStageCatalog.IsCampaign(SelectedStageIndex) &&
                                  (TemporaryStageCatalog.StageNumber(SelectedStageIndex) == 1 || TemporaryStageCatalog.StageNumber(SelectedStageIndex) == 5));
            // Every new run/restart grants exactly Lv1 -> Lv30 (29 normal selections).
            // This is after character initialization and before the first playable frame.
            if (covered) Time.timeScale = initialScale;
            if (IsBalanceTestStage) StartingExperienceGranted = playerProgression.GrantExperienceToLevel(stageData.StartingLevel);
            if (IsShowingStageIntro) Time.timeScale = 0f;
            EntryTiming.Mark("controller.ready");
            if (covered && !IsHistoricalTutorial && !IsNavalStage && SelectedCharacterIndex == 0)
                StartCoroutine(SaingeomSkinCatalog.PrepareSwordSkins());
            PrototypeSceneTransition.FreezeIncomingCombat();
            PresentationCue?.Invoke(StagePresentationCue.Arrival, player.position);
        }

        public void DismissStageIntro()
        {
            if (!IsShowingStageIntro) return;
            IsShowingStageIntro = false;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (IsPreparingCombat) return;
            if (PrototypeExitDialog.BlocksInput) return;
            if (IsShowingStageIntro)
            {
                var key = Keyboard.current;
                var pad = Gamepad.current;
                if (key != null && key.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame)
                    ReturnToFrontend();
                else if (key != null && key.enterKey.wasPressedThisFrame || pad != null && pad.buttonSouth.wasPressedThisFrame)
                    DismissStageIntro();
                return;
            }
            if (HasPendingRevive)
            {
                var keyboard = Keyboard.current;
                var gamepad = Gamepad.current;
                if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame)) TryPurchaseRevive();
                else if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame)) DeclineRevive();
                return;
            }
            if (runResult != null)
            {
                HandleResultInput();
                return;
            }

            HandlePauseInput();
            if (isPaused) return;

            if (IsGameOver || stageComplete)
            {
                return;
            }

            // deltaTime can retain its old value on the frame Start/selection sets
            // timeScale to zero. Check live state too; startup choices consume no time.
            if (Time.timeScale <= 0f || Time.deltaTime <= 0f || playerProgression.IsSelecting) return;
            ColdExposure?.Advance(Time.deltaTime, CurrentFlowState == GameFlowState.Playing);
            if (IsGameOver || HasPendingRevive || HasRunResult) return;
            DecorativeLoad.Sample(Time.unscaledDeltaTime);
            RecycleDistantEnemies();

            var tick = waveTimeline.Advance(Time.deltaTime);
            if (!IsBalanceTestStage && !IsHistoricalTutorial && !waveTimeline.IsComplete)
            {
                var award = Orders.Tick(SelectedStageIndex, StageElapsedSeconds, Time.deltaTime, player.position,
                    kills, playerHealth.CurrentHealth, ColdExposure?.IsActive == true, ColdExposure?.State?.IsWarming == true);
                if (award > 0) RunFieldCurrency += award;
            }
#if JOSEON_RELEASE_DIAGNOSTICS
            if (controlledRosterStarted)
            {
                if (!waveTimeline.IsComplete) RefillControlledRoster();
                else if (!HasMainBossSpawned) TryBeginMainBossPhase();
                return;
            }
#endif
            if (TutorialProgress != null)
            {
                TutorialProgress.Advance(Time.deltaTime);
                if (!historicalBlockerPhaseStarted && TutorialProgress.Phase != TutorialBattlePhase.Pursuit)
                    BeginHistoricalBlockerPhase();
                if (TryCompleteHistoricalTutorial()) return;
            }
            if (!IsHistoricalTutorial && (miniBossTrigger.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds) ||
                !miniBossEncounterSpawned && tick.CurrentSeconds >= stageData.Wave.MiniBossEvent.TriggerSeconds)
                )
            {
                TrySpawnMiniBoss();
            }
            if (!IsHistoricalTutorial && secondMiniBossTrigger != null && (secondMiniBossTrigger.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds) ||
                !secondMiniBossEncounterSpawned && tick.CurrentSeconds >= stageData.Wave.SecondMiniBossEvent.TriggerSeconds))
                TrySpawnMiniBoss(1);

            if (!IsHistoricalTutorial && (tick.CompletedThisTick || !survivalComplete && waveTimeline.RemainingSeconds <= 0f))
            {
                TryBeginMainBossPhase();
                return;
            }

            if (survivalComplete) return;

            for (var i = enemies.Count - 1; i >= 0; i--)
            {
                if (enemies[i] == null)
                {
                    enemies.RemoveAt(i);
                }
            }

            var wave = waveTimeline.CurrentSegment;
            if (enemies.Count >= wave.MaximumAliveEnemies || StageElapsedSeconds < nextSpawnStageSeconds)
            {
                return;
            }

            var encounter = Encounter;
            if (formationNumber != encounter.Number) { formationNumber=encounter.Number; formationOrdinal=0; }
            var ordinal = encounter.Active ? formationOrdinal++ : 0;
            var interval=CampaignEncounter.LateInterval(SelectedStageIndex,CurrentWaveNumber,wave.SpawnInterval,stageData.Wave.Segments[WaveCount-1].SpawnInterval);
            nextSpawnStageSeconds = StageElapsedSeconds + interval * encounter.IntervalFactor(ordinal);
            var beforeCount=enemies.Count;
            SpawnEnemy(
                encounter.Active ? encounter.Angle(ordinal,Random.value) : Random.value * Mathf.PI * 2f,
                Random.Range(stageData.Wave.MinimumSpawnDistance, stageData.Wave.MaximumSpawnDistance),
                wave,
                ChooseEnemyData());
            if(encounter.Active && enemies.Count>beforeCount) FormationSpawnCount++;
        }

        private System.Collections.IEnumerator CreatePlayer()
        {
            var actor = new GameObject("Player");
            actor.transform.position = Vector3.zero;
            var statsProfile = IsBalanceTestStage ? new ProfileSaveData() : savedProfile;
            var selectedCharacter = TemporaryCharacterCatalog.Get(IsHistoricalTutorial || IsNavalStage ? 0 : SelectedCharacterIndex);
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(
                Resources.Load<Sprite>(selectedCharacter.SpriteResourcePath),
                Color.white,
                1.15f,
                10);
            if (!IsNavalStage) PrototypeGroundMarker.ForPlayer(actor);
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            var hullCollider = actor.AddComponent<CircleCollider2D>();
            hullCollider.radius = (IsNavalStage ? .75f : .45f) / Mathf.Max(0.001f, actor.transform.lossyScale.x);
            actor.AddComponent<PlayerInputReader>();
            actor.AddComponent<PlayerFacing>();
            if (IsNavalStage) { actor.AddComponent<NavalShipVisual>().Configure(); hullCollider.radius = .75f; }
            else
            {
                EntryTiming.Mark("player.body");
                yield return null;
                var facingVisual = actor.AddComponent<PlayerSpriteFacingVisual>();
                facingVisual.enabled = false;
                var frames = facingVisual.PrepareCharacter(selectedCharacter);
                while (frames.MoveNext())
                {
                    EntryTiming.Mark("player.motion");
                    yield return null;
                }
                facingVisual.enabled = true;
                actor.AddComponent<PlayerAttackVisual>();
            }
            EntryTiming.Mark("player.visuals");
            yield return null;
            var motor = actor.AddComponent<PlayerMotor>();
            motor.Initialize(stageData.Character.MoveSpeed * (IsNavalStage ? 1f : selectedCharacter.MoveMultiplier) *
                             (1f + statsProfile.MoveSpeedUpgradeLevel * AccountUpgradeCatalog.MoveSpeedPerLevel) *
                             TemporaryCollectibleCatalog.GetMoveMultiplier(statsProfile));
            motor.SetWorld(stageWorld.Traversal);
            playerHealth = actor.AddComponent<Health>();
            playerHealth.Initialize(
                CombatTeam.Player,
                (stageData.Character.MaxHealth + (IsNavalStage ? 0f : selectedCharacter.HealthBonus) +
                 statsProfile.MaxHealthUpgradeLevel * AccountUpgradeCatalog.HealthPerLevel) *
                TemporaryCollectibleCatalog.GetHealthMultiplier(statsProfile),
                0.45f);
            actor.AddComponent<PrototypeDamageFlash>();
            var cosmeticGroup = IsNavalStage ? "character.yisunsin" : IsHistoricalTutorial ? "character.yiseonggye" :
                "character." + new[] { "sword", "spear", "bow", "matchlock" }[selectedCharacter.Index];
            actor.AddComponent<PlayerCosmeticsController>().Initialize(savedProfile, cosmeticGroup);
            if (!IsNavalStage && !IsHistoricalTutorial)
                actor.GetComponent<PlayerSpriteFacingVisual>().UseUnitPalette =
                    string.IsNullOrEmpty(savedProfile.GetSelectedSkin(cosmeticGroup)) ||
                    CosmeticSkinLibrary.Load()?.Selected(savedProfile,cosmeticGroup)?.IsDefault == true;
            EntryTiming.Mark("player.stats-cosmetics");
            yield return null;
            playerArsenal = actor.AddComponent<PlayerArsenal>();
            var startingWeapon = IsNavalStage ? stageData.StartingWeapon : ResolveStartingWeapon(selectedCharacter.StartingWeaponId);
            var selectableWeaponPool = BuildSelectableWeaponPool(startingWeapon);
            StartingWeaponId = startingWeapon.Id.Value;
            playerArsenal.Initialize(startingWeapon, selectableWeaponPool, stageData.EvolutionPool);
            EntryTiming.Mark("player.arsenal");
            playerArsenal.MultiplyAllDamage(
                (IsNavalStage ? 1f : selectedCharacter.AttackMultiplier) *
                (1f + statsProfile.AttackPowerUpgradeLevel * AccountUpgradeCatalog.AttackPowerPerLevel) *
                TemporaryCollectibleCatalog.GetAttackMultiplier(statsProfile));
            playerArsenal.MultiplyAllCooldown(1f / (1f + CollectionBonusCatalog.GetBonus(statsProfile, CollectibleBonusKind.AttackSpeed)));
            playerArsenal.MultiplyAllRange(1f + CollectionBonusCatalog.GetBonus(statsProfile, CollectibleBonusKind.Area));
            playerArsenal.MultiplyAllDuration(1f + CollectionBonusCatalog.GetBonus(statsProfile, CollectibleBonusKind.Duration));
            playerArsenal.MultiplyAllProjectileSpeed(1f + CollectionBonusCatalog.GetBonus(statsProfile, CollectibleBonusKind.ProjectileSpeed));
            playerProgression = actor.AddComponent<PlayerProgression>();
            EntryTiming.Mark("player.bonuses");
            playerProgression.Initialize(
                motor,
                playerArsenal,
                playerHealth,
                stageData.ExperienceCurve.CreateRuntimeCurve(),
                startingWeapon,
                selectableWeaponPool,
                stageData.PassivePool,
                stageData.EvolutionPool);
            if (IsNavalStage) playerProgression.ConfigureNaval(stageData.WeaponPool, stageData.ShipInnateWeapon);
            else if (IsHistoricalTutorial)
            {
                playerProgression.ConfigureHistoricalScenario(HistoricalScenario);
                StartingWeaponId = HistoricalScenario.StartingEvolution.EvolvedWeapon.Id.Value;
            }
            else playerProgression.ConfigureCharacter(selectedCharacter.Index, stageData.PassivePool);
            actor.GetComponent<PlayerCosmeticsController>().Refresh();
            EntryTiming.Mark("player.progression");
            if (SelectedStageIndex == 1 && !IsHistoricalTutorial)
                playerProgression.ConfigureTutorialPreview(startingWeapon, selectableWeaponPool, stageData.PassivePool);
            playerHealth.MultiplyDamageTaken((1f - statsProfile.GetUpgradeLevel(AccountUpgradeType.Defense) * AccountUpgradeCatalog.DefensePerLevel) * TemporaryCollectibleCatalog.GetDamageTakenMultiplier(statsProfile));
            playerProgression.MultiplyExperienceGain((1f + statsProfile.GetUpgradeLevel(AccountUpgradeType.ExperienceGain) * AccountUpgradeCatalog.ExperiencePerLevel) * TemporaryCollectibleCatalog.GetExperienceMultiplier(statsProfile));
            playerProgression.MultiplyPickupRadius((1f + statsProfile.GetUpgradeLevel(AccountUpgradeType.PickupRadius) * AccountUpgradeCatalog.PickupPerLevel) * (1f + CollectionBonusCatalog.GetBonus(statsProfile, CollectibleBonusKind.Magnetism)));
            playerProgression.MultiplyCurrencyGain((1f + statsProfile.GetUpgradeLevel(AccountUpgradeType.CurrencyGain) * AccountUpgradeCatalog.CurrencyPerLevel) * (1f + CollectionBonusCatalog.GetBonus(statsProfile, CollectibleBonusKind.Currency)));
            playerProgression.MultiplyLuck((1f + statsProfile.GetUpgradeLevel(AccountUpgradeType.Luck) * AccountUpgradeCatalog.LuckPerLevel) * TemporaryCollectibleCatalog.GetLuckMultiplier(statsProfile));
            player = actor.transform;
        }

        private WeaponData ResolveStartingWeapon(string contentId)
        {
            if (!IsBalanceTestStage && !WeaponUnlockRules.IsUnlocked(savedProfile, contentId)) return stageData.StartingWeapon;
            if (stageData.StartingWeapon != null && stageData.StartingWeapon.Id.Value == contentId)
                return stageData.StartingWeapon;
            for (var i = 0; i < stageData.WeaponPool.Length; i++)
            {
                var candidate = stageData.WeaponPool[i];
                if (candidate != null && candidate.Id.Value == contentId) return candidate;
            }
            Debug.LogWarning("Temporary character starting weapon was not found: " + contentId, this);
            return stageData.StartingWeapon;
        }

        private WeaponData[] BuildSelectableWeaponPool(WeaponData startingWeapon)
        {
            var result = new List<WeaponData>(stageData.WeaponPool.Length + 1);
            if (stageData.StartingWeapon != null && stageData.StartingWeapon != startingWeapon && (IsBalanceTestStage || WeaponUnlockRules.IsUnlocked(savedProfile, stageData.StartingWeapon.Id.Value)))
                result.Add(stageData.StartingWeapon);
            for (var i = 0; i < stageData.WeaponPool.Length; i++)
            {
                var candidate = stageData.WeaponPool[i];
                if (candidate != null && candidate != startingWeapon && (IsBalanceTestStage || IsNavalStage || WeaponUnlockRules.IsUnlocked(savedProfile, candidate.Id.Value))) result.Add(candidate);
            }
            return result.ToArray();
        }

#if JOSEON_RELEASE_DIAGNOSTICS
        private bool controlledRosterStarted;
        private int controlledSpawnNumber;
        internal void RefillControlledRoster()
        {
            var types = stageData.EnemyPool;
            var target = IsNavalStage ? 29 : 94;
            if (controlledRosterStarted && enemies.Count == target) return;
            var primary = 0;
            for (var i = enemies.Count - 1; i >= 0; i--)
            {
                var enemy = enemies[i];
                if (enemy.Definition == types[0]) primary++;
                else if (enemy.Definition != types[1])
                {
                    enemy.Health.Died -= OnEnemyDied;
                    enemies.RemoveAt(i);
                    enemyPool.Release(enemy);
                }
            }
            controlledRosterStarted = true;
            // Same two authored units, split 2:1. The CPU and GPU still run actual AI, attacks, drops and recycling.
            for (var attempt = 0; enemies.Count < target && attempt < target; attempt++)
            {
                var usePrimary = primary < target - target / 3;
                var n = controlledSpawnNumber++;
                var before = enemies.Count;
                SpawnEnemy(n * 2.399963f, 8 + n % 5, waveTimeline.CurrentSegment, types[usePrimary ? 0 : 1]);
                if (enemies.Count != before && usePrimary) primary++;
            }
        }
        internal string ControlledRosterSignature()
        {
            var primary = 0;
            var secondary = 0;
            foreach (var enemy in enemies)
            {
                if (enemy.Definition == stageData.EnemyPool[0]) primary++;
                else if (enemy.Definition == stageData.EnemyPool[1]) secondary++;
            }
            var target = IsNavalStage ? 29 : 94;
            if (primary != target - target / 3 || secondary != target / 3 || enemies.Count != target) return null;
            return stageData.EnemyPool[0].Id.Value + "=" + primary + "," + stageData.EnemyPool[1].Id.Value + "=" + secondary;
        }
        internal string ControlledPoolCounts() =>
            $"{enemyPool.TotalCreated}/{gemPool.TotalCreated}/{enemyProjectilePool.TotalCreated}/{fieldPickupPool.TotalCreated}";
        internal int StartDenseReleaseSample()
        {
            // Jump only the test clock. Normal spawns, combat AI, pooling and scene teardown run unchanged.
            waveTimeline.Advance(Mathf.Max(0, waveTimeline.RemainingSeconds - 45));
            var wave = waveTimeline.CurrentSegment;
            var count = wave.MaximumAliveEnemies - enemies.Count;
            for (var i = 0; i < count; i++)
                SpawnEnemy(i * Mathf.PI * 2 / count, Random.Range(4f, 8f), wave, ChooseEnemyData());
            return wave.MaximumAliveEnemies;
        }
#endif
        private void SpawnEnemy(float angle, float distance, WaveSegmentData wave, EnemyData data)
        {
            if (IsHistoricalTutorial && data == HistoricalScenario.Pursuer)
            {
                var backward = -player.GetComponent<PlayerFacing>().Direction;
                angle = Mathf.Atan2(backward.y, backward.x) + Random.Range(-.6f, .6f);
            }
            if (!stageWorld.Traversal.TryFindSpawn(player.position, angle, distance, IsNavalStage ? 1f : .85f,
                out var position, Encounter.Active)) return;
            var enemy = enemyPool.Get();
            ConfigureEnemyAppearance(enemy, data, false);
            enemy.transform.position = position;
            enemy.Initialize(
                player,
                data,
                wave.HealthMultiplier,
                wave.SpeedMultiplier * Random.Range(0.9f, 1.1f),
                wave.DamageMultiplier,
                wave.ExperienceMultiplier,
                false,
                false,
                FireEnemyProjectile, FireNavalEnemyProjectile);
            if (IsNavalStage) enemy.FleetController = this;
            ConfigureEnemyWorld(enemy);
            enemy.Health.Died += OnEnemyDied;
            enemies.Add(enemy);
        }

        public bool TrySpawnMiniBoss(int eventIndex = 0)
        {
            if (IsHistoricalTutorial) return false;
            if (stageData == null || player == null || eventIndex < 0 || eventIndex > 1) return false;
            if (eventIndex == 0 ? miniBossEncounterSpawned : secondMiniBossEncounterSpawned) return false;
            var eventData = eventIndex == 0 ? stageData.Wave.MiniBossEvent : stageData.Wave.SecondMiniBossEvent;
            if (!eventData.IsConfigured) return false;
            var angle = Random.value * Mathf.PI * 2f;
            if (!TryResolveSpawnPosition(angle, eventData.SpawnDistance, out var position)) return false;
            var enemy = enemyPool.Get();
            ConfigureEnemyAppearance(enemy, eventData.Enemy, true);
            enemy.transform.position = position;
            enemy.Initialize(
                player,
                eventData.Enemy,
                1f,
                1f,
                1f,
                1f,
                true,
                false,
                FireEnemyProjectile, FireNavalEnemyProjectile);
            enemy.Health.Died += OnEnemyDied;
            enemies.Add(enemy);
            activeMiniBoss = enemy;
            if (eventIndex == 0) miniBossEncounterSpawned = true;
            else secondMiniBossEncounterSpawned = true;
            ConfigureEnemyWorld(enemy);
            PresentationCue?.Invoke(StagePresentationCue.MiniBoss, enemy.transform.position);
            return true;
        }

        public bool TryBeginMainBossPhase()
        {
            if (IsHistoricalTutorial) return false;
            if (mainBossEncounterSpawned || stageData == null || player == null) return false;
            var eventData = stageData.Wave.MainBossEvent;
            if (!TryResolveSpawnPosition(0f, eventData.SpawnDistance, out var position)) return false;
            survivalComplete = true;
            ClearEnemiesForBossPhase();
            ClearEnemyProjectiles();

            var enemy = enemyPool.Get();
            ConfigureEnemyAppearance(enemy, eventData.Enemy, true);
            enemy.transform.position = position;
            enemy.Initialize(player, eventData.Enemy, 1f, 1f, 1f, 1f, false, true, FireEnemyProjectile, FireNavalEnemyProjectile);
            enemy.Health.Died += OnEnemyDied;
            enemies.Add(enemy);
            activeMainBoss = enemy;
            mainBossEncounterSpawned = true;
            ConfigureEnemyWorld(enemy);
            PresentationCue?.Invoke(StagePresentationCue.MainBoss, enemy.transform.position);
            return true;
        }

        private bool TryResolveSpawnPosition(float angle, float distance, out Vector2 position) =>
            stageWorld.Traversal.TryFindSpawn(player.position, angle, distance, IsNavalStage ? 1f : .85f, out position);

        private void ConfigureEnemyWorld(EnemyActor enemy)
        {
            enemy.SetWorld(stageWorld);
            if (Environment != null && !Environment.IsRepeating) enemy.SetArenaBounds(Environment.BattlefieldBounds);
        }

        private void RecycleDistantEnemies()
        {
            if (Environment == null || !Environment.IsRepeating) return;
            for (var i = enemies.Count - 1; i >= 0; i--)
            {
                var enemy = enemies[i];
                if (enemy == null || ((Vector2)enemy.transform.position - (Vector2)player.position).sqrMagnitude < 48f * 48f) continue;
                if (enemy.IsMainBoss || enemy.IsMiniBoss)
                {
                    if (TryResolveSpawnPosition(Mathf.PI, 14f, out var point))
                    { enemy.transform.position = point; enemy.GetComponent<Rigidbody2D>().position = point; }
                    continue; // Preserve boss health, phase, reward, and one-shot event flags.
                }
                enemy.Health.Died -= OnEnemyDied;
                enemies.RemoveAt(i); enemyPool.Release(enemy); // Not a kill; no free drops or score.
            }
        }

        private void OnEnemyDied(Health deadHealth)
        {
            deadHealth.Died -= OnEnemyDied;
            var enemy = deadHealth.GetComponent<EnemyActor>();
            if (HasRunResult || enemy == null || !enemies.Contains(enemy)) return;
            kills++;
            if (historicalBlockerPhaseStarted && enemy.Definition == HistoricalScenario.Blocker)
                TutorialProgress.RecordBlockerKill();
            var defeatedMiniBoss = enemy.IsMiniBoss;
            var defeatedMainBoss = enemy == activeMainBoss;
            if (enemy == activeMiniBoss) activeMiniBoss = null;
            if (defeatedMainBoss) activeMainBoss = null;
            var dropPosition = (Vector3)stageWorld.Traversal.FindOpenPosition(deadHealth.transform.position, 0.5f);
            SpawnExperienceGem(dropPosition, IsHistoricalTutorial && kills == 1
                ? Mathf.Max(enemy.ExperienceValue, playerProgression.RequiredExperience) : enemy.ExperienceValue);
            if (!defeatedMiniBoss && !defeatedMainBoss) TrySpawnFieldPickup(dropPosition);
            if (defeatedMiniBoss) SpawnRewardChest(dropPosition);
            enemies.Remove(enemy);
            enemyPool.Release(enemy);
            if (defeatedMiniBoss && activeMiniBoss == null)
                foreach (var remaining in enemies)
                    if (remaining != null && remaining.IsMiniBoss && remaining.Health.IsAlive) { activeMiniBoss = remaining; break; }
            if (defeatedMainBoss)
            {
                stageComplete = true;
                CompleteRun(RunOutcome.Cleared);
            }
            else if (IsHistoricalTutorial) TryCompleteHistoricalTutorial();
        }

        internal bool RadarThreat(Rect panel, Camera camera)
        {
            if (camera == null || !camera.orthographic) return false;
            var depth = -camera.transform.position.z;
            var lower = camera.ScreenToWorldPoint(new Vector3(panel.xMin-8,Screen.height-panel.yMax-8,depth));
            var upper = camera.ScreenToWorldPoint(new Vector3(panel.xMax+8,Screen.height-panel.yMin+8,depth));
            var center = (lower + upper)*.5f;
            var half = (upper - lower)*.5f;
            float left=center.x-half.x, top=center.y+half.y;
            foreach (var e in enemies)
            {
                if (e == null || !e.gameObject.activeInHierarchy || !e.Health.IsAlive) continue;
                // Pool activation can precede the first rigidbody sync. Match the drawn transform.
                var p=e.transform.position;
                float radius = e.IsMainBoss || e.IsMiniBoss ? (IsNavalStage ? 2.6f : 1.25f) : IsNavalStage ? 1.25f : .6f;
                if (p.x+radius >= left && p.x-radius <= center.x+half.x && p.y-radius <= top && p.y+radius >= center.y-half.y) return true;
                if (!e.IsTelegraphVisible) continue;
                if(e.ShowingVolley)
                {
                    var origin=e.PreviewOrigin;
                    for(int i=0;i<e.PreparedVolley.Count;i++)
                    {
                        var tip=e.PreviewTip(i);
                        if(Mathf.Max(origin.x,tip.x)>=left && Mathf.Min(origin.x,tip.x)<=upper.x &&
                            Mathf.Max(origin.y,tip.y)>=lower.y && Mathf.Min(origin.y,tip.y)<=top) return true;
                    }
                    continue;
                }
                var end=e.WarningEnd;
                if (Mathf.Max(p.x,end.x)+radius>=left && Mathf.Min(p.y,end.y)-radius<=top &&
                    Mathf.Min(p.x,end.x)-radius<=center.x+half.x && Mathf.Max(p.y,end.y)+radius>=center.y-half.y) return true;
            }
            foreach(var shot in enemyProjectiles)
            {
                if(shot==null || !shot.IsActiveShot) continue;
                var p=shot.transform.position;
                if(p.x>=left-.5f && p.x<=center.x+half.x+.5f && p.y<=top+.5f && p.y>=center.y-half.y-.5f) return true;
            }
            return false;
        }

        internal string FatalSource { get; private set; }
        internal ImpactKind FatalImpact { get; private set; }
        private void RecordFatalHit(Health target, DamageRequest request, DamageResult hit)
        {
            if (target != playerHealth || !hit.Killed) return;
            FatalSource = request.SourceId;
            FatalImpact = request.Contact.Kind;
        }

        private void OnPlayerDied(Health deadHealth)
        {
            if (!hasUsedRevive)
            {
                HasPendingRevive = true;
                Time.timeScale = 0f;
                return;
            }

            CompleteRun(RunOutcome.Defeated);
        }
        private void OnPhoenixRevived(Health revivedHealth)
        {
            FatalSource = null;
            FatalImpact = ImpactKind.None;
            ColdExposure?.ResetForRevive();
            ReviveMessage = "봉황 · 부활 · 남은 " + revivedHealth.RevivalCharges + "회";
            reviveNoticeUntil = Time.unscaledTime + 2.5f;
        }

        public bool TryPurchaseRevive()
        {
            if (!HasPendingRevive || hasUsedRevive || playerHealth == null || playerHealth.IsAlive) return false;
            try
            {
                if (!IsBalanceTestStage)
                {
                    if (!new RevivalPurchaseService(profileSaveService).TryPurchase(out var profile))
                    {
                        ReviveMessage = PrototypeLocalization.Get("revive.insufficient", "임시 재화가 부족합니다");
                        return false;
                    }
                    savedProfile = profile;
                }
                playerHealth.Revive(0.5f, 2f, Time.time);
                ReviveMessage = string.Empty;
                FatalSource = null;
                FatalImpact = ImpactKind.None;
                ColdExposure?.ResetForRevive();
                hasUsedRevive = true;
                HasPendingRevive = false;
                isPaused = false;
                Time.timeScale = 1f;
                reviveNoticeUntil = Time.unscaledTime + 2.5f;
                ClearEnemyProjectiles();
                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Revival payment could not be saved: " + exception.Message, this);
                ReviveMessage = PrototypeLocalization.Get("revive.save_failed", "저장 실패 · 재시도하거나 결과로 이동하세요");
                return false;
            }
        }

        public void DeclineRevive()
        {
            if (!HasPendingRevive) return;
            HasPendingRevive = false;
            CompleteRun(RunOutcome.Defeated);
        }

        private void CompleteRun(RunOutcome outcome)
        {
            if (runResult != null) return;
            runResult = new RunResult(
                outcome,
                StageElapsedSeconds,
                kills,
                playerProgression == null ? 1 : playerProgression.Level);
            var telemetry = GetComponent<PrototypeRunTelemetry>();
            if (telemetry != null) ResultDamage = telemetry.ResultWeaponDamage();
            NewKillRecord=!IsBalanceTestStage && savedProfile!=null && runResult.Kills>savedProfile.BestKills;
            NewLevelRecord=!IsBalanceTestStage && savedProfile!=null && runResult.Level>savedProfile.BestLevel;
            TrySaveRunResult();
            PresentationCue?.Invoke(outcome == RunOutcome.Cleared ? StagePresentationCue.Cleared : StagePresentationCue.Defeated, player.position);
            Time.timeScale = 0f;
        }

        public bool TryCompleteHistoricalTutorial()
        {
            if (!IsHistoricalTutorial || HasRunResult || IsShowingStageIntro || IsPaused || HasPendingRevive ||
                playerProgression.IsSelecting || playerHealth == null || !playerHealth.IsAlive ||
                !historicalBlockerPhaseStarted || TutorialProgress.Phase != TutorialBattlePhase.Complete)
                return false;
            stageComplete = true;
            ClearEnemiesForBossPhase();
            ClearEnemyProjectiles();
            CompleteRun(RunOutcome.Cleared);
            return true;
        }

        private void BeginHistoricalBlockerPhase()
        {
            historicalBlockerPhaseStarted = true;
            // Withdraw ALL remaining pursuers, without kills, XP, currency, or collectibles.
            // Release cancels their pending attacks and unregisters them from navigation/crowd queries.
            ClearEnemiesForBossPhase();
            ClearEnemyProjectiles();
            RewardNotice = PrototypeLocalization.Get("tutorial.wihwado.phase_change",
                "추격병이 모두 퇴각했습니다 · 고려 군사 100명을 처치하세요");
            rewardNoticeUntil = Time.unscaledTime + 4f;
            for (var i = 0; i < 10; i++)
                SpawnEnemy(i * Mathf.PI * 2f / 10, stageData.Wave.MinimumSpawnDistance + i % 3,
                    waveTimeline.CurrentSegment, HistoricalScenario.Blocker);
            nextSpawnStageSeconds = StageElapsedSeconds + waveTimeline.CurrentSegment.SpawnInterval;
        }

        public void CopyBossMapMarkers(List<BossMapMarker> destination)
        {
            destination.Clear();
            foreach (var enemy in enemies)
                if (enemy != null && enemy.gameObject.activeInHierarchy && enemy.Health.IsAlive && (enemy.IsMiniBoss || enemy.IsMainBoss))
                    destination.Add(new BossMapMarker(enemy.transform.position, enemy.IsMainBoss));
        }

        public bool TrySaveRunResult()
        {
            if (runResult == null) return false;
            if (resultSaved) return true;
            if (IsBalanceTestStage)
            {
                // No normal run counts, clears, currency, collections, or unlocks.
                RunCurrencyReward = 0;
                resultSaved = true;
                SaveErrorMessage = string.Empty;
                return true;
            }
            try
            {
                if (!FlushWeaponCollection()) return false;
                var record = (profileSaveService ?? ProfileSaveService.CreateDefault()).RecordRun(runResult, RunFieldCurrency,
                    playerProgression == null ? 1f : playerProgression.LuckMultiplier,
                    stageData.ChapterBossReward, stageData.RepresentativeCollectibleId, SelectedStageIndex);
                savedProfile = record.Profile;
                RunCurrencyReward = record.CurrencyReward + fieldDuplicateCurrency;
                CollectibleAwardIndex = record.CollectibleAwardIndex;
                foreach (var reward in record.CollectibleRewards)
                {
                    runCollectibles.Add(reward);
                    RunDuplicateCurrency += reward.Currency;
                }
                resultSaved = true;
                SaveErrorMessage = string.Empty;
                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Temporary profile could not be saved: " + exception.Message, this);
                SaveErrorMessage = PrototypeLocalization.Get("result.save_failed", "저장 실패 · 다시 저장을 눌러 주세요");
                return false;
            }
        }

        private void HandleResultInput()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            var hud = GetComponent<CombatPrototypeHud>();
            if (hud != null)
            {
                if (keyboard?.tabKey.wasPressedThisFrame == true || gamepad?.buttonWest.wasPressedThisFrame == true)
                { hud.ShowingWeaponDamage = !hud.ShowingWeaponDamage; return; }
                if (hud.ShowingWeaponDamage)
                {
                    if (keyboard?.escapeKey.wasPressedThisFrame == true || gamepad?.buttonEast.wasPressedThisFrame == true)
                        hud.ShowingWeaponDamage = false;
                    else if (keyboard?.downArrowKey.wasPressedThisFrame == true || gamepad?.dpad.down.wasPressedThisFrame == true)
                        hud.ScrollWeaponDamage(1);
                    else if (keyboard?.upArrowKey.wasPressedThisFrame == true || gamepad?.dpad.up.wasPressedThisFrame == true)
                        hud.ScrollWeaponDamage(-1);
                    return;
                }
            }
            if (keyboard != null)
            {
                if (CanAdvance && keyboard.enterKey.wasPressedThisFrame) { AdvanceStage(); return; }
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    RestartRun();
                    return;
                }
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.mKey.wasPressedThisFrame)
                {
                    ReturnToFrontend();
                    return;
                }
            }

            if (gamepad == null) return;
            if (gamepad.buttonSouth.wasPressedThisFrame)
            {
                if (CanAdvance) AdvanceStage(); else RestartRun();
            }
            else if (gamepad.buttonEast.wasPressedThisFrame) ReturnToFrontend();
        }

        private void HandlePauseInput()
        {
            if (playerProgression != null && playerProgression.IsSelecting) return;
            var keyboard = Keyboard.current;
            var toggle = keyboard != null &&
                         (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame);
            var gamepad = Gamepad.current;
            toggle |= gamepad != null && gamepad.startButton.wasPressedThisFrame;
            if (toggle) SetPaused(!isPaused);
        }

        public void SetPaused(bool value)
        {
            if (runResult != null || HasPendingRevive || IsShowingStageIntro || isPaused == value) return;
            isPaused = value;
            Time.timeScale = value ? 0f : 1f;
        }

        public void ChangeMasterVolume(int delta)
        {
            if (settingsService == null || savedProfile == null) return;
            ApplyPauseSetting(() => settingsService.SetMasterVolumeStep(savedProfile.MasterVolumeStep + delta));
        }

        public void ToggleFullScreen()
        {
            if (settingsService == null || savedProfile == null) return;
            ApplyPauseSetting(() => settingsService.SetFullScreen(!savedProfile.FullScreen));
        }

        private void ApplyPauseSetting(System.Func<ProfileSaveData> change)
        {
            try { savedProfile = change(); }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Pause settings could not be saved: " + exception.Message, this);
                RewardNotice = PrototypeLocalization.Get("settings.save_failed", "설정 저장 실패 · 다시 시도하세요");
                rewardNoticeUntil = Time.unscaledTime + 3f;
            }
        }

        internal bool CanAdvance => runResult != null && runResult.IsClear && resultSaved &&
            !IsBalanceTestStage && SelectedStageIndex > 0 && SelectedStageIndex + 1 < TemporaryStageCatalog.Count &&
            savedProfile.IsStageUnlocked(SelectedStageIndex + 1);
        internal string AdvanceError { get; private set; }
        internal void AdvanceStage()
        {
            if (!CanAdvance || PrototypeSceneTransition.IsBusy) return;
            try
            {
                new StageSelectionService(profileSaveService).Select(SelectedStageIndex + 1);
                PrototypeSceneTransition.TryLoad("Sandbox_Combat");
            }
            catch (System.Exception exception)
            {
                AdvanceError = PrototypeLocalization.Get("settings.save_failed", "설정 저장 실패 · 다시 시도하세요");
                Debug.LogWarning(exception.Message, this);
            }
        }

        public void RestartRun()
        {
            if (PrototypeSceneTransition.IsBusy) return;
            if (!FlushWeaponCollection()) return;
            if (HasPendingResultSave && !TrySaveRunResult()) return;
            PrototypeSceneTransition.TryLoad("Sandbox_Combat");
        }

        public bool PrepareForQuit()
        {
            HasPendingRevive = false;
            if (runResult == null) CompleteRun(RunOutcome.Defeated);
            return TrySaveRunResult();
        }

        public void ReturnToFrontend()
        {
            if (PrototypeSceneTransition.IsBusy) return;
            if (!FlushWeaponCollection()) return;
            if (HasPendingRevive) { DeclineRevive(); return; }
            if (HasPendingResultSave && !TrySaveRunResult()) return;
            PrototypeSceneTransition.TryLoad("Frontend_Prototype", BalanceTestSession.End);
        }

        private void ClearEnemiesForBossPhase()
        {
            for (var i = enemies.Count - 1; i >= 0; i--)
            {
                var enemy = enemies[i];
                if (enemy == null) continue;
                enemy.Health.Died -= OnEnemyDied;
                enemyPool.Release(enemy);
            }
            enemies.Clear();
            activeMiniBoss = null;
        }

        private void ClearEnemyProjectiles()
        {
            for (var i = enemyProjectiles.Count - 1; i >= 0; i--)
            {
                if (enemyProjectiles[i] != null && enemyProjectiles[i].IsActiveShot) enemyProjectiles[i].Cancel();
            }
        }

        private void SpawnRewardChest(Vector3 position)
        {
            var actor = new GameObject("Temporary Reward Chest");
            actor.transform.SetParent(transform);
            actor.transform.position = position;
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(
                ProductionArtCatalog.Pickup("Pickup_Chest"),
                Color.white,
                0.7f,
                7);
            actor.AddComponent<PrototypePulseVisual>().SetBaseColor(Color.white);
            PrototypeGroundMarker.ForPickup(actor, "Pickup_Chest", 7);
            activeRewardChest = actor.AddComponent<RewardChest>();
            activeRewardChest.Initialize(player, 1.15f, playerProgression.TryBeginChestReward);
        }

        private void SpawnExperienceGem(Vector3 position, int experienceValue)
        {
            var gem = gemPool.Get();
            gem.transform.position = position;
            gem.Initialize(player, playerProgression, experienceValue, ReleaseGem);
            activeGems.Add(gem);
        }

        private void TrySpawnFieldPickup(Vector3 position)
        {
            var rules = CollectibleRewardRules.Active;
            if (!IsBalanceTestStage && rules.ShouldDrop(playerProgression.LuckMultiplier, Random.value))
                SpawnCollectiblePickup(position, rules.RollIndexForChapter(Random.value, TemporaryStageCatalog.Chapter(SelectedStageIndex), savedProfile));
            if (!TemporaryFieldDropSchedule.TryGet(kills, out var type, out var amount)) return;

            var pickup = fieldPickupPool.Get();
            pickup.transform.position = position;
            var visual = pickup.GetComponent<PrototypeVisual>();
            var spriteName = type switch
            {
                FieldPickupType.Healing => "Pickup_Healing",
                FieldPickupType.ExperienceMagnet => "Pickup_Magnet",
                _ => "Pickup_Currency"
            };
            visual.Initialize(ProductionArtCatalog.Pickup(spriteName), Color.white, type == FieldPickupType.Currency ? .22f : .58f, 7);
            PrototypeGroundMarker.ForPickup(pickup.gameObject, spriteName, 7);
            pickup.GetComponent<PrototypePulseVisual>().SetBaseColor(Color.white);
            pickup.Initialize(type, player, playerHealth, amount, AttractAllExperience, AddFieldCurrency, ReleaseFieldPickup);
        }

        public FieldPickup SpawnCollectiblePickup(Vector3 position, int index)
        {
            if (fieldPickupPool == null || player == null || index < 0 || index >= NationalTreasureCatalog.Count) return null;
            var pickup = fieldPickupPool.Get();
            pickup.transform.position = position;
            pickup.GetComponent<PrototypeVisual>().Initialize(ProductionArtCatalog.Pickup("Pickup_Collectible"), Color.white, 0.65f, 8);
            PrototypeGroundMarker.ForPickup(pickup.gameObject, "Pickup_Collectible", 8);
            pickup.GetComponent<PrototypePulseVisual>().SetBaseColor(Color.white);
            pickup.Initialize(FieldPickupType.Collectible, player, playerHealth, 1f, null, null, ReleaseFieldPickup,
                TryCollectFieldCollectible, index);
            return pickup;
        }

        private bool TryCollectFieldCollectible(int index)
        {
            if (IsBalanceTestStage) return true;
            if (runResult != null || Time.unscaledTime < nextCollectibleSaveAttempt) return false;
            try
            {
                var record = profileSaveService.AwardFieldCollectible(index);
                savedProfile = record.Profile;
                runCollectibles.Add(record.Reward);
                RunDuplicateCurrency += record.Reward.Currency;
                fieldDuplicateCurrency += record.Reward.Currency;
                RewardNotice = record.Reward.IsNew
                    ? PrototypeLocalization.Format("reward.new_collectible", "{0} 획득 · 즉시 저장", NationalTreasureCatalog.Get(index).DisplayName)
                    : PrototypeLocalization.Format("reward.duplicate_collectible", "{0} 중복 · 재화 +{1}", NationalTreasureCatalog.Get(index).DisplayName, record.Reward.Currency);
                rewardNoticeUntil = Time.unscaledTime + 3f;
                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Collectible could not be saved: " + exception.Message, this);
                nextCollectibleSaveAttempt = Time.unscaledTime + 2f;
                RewardNotice = PrototypeLocalization.Get("reward.field_save_failed", "수집품 저장 실패 · 잠시 후 다시 획득합니다");
                rewardNoticeUntil = Time.unscaledTime + 3f;
                return false;
            }
        }

        private void AttractAllExperience()
        {
            for (var i = activeGems.Count - 1; i >= 0; i--)
            {
                var gem = activeGems[i];
                if (gem == null || !gem.gameObject.activeSelf) activeGems.RemoveAt(i);
                else gem.ForceAttract();
            }
        }

        private void AddFieldCurrency(int amount)
        {
            if (amount <= 0 || IsBalanceTestStage) return;
            var multiplier = playerProgression == null ? 1f : playerProgression.CurrencyGainMultiplier;
            RunFieldCurrency = checked(RunFieldCurrency + fieldCurrencyRewards.Consume(amount, multiplier));
        }

        private EnemyActor CreateEnemyInstance()
        {
            var actor = new GameObject("Enemy (Pooled)");
            actor.transform.SetParent(transform);
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(new Color(0.88f, 0.25f, 0.2f), new Vector2(0.7f, 0.7f), 5);
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            actor.AddComponent<CircleCollider2D>().radius = 0.42f;
            actor.AddComponent<Health>();
            actor.AddComponent<PrototypeDamageFlash>();
            return actor.AddComponent<EnemyActor>();
        }

        private EnemyProjectile CreateEnemyProjectileInstance()
        {
            var actor = new GameObject("Enemy Projectile (Pooled)");
            actor.transform.SetParent(transform);
            RangedProjectileArt.ApplyArrow(actor.AddComponent<SpriteRenderer>(), true, .1f, .88f, 30006);
            var projectile = actor.AddComponent<EnemyProjectile>();
            enemyProjectiles.Add(projectile);
            return projectile;
        }

        private ExperienceGem CreateGemInstance()
        {
            var actor = new GameObject("Experience Gem (Pooled)");
            actor.transform.SetParent(transform);
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(
                ProductionArtCatalog.Pickup("Pickup_Experience"),
                Color.white,
                0.34f,
                7);
            actor.AddComponent<PrototypePulseVisual>().SetBaseColor(Color.white);
            return actor.AddComponent<ExperienceGem>();
        }

        private FieldPickup CreateFieldPickupInstance()
        {
            var actor = new GameObject("Field Pickup (Pooled)");
            actor.transform.SetParent(transform);
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(Color.white, new Vector2(0.38f, 0.38f), 7);
            actor.AddComponent<PrototypePulseVisual>().SetBaseColor(Color.white);
            return actor.AddComponent<FieldPickup>();
        }

        private static void ActivateEnemy(EnemyActor enemy) { enemy.enabled = true; enemy.gameObject.SetActive(true); }
        private static void DeactivateEnemy(EnemyActor enemy) => enemy.gameObject.SetActive(false);
        private static void ActivateGem(ExperienceGem gem) => gem.gameObject.SetActive(true);
        private static void DeactivateGem(ExperienceGem gem) => gem.gameObject.SetActive(false);
        private static void ActivateEnemyProjectile(EnemyProjectile projectile) => projectile.gameObject.SetActive(true);
        private static void DeactivateEnemyProjectile(EnemyProjectile projectile) => projectile.gameObject.SetActive(false);
        private static void ActivateFieldPickup(FieldPickup pickup) => pickup.gameObject.SetActive(true);
        private static void DeactivateFieldPickup(FieldPickup pickup) => pickup.gameObject.SetActive(false);
        private void ReleaseGem(ExperienceGem gem)
        {
            activeGems.Remove(gem);
            gemPool.Release(gem);
        }
        private void ReleaseFieldPickup(FieldPickup pickup) => fieldPickupPool.Release(pickup);

        private void FireEnemyProjectile(
            Vector2 origin,
            Vector2 direction,
            float damage,
            float speed,
            float lifetime,
            float radius)
        {
            var projectile = enemyProjectilePool.Get();
            projectile.Launch(origin, direction, damage, speed, lifetime, radius, ReleaseEnemyProjectile);
        }
        private void FireNavalEnemyProjectile(EnemyActor sender, Vector2 origin, Vector2 direction, float damage, float speed, float lifetime, float radius)
        {
            var projectile = enemyProjectilePool.Get();
            var cannon = sender.IsMiniBoss || sender.IsMainBoss;
            var shot = cannon ? ImpactKind.Cannon : sender.Definition.Id.Value == "enemy.naval.musket" ? ImpactKind.Matchlock : ImpactKind.Arrow;
            projectile.Launch(origin, direction, damage, speed, lifetime, radius, ReleaseEnemyProjectile, shot);
            if (shot != ImpactKind.Arrow)
            {
                NavalProjectileArt.Apply(projectile.GetComponent<SpriteRenderer>(), true, sender.IsMiniBoss || sender.IsMainBoss ? .34f : .23f);
            }
        }

        private void ReleaseEnemyProjectile(EnemyProjectile projectile) => enemyProjectilePool.Release(projectile);

        private EnemyData ChooseEnemyData()
        {
            if (IsHistoricalTutorial)
                return historicalBlockerPhaseStarted ? HistoricalScenario.Blocker : HistoricalScenario.Pursuer;
            if (waveTimeline.CurrentSegment.EnemyWeights != null && waveTimeline.CurrentSegment.EnemyWeights.Length > 0)
            {
                var weightedEnemy = waveTimeline.CurrentSegment.SelectEnemy(Random.value);
                if (weightedEnemy != null) return weightedEnemy;
            }
            var availableCount = Mathf.Clamp(waveTimeline.CurrentWaveIndex + 1, 1, stageData.EnemyPool.Length);
            return stageData.EnemyPool[Random.Range(0, availableCount)];
        }

        private void ConfigureEnemyAppearance(EnemyActor enemy, EnemyData data, bool useBossSprite)
        {
            if (IsNavalStage)
            {
                var naval = enemy.GetComponent<NavalShipVisual>() ?? enemy.gameObject.AddComponent<NavalShipVisual>();
                naval.Configure(true, useBossSprite, useBossSprite ? (data.PrototypeSize.x > 4 ? 4.5f : 3.5f) : 2.2f);
                enemy.GetComponent<CircleCollider2D>().radius = useBossSprite ? .77f : .6f;
                enemy.GetComponent<PrototypeGroundMarker>()?.SetVisible(false);
                return;
            }
            enemy.GetComponent<PrototypeVisual>().Initialize(
                ProductionArtCatalog.Enemy(data.Behaviour, useBossSprite),
                data.SpriteTint,
                useBossSprite ? Mathf.Clamp(data.PrototypeSize.y, 1.35f, 1.65f) : 1.0f,
                5);
            // Art import scale must not shrink the physical actor to a few pixels.
            enemy.GetComponent<CircleCollider2D>().radius = (useBossSprite ? 0.72f : 0.35f) /
                Mathf.Max(0.001f, enemy.transform.lossyScale.x);
            var marker = enemy.GetComponent<PrototypeGroundMarker>();
            if (marker != null) marker.SetVisible(useBossSprite);
            if (useBossSprite) PrototypeGroundMarker.ForBoss(enemy.gameObject);
        }

        private void OnDestroy()
        {
            if (previousMaxStep > 0f) Time.maximumDeltaTime = previousMaxStep;
            if (weaponCollectionTracker != null) weaponCollectionTracker.Saved -= OnWeaponCollectionSaved;
            Health.AnyDamaged -= RecordFatalHit;
            if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
            if (playerHealth != null) playerHealth.AutomaticallyRevived -= OnPhoenixRevived;
            if (runResult != null || stageComplete || isPaused || HasPendingRevive || IsShowingStageIntro) Time.timeScale = 1f;
        }

        private bool FlushWeaponCollection()
        {
            if (weaponCollectionTracker == null || weaponCollectionTracker.Flush()) return true;
            SaveErrorMessage = PrototypeLocalization.Get("result.save_failed", "저장 실패 · 다시 저장을 눌러 주세요");
            RewardNotice = SaveErrorMessage; rewardNoticeUntil = Time.unscaledTime + 3f;
            return false;
        }

        private void OnWeaponCollectionSaved(ProfileSaveData profile, string id, bool collected)
        {
            savedProfile = profile;
            if (!collected || !WeaponCollectionCatalog.TryGetIndex(id, out var index)) return;
            RewardNotice = PrototypeLocalization.Format("reward.weapon_collected", "무기 도감 등록: {0} · 다음 전투부터 수집 효과 적용", WeaponCollectionCatalog.Get(index).DisplayName);
            rewardNoticeUntil = Time.unscaledTime + 4f;
        }
    }
}
