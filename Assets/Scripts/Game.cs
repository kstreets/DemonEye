using System;
using PrimeTween;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using static GameData;
using Random = UnityEngine.Random;
using Vector3 = UnityEngine.Vector3;
using EffectsIndicies = Game.Entity.EffectsIndicies;

[AutoStaticsCleanup]
public static partial class Game {

    public static GameRunner runner;
    
    public static Config config;
    public static DropPools dropPools;
    public static Prefabs prefabs;
    public static ItemTypes itemTypes;
    public static Quests quests;
    public static ItemRefs itemRefs;
    public static SkillUpgradePaths skillUpgradePaths;
    public static GameData.Camera camera;
    public static Blood blood;
    public static Curves curves;
    public static UI ui;
    public static InputPrompts inputPrompts;
    public static PlayerInfo playerInfo;
    public static RaidInfo raidInfo;
    public static BossBar bossBar;
    public static MainMenu mainMenu;
    public static PauseMenu pauseMenu;
    public static HideoutTabs hideoutTabs;
    public static PlayerPanel playerPanel;
    public static StashPanel stashPanel;
    public static EyeForgePanel eyeForgePanel;
    public static EyeForgeDetailsPanel eyeForgeDetailsPanel;
    public static TraderPanel traderPanel;
    public static GameData.TransactionPanel transactionPanel;
    public static MapPanels mapPanels;
    public static QuestsPanel questsPanel;
    public static GameData.SkillsPanel skillsPanel;
    public static Audio audio;
    public static Music music;
    public static Settings settings;
    
    public static Inputs inputs = new();
    public static EntityPools entityPools = new();
    public static States states = new();
    public static Entities entities = new();
    public static GameData.Resources res = new();
    public static DemonEye demonEye = new();
    public static Trinkets trinkets = new();
    public static RaidFreeze raidFreeze = new();
    public static CurrentGamingSession curSession = new();
    public static CurrentRaid curRaid = new();
    public static Inventories inventories = new();
    public static HotBar hotBar = new();
    public static PerFrameData thisFrame = new();
    public static ControllerNavigation controllNav = new();
    public static Tutorial tutorial = new();
    public static Cutscene cutscene = new();
    public static AnimationSequences sequences = new();

    public static HideoutState hideoutState;
    public static PersistentFlags persistentFlags;

    public static void OnApplicationQuit() {
        SetDeathWipe(0f, 0f);
        ClearDamageVignette();
        ShutdownInput(); // Before the platform, since Steam Input has to shut down before Steam
        ShutdownPlatform();
    }
    
    public static void Start() {
        InitGame();
    }

    public static void Update() {
        UpdatePlatform();
        UpdateInput();
        UpdateMenuNavigation(); // !
        states.gameStateMachine.Tick();
        UpdateTutorial(); // !
        UpdateDialogue();
        DemonEyeTween.Update();
        UpdateCameraShake();
        UpdateCharacterTint();
        UpdatePositionalVolumes();
        UpdateMenuMusic();
        UpdateQuests(); // !
        UpdateInputPrompts();
        UpdateSettings();
        CheckForScreenSizeChange();
        UpdateCursorStyle();
        FlushBloodStamps();
        UpdateGlobalShaders();
        ClearPerFrameData();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!RaidFrozen) {
            if (Mouse.current != null && Mouse.current.middleButton.isPressed) {
                Time.timeScale = 4f;
            }
            else {
                Time.timeScale = 1f;
            }
        }
        
        if (Keyboard.current.slashKey.wasPressedThisFrame) {
            for (int i = entities.enemies.Count - 1; i >= 0; i--) {
                DestroyEntity(entities.enemies[i]);
                entities.enemies.RemoveAt(i);
            }
            spawnManager.spawnTimeIndex = int.MaxValue;
            spawnManager.timeInCurPhase = 9999999f;
            spawnManager.startNextWaveDelay = 0f;
        }
#endif
        
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        UpdateDebugOverlayToggle();
        UpdateTrailerUIToggle();
        UpdateTrailerForgeMontage();
#endif
    }
    
    public static void FixedUpdate() {
        states.gameStateMachine.Tick(StateMachine.UpdateMode.FixedUpdate);
    }

    public static void LateUpdate() {
        states.gameStateMachine.Tick(StateMachine.UpdateMode.LateUpdate);
    }

    static void UpdateTimers() {
        curRaid.data.interactions.discoverItemTimer.Tick();
    }

    static void ClearPerFrameData() {
        thisFrame.flags = FrameFlags.None;
        thisFrame.enemyKillCount.Clear();
        thisFrame.critStreaks.Clear();
        thisFrame.data.Reset();
    }

    static void OnMainMenuStateEnter() {
        Cursor.visible = ShowCursorInMenus;
        ShowMainMenuUI();
        OnMenuMusicEnter();
    }

    static void OnMainMenuStateExit() {
        CloseMainMenuUI();
    }

    static void OnHideoutStateEnter() {
        ShowHideoutUI();
        SuppressInventoryPopup();
        RefreshSkillsPanel();
        UpdateHideoutNotifiers();
        // Make the pentagram default to crafting mode
        eyeForgePanel.toggleButtonGroup.ManualyToggle(eyeForgePanel.forgeToggle);
        TutorialOnHideoutEnter();
    }

    static void OnHideoutStateExit() {
        CloseHideoutUI();
        SaveGameState();
    }

    static void OnHideoutStateUpdate() {
        UpdateHideoutNotifiers();
        UpdateInventory();
        UpdateUIHints();
        UpdateTransactionUI();
        UpdateForgeState();
        UpdateForgeInfoPanel();
        RefreshAllInventoryDisplays();
        UpdateGraySlots();
        UpdateForgePanel();
    }

    static void OnHideoutStateLateUpdate() {
        UpdatePlayerPanelUI();
        UpdateDragAndDropItemToCursor();
        UpdateCurrencyNumbers();
    }

    static void OnMapSelectionEnter() {
        ShowMapSelectionUI();
        SuppressInventoryPopup();
        PlayPendingMapUnlockBurns();
    }

    static void OnMapSelectionExit() {
        CloseMapSelectionUI();
    }

    static void OnMapSelectionUpdate() {
        CheckForHotBarInteractions();
        UpdateInventory();
        RefreshAllInventoryDisplays();
    }

    static void OnMapSelectionLateUpdate() {
        UpdatePlayerPanelUI();
        UpdateDragAndDropItemToCursor();
    }

    static void OnRaidStateEnter() {
        InitRaid();
        DemonEyeOnRaidEnter();
        OnMenuMusicExit();
        StopMusic(MusicOption.Smooth);
    }

    static void OnRaidStateExit() {
        ResumeRaid();
        DeinitPlayer();
        ClosePlayerInventory();
        CloseLootInventory();
        HideInventoryItemPopup();
        HideInteractionPopup();
        HideHint();
        CloseRaidUI();
        StopAllAudioClips();
        TraderOnExitRaid();
        DestroyAllProjectiles();
        DestroyAllHazards();
    }

    static void OnRaidStateUpdate() {
        if (!OnTutorialIntroMap) UpdateRaidState(); // No waves until the intro portal is taken
        UpdateMapGrid();
        UpdateTimers();
        CheckForInteractions();
        UpdateTutorialTooltips();
        CheckForHotBarInteractions();
        UpdateInventory();
        UpdatePlayer();
        UpdateProjectiles();
        UpdateHazards();
        if (!OnTutorialIntroMap) UpdateSpawnManager();
        UpdateEnemies();
        UpdateSoulDrops();
        RefreshAllInventoryDisplays();
        UpdateGameplayMusic();
        CheckForExitPortalCutscene();
    }

    static void OnRaidStateFixedUpdate() {
        FixedUpdateEnemies();
    }

    static void OnRaidStateLateUpdate() {
        UpdateInRaidUI();
        UpdatePlayerPanelUI();
        UpdateHotBarUI();
        UpdateDragAndDropItemToCursor();
        UpdateCurrencyNumbers();
    }

    static void OnEarlyExitEnter() {
        if (curRaid.data.raidCutscene.tutorialExitCutscenePlayed) {
            persistentFlags |= PersistentFlags.DidTutorialExtraction;
        }
        FlagStashTransferButtonIfPocketsHaveItems();
        BankRaidSouls();
        SaveGameState();
        AnimateEarlyExitSequence(() => states.gameStateMachine.SetStateIfNotCurrent(states.mainMenu));
        StopMusic(MusicOption.Fast); // Needs to be after animation sequence because it stops all tweens
    }

    static void FlagStashTransferButtonIfPocketsHaveItems() {
        if (GetInventoryItemCountInRange(inventories.player, playerStorageRange) > 0) {
            persistentFlags |= PersistentFlags.ShowStashTransferButton;
        }
    }

    static void OnEarlyExitExit() {
        DeinitRaid();
    }

    static void OnWinExitEnter() {
        var maps = config.maps;
        int nextMapIndex = maps.IndexOf(curRaid.map) + 1;
        bool unlockNextMap = maps.IndexInRange(nextMapIndex) && !maps[nextMapIndex].state.isUnlocked && !maps[nextMapIndex].comingSoon;
        if (unlockNextMap) {
            maps[nextMapIndex].state.isUnlocked = true;
            maps[nextMapIndex].state.unlockRevealPending = true;
        }
        
        persistentFlags |= PersistentFlags.DidTutorialExtraction;
        FlagStashTransferButtonIfPocketsHaveItems();
        BankRaidSouls();
        SaveGameState();
        AnimateGameWinSequence(() => states.gameStateMachine.SetStateIfNotCurrent(states.mainMenu));
    }

    static void OnWinExitExit() {
        DeinitRaid();
    }

    static void OnGameOverEnter() {
        InventorySlot eyeSlot = inventories.player.slots[0];
        ItemInstance keptEye = curRaid.tutorialSlaughterMapInstance ? null : eyeSlot.itemInstance; // The tutorial's death takes the eye
        EyeUpgrade brokenUpgrade = keptEye == null ? null : BreakRandomRune(keptEye);
        
        ClearInventory(inventories.player);
        eyeSlot.itemInstance = keptEye;
        CheckForEquipmentChange(); // Re-equips the eye without its broken rune
        persistentFlags &= ~PersistentFlags.ShowStashTransferButton; // Nothing left to transfer
        SaveGameState();
        AnimateGameOverSequence(brokenUpgrade, () => states.gameStateMachine.SetStateIfNotCurrent(states.mainMenu)); 
        StopMusic(MusicOption.Fast); // Needs to be after animation sequence because it stops all tweens
        PlayAudioClip(audio.deathStingerClip);
    }

    static void OnGameOverExit() {
        // Pooled entities would otherwise come back without physics
        foreach (Entity entity in entities.all) {
            if (entity.rigidbody) {
                entity.rigidbody.simulated = true;
            }
        }
        RemovePoisonedEffect(player); // Kept through the death animation, removed before the level entities are destroyed
        player.health = FullPlayerHealth();
        DeinitRaid();
    }
    
    public enum RaidState { None, InitialWaves, FinalWave, PostFinalWave, BossFight }

    static void InitRaid() {
        curRaid.state = RaidState.None;
        curRaid.data.Reset();
        curRaid.teleportingInPositions.Clear();
        
        curSession.raidsEntered++;
        
        Cursor.visible = false;

        SetDeathWipe(0f, 0f);
        ClearDamageVignette();
        curRaid.mapInstance.gameObject.SetActive(true);

        player.position = RandomPlayerSpawnPos();
        player.gameObject.SetActive(false);
        WarpCameraToPlayer();
        
        ShowRaidUI();
        InitMapGrid();
        InitRaidBlood();
        CreateDropPoolsForMap(curRaid.map);
        InitSpawnManager(curRaid.map.spawning);
        if (curRaid.skipToBossFight) {
            curRaid.skipToBossFight = false;
            EndAllWaves(spawnManager);
        }
        if (OnTutorialIntroMap) {
            HideRaidMapUI();
            curRaid.mapInstance.GetComponentInChildren<Portal>().Init(); // The intro map's only portal, placed in the scene
        }
        else {
            SpawnInitialExitPortals(curRaid.mapInstance.exitPortalsParent, curRaid.map.exitPortalsCount);
        }
        SpawnMapResources(curRaid.mapInstance.resourceParent); // After portals since some resources depend on which portals spawned
        InitTutorialTooltips();
        AnimateRaidEnterSequence();

        PlayAudioClip(audio.ambientClip, Vector2.zero, loop: true);
        thisFrame.flags |= FrameFlags.PostInitRaid;
    }

    static void WarpCameraToPlayer() {
        Vector3 cameraWarpTarget = new(player.position.x, player.position.y, camera.cinemachine.transform.position.z);
        camera.cinemachine.ForceCameraPosition(cameraWarpTarget, Quaternion.identity);
        // Resets the lookahead, which would otherwise read the jump as the player moving really fast and swing the camera around
        camera.cinemachine.PreviousStateIsValid = false;
        // Cinemachine only moves the main camera in its LateUpdate, until then on screen checks would use where it was before
        Transform mainCameraTrans = camera.main.transform;
        mainCameraTrans.position = new(player.position.x, player.position.y, mainCameraTrans.position.z);
        camera.cinemachine.Follow = player.trans;
    }

    static Vector2 RandomPlayerSpawnPos() {
        Transform spawnPositions = curRaid.mapInstance.spawnPositionsParent;
        return spawnPositions.GetChild(Random.Range(0, spawnPositions.childCount)).position;
    }

    static void SwapToMapInstance(MapInstance mapInstance) {
        DeinitMapGrid();
        curRaid.mapInstance.gameObject.SetActive(false);
        ClearRaidEntities();

        curRaid.mapInstance = mapInstance;
        curRaid.mapInstance.gameObject.SetActive(true);
        InitTutorialTooltips();
    }

    static void EnterBossMap() {
        SwapToMapInstance(curRaid.bossMapInstance);
        player.position = curRaid.mapInstance.playerSpawn.position;
        
        WarpCameraToPlayer();
        InitMapGrid();
        InitRaidBlood();
        HideRaidMapUI();
        PlayerOnBossMapEnter();
    }

    static bool BossFightPending => curRaid.map.bossFight && !curRaid.mapInstance.isBossMap;

    static void UpdateRaidState() {
        RaidState prevState = curRaid.state;
        
        if (spawnManager.BeforeLastWave) {
            curRaid.state = RaidState.InitialWaves;
        }
        else if (!spawnManager.FinishedSpawningThisWave || entities.enemies.Count > 0 || spawnManager.SwarmPending) {
            curRaid.state = spawnManager.OnBossWave ? RaidState.BossFight : RaidState.FinalWave;
        }
        else {
            curRaid.state = RaidState.PostFinalWave;
        }

        curRaid.stateSwitchedThisFrame = prevState != curRaid.state;
        
        if (InTutorialSlaughterMap) {
            // The tutorial doesn't let on that its waves end
        }
        else if (curRaid.stateSwitchedThisFrame && curRaid.state == RaidState.FinalWave) {
            PlayAudioClip(audio.finalWaveStingerClip, player.position, cannotInterrupt: true);
        }
        else if (spawnManager.waveStartedThisFrame) {
            PlayAudioClip(audio.nextWaveStingerClip, player.position, cannotInterrupt: true);
        }
        
        if (!curRaid.stateSwitchedThisFrame) return;

        if (curRaid.state == RaidState.PostFinalWave && BossFightPending) {
            AnimateBossMapTeleportSequence();
            return;
        }
        
        if (curRaid.state == RaidState.PostFinalWave) {
            Tween.Delay(0.25f, static () => {
                AnimateLargeRaidText(ColorText("Map Cleared!", config.styles.increaseDescColor), 1.8f);
                if (curRaid.mapInstance.isBossMap) return; // The boss opened the exit portal when it died
                bool spawnedOk = SpawnFinalExitPortal();
                if (!spawnedOk) { // This is a fail safe incase we couldn't spawn the final portal
                    states.gameStateMachine.SetState(states.winExit);
                }
            });
        }
    }

    static void DeinitRaid() {
        DeinitMapGrid();
        ClearRaidBlood();
        ClearRaidEntities();
        UnloadCurrentMapAsync();
    }
    
    static void ClearRaidEntities() {
        entities.boss = null;
        entities.enemies.Clear();
        ClearRangedAttackManager();
        
        entities.projectiles.Clear();
        entities.soulTrackingProjectiles.Clear();
        entities.hazards.Clear();
        entities.soulDrops.Clear();
        DestroyEntities(EntityLifetime.Level);
    }

    // *******************************
    // Animation Sequences
    // *******************************
    
    public class AnimationSequences {
        public Sequence raidEnterSequence;
        public Sequence mapTeleportSequence;
    }
    
    static int ZoomedInCameraPPU => Mathf.RoundToInt(camera.defaultPPU * 1.6f);

    static Tween TweenCameraZoomOutOnArrival() {
        return Tween.Custom(ZoomedInCameraPPU, camera.defaultPPU, 0.25f, ease: Ease.OutQuad, onValueChange: static val => {
            camera.pixelPerfect.assetsPPU = (int)val;
        });
    }

    static void AnimateRaidEnterSequence() {
        PausePlayer();
        camera.pixelPerfect.assetsPPU = ZoomedInCameraPPU;
            
        Sequence sequence = sequences.raidEnterSequence = Sequence.Create();
            
        SetDeathWipe(1f, 1f);
        sequence.Chain(TweenDeathWipeAlpha(1f, 0f, 0.5f, Ease.InCubic));
            
        sequence.ChainDelay(0.25f);

        sequence.ChainCallback(() => {
            Entity inTeleportEntity = SpawnEntityOneShot(entityPools.teleportIn, OffsetY(player.position, -0.05f), Quaternion.identity);
            PlayAudioClip(audio.teleportInClip, inTeleportEntity.position);
        });
            
        sequence.ChainDelay(0.35f);
        sequence.ChainCallback(() => {
            player.gameObject.SetActive(true);
            InitPlayer();
        });
        sequence.Chain(Tween.Scale(player.trans, 0f, 1f, 0.2f, Ease.InOutBack));
            
        sequence.ChainDelay(0.6f);
        sequence.Chain(TweenCameraZoomOutOnArrival());
        sequence.ChainCallback(ResumePlayer);
    }

    // Teleports the player out, swaps maps behind the death wipe, and teleports them back in
    static void ChainMapTeleport(Sequence sequence, Action enterMap, Action onArrive) {
        sequence.ChainCallback(static () => {
            Entity outTeleportFxEntity = SpawnEntityOneShot(entityPools.teleportOut, player.position, Quaternion.identity);
            PlayAudioClip(audio.teleportOutClip, outTeleportFxEntity.position);
            player.gameObject.SetActive(false);
            PausePlayer();
            ClosePlayerInventory();
            CloseLootInventory();
            ShakeCamera(10f, 0.06f, 1f);
        });
        sequence.ChainDelay(0.25f);

        SetDeathWipe(1f, 0f);
        sequence.Chain(TweenDeathWipeAlpha(0f, 1f, 1f, Ease.InCubic));
        sequence.ChainCallback(enterMap);
        sequence.ChainDelay(0.3f);
        sequence.Chain(TweenDeathWipeAlpha(1f, 0f, 1f, Ease.OutCubic));

        sequence.ChainCallback(static () => {
            Entity inTeleportEntity = SpawnEntityOneShot(entityPools.teleportIn, OffsetY(player.position, -0.05f), Quaternion.identity);
            PlayAudioClip(audio.teleportInClip, inTeleportEntity.position);
            ShakeCamera(10f, 0.04f, 0.8f);
        });
        sequence.ChainDelay(0.35f);
        sequence.ChainCallback(() => {
            player.gameObject.SetActive(true);
            onArrive?.Invoke();
        });
        sequence.Chain(Tween.Scale(player.trans, 0f, 1f, 0.2f, Ease.InOutBack));
    }

    static void AnimateBossMapTeleportSequence() {
        TransitionToSong(music.bossIntroMusic, MusicOption.Medium);
        Sequence sequence = sequences.mapTeleportSequence = Sequence.Create();
        sequence.ChainDelay(3f);
        sequence.ChainCallback(static () => {
            ShakeCamera(10f, 0.05f, 1.5f, CameraShake.Ramping.Up);
            EnemyData boss = curRaid.map.bossFight.wave.raidBoss;
            if (boss.bossCallClip) PlayAudioClip(boss.bossCallClip, player.position); // Not every boss has one yet
            PlayAudioClip(audio.bossEnterRumbleClip, player.position);
        });
        sequence.ChainDelay(1.5f);
        ChainMapTeleport(sequence, enterMap: static () => {
            EnterBossMap();
            camera.pixelPerfect.assetsPPU = ZoomedInCameraPPU;
        }, onArrive: static () => {
            // Faces the boss. Facing is rebuilt from these every frame, so setting the sprite's flip alone gets overwritten.
            player.nextIdleDir = 1;
            player.nextIdleAnimHash = PlayerAnimations.idleSide;
            player.spriteRenderer.flipX = false;
            player.animator.Play(PlayerAnimations.idleSide);
        });

        // The cutscene pauses the raid, so the boss can't attack while the camera is away from the player
        const float panTime = 1.2f;
        const float returnTime = 0.8f;
        const float settleTime = 0.25f; // Lets the camera's damping catch up after a pan
        
        sequence.ChainDelay(0.4f);
        sequence.ChainCallback(static () => {
            StartCutscene();
            cutscene.cameraTarget.position = player.position;
            camera.cinemachine.Follow = cutscene.cameraTarget;
        });
        sequence.Chain(Tween.Custom(0f, 1f, panTime, static t => cutscene.cameraTarget.position = Vector3.Lerp(player.position, BossCameraPos(), t), Ease.InOutCubic));
        sequence.ChainDelay(settleTime);

        sequence.ChainCallback(static () => {
            BeginBossFight(curRaid.map.bossFight);
            ShakeCamera(10f, 0.07f, 1.2f);
        });

        sequence.ChainDelay(0.8f);
        sequence.ChainCallback(static () => StartBossMusic(curRaid.map.bossFight.wave.musicIntensity));
        sequence.Chain(Tween.Custom(0f, 1f, returnTime, static t => cutscene.cameraTarget.position = Vector3.Lerp(BossCameraPos(), player.position, t), Ease.InOutCubic));
        
        const float zoomOutTime = 0.35f;
        sequence.Group(
            Sequence.Create()
            .ChainDelay((returnTime - zoomOutTime) / 2f) // Zooms out in the middle of the pan back
            .Chain(Tween.Custom(ZoomedInCameraPPU, camera.defaultPPU, zoomOutTime, ease: Ease.OutQuad, onValueChange: static val => {
                camera.pixelPerfect.assetsPPU = (int)val;
            }))
        );
        
        sequence.ChainDelay(settleTime);
        sequence.ChainCallback(static () => {
            EndCutscene();
            ResumePlayer();
        });

        static Vector3 BossCameraPos() {
            Vector3 pos = curRaid.mapInstance.bossSpawn.position;
            pos.z = player.position.z;
            return pos;
        }
    }

    static void AnimateGameOverSequence(EyeUpgrade brokenUpgrade, Action onCompleteCallback) {
        Tween.StopAll();
        DemonEyeTween.StopAll();
        DismissNotificationsAfterTweensStopped();

        foreach (Entity entity in entities.all) {
            if (entity.rigidbody) {
                entity.rigidbody.linearVelocity = Vector2.zero;
                entity.rigidbody.simulated = false; // Stops overlapping enemies from pushing each other apart, restored in OnGameOverExit
            }
            if (entity.animator) {
                entity.animator.enabled = false;
            }
        }
        
        // We want the player to be infront of the UI, so we move it to the UI layer temporarily
        player.gameObject.layer = LayerMask.NameToLayer("DeathWipe");
        player.spriteRenderer.sortingLayerName = "DeathWipe";

        player.GetEffect(EffectsIndicies.HitFlash).Complete();
        SetSpriteFlash(player, 1f);
        
        SetDeathWipe(0f, 1f);

        Sequence sequence = Sequence.Create();
        // The carried souls are lost, so the counter drains before the wipe covers it
        if (curRaid.data.souls > 0) {
            sequence.Chain(Tween.Custom(playerInfo.soulsCurrencyText, curRaid.data.souls, 0f, 0.6f, ease: Ease.OutQuad, onValueChange: static (text, val) => {
                text.text = Mathf.RoundToInt(val).ToString("N0");
            }));
        }
        sequence.ChainDelay(0.25f);
        sequence.Chain(TweenDeathWipeFill(0f, 1f, 1f, Ease.InOutQuad));
        sequence.ChainCallback(() => {
            player.animator.enabled = true;
            player.animator.Play(PlayerAnimations.death);
        });
        
        sequence.Group(Tween.Custom(1f, 0f, 0.5f, static val => SetSpriteFlash(player, val), Ease.OutExpo));
        
        int initialPPU = camera.pixelPerfect.assetsPPU;
        
        sequence.Group(Tween.Custom(camera.pixelPerfect.assetsPPU, ZoomedInCameraPPU, 0.8f, val => {
            camera.pixelPerfect.assetsPPU = (int)val;
        }, Ease.InOutQuad));

        string deathText = ColorText("YOU DIED", config.styles.decreaseDescColor);
        float raiseTextBy = 0f;
        if (brokenUpgrade) {
            raiseTextBy = 60f; // Keeps the second line above the player's head
            deathText += $"\n<size=50%>{ColorText($"{brokenUpgrade.displayName} broke", config.styles.textColor)}</size>";
        }
        sequence.Group(Tween.Delay(0.25f, () => AnimateLargeRaidText(deathText, 1f, showWhenTrailerUIHidden: true, raiseBy: raiseTextBy)));
        
        sequence.ChainDelay(1f);
        
        ui.animatedBgImage.gameObject.SetActive(true);
        ui.animatedBgImage.color = new(1f, 1f, 1f, 0f);
        sequence.Chain(Tween.Alpha(ui.animatedBgImage, 0f, 1f, 1f, Ease.InCubic, startDelay: 0.5f));

        sequence.Group(Tween.Scale(player.trans, Vector3.zero, 1.5f, Ease.InOutQuint, startDelay: 0.35f));
        
        sequence.OnComplete(() => {
            player.spriteRenderer.sortingLayerName = "Entity";
            player.gameObject.layer = LayerMask.NameToLayer("Player");
            player.trans.localScale = Vector3.one;
            camera.pixelPerfect.assetsPPU = initialPPU;
            onCompleteCallback?.Invoke();
        });
    }

    static void AnimateGameWinSequence(Action onCompleteCallback) {
        Entity outTeleportFxEntity = SpawnEntityOneShot(entityPools.teleportOut, player.position, Quaternion.identity);
        PlayAudioClip(audio.teleportOutClip, outTeleportFxEntity.position);
        player.gameObject.SetActive(false);
        
        Sequence sequence = Sequence.Create();

        int initialPPU = camera.pixelPerfect.assetsPPU;
        sequence.Chain(Tween.Custom(camera.pixelPerfect.assetsPPU, ZoomedInCameraPPU, 0.5f, ease: Ease.InOutQuad, onValueChange: val => {
            camera.pixelPerfect.assetsPPU = (int)val;
        }));
        
        sequence.ChainDelay(0.15f);
        
        SetDeathWipe(1f, 0f);
        sequence.Chain(TweenDeathWipeAlpha(0f, 1f, 0.75f, Ease.InOutQuad));

        ui.animatedBgImage.gameObject.SetActive(true);
        ui.animatedBgImage.color = new(1f, 1f, 1f, 0f);
        sequence.Group(Tween.Alpha(ui.animatedBgImage, 0f, 1f, 1f, Ease.InCubic, startDelay: 0.1f));
        sequence.ChainDelay(0.15f);

        sequence.OnComplete(() => {
            player.gameObject.SetActive(true);
            camera.pixelPerfect.assetsPPU = initialPPU;
            onCompleteCallback?.Invoke();
        });
    }

    static void AnimateEarlyExitSequence(Action onCompleteCallback) {
        Entity outTeleportFxEntity = SpawnEntityOneShot(entityPools.teleportOut, player.position, Quaternion.identity);
        PlayAudioClip(audio.teleportOutClip, outTeleportFxEntity.position);
        player.gameObject.SetActive(false);
        
        Tween.Delay(0.15f, () => PlayAudioClip(audio.extractionMelody, Vector2.zero, cannotInterrupt: true));
        
        Sequence sequence = Sequence.Create();

        int initialPPU = camera.pixelPerfect.assetsPPU;
        sequence.Chain(Tween.Custom(camera.pixelPerfect.assetsPPU, ZoomedInCameraPPU, 0.5f, ease: Ease.InOutQuad, onValueChange: val => {
            camera.pixelPerfect.assetsPPU = (int)val;
        }));
        
        sequence.ChainDelay(0.25f);
        
        SetDeathWipe(1f, 0f);
        sequence.Chain(TweenDeathWipeAlpha(0f, 1f, 0.75f, Ease.InOutQuad));

        sequence.Group(Tween.Delay(0.35f, () => AnimateLargeRaidText(ColorText("SUCCESSFUL EXTRACT", config.styles.increaseDescColor), 3.8f, showWhenTrailerUIHidden: true)));
        
        ui.animatedBgImage.gameObject.SetActive(true);
        ui.animatedBgImage.color = new(1f, 1f, 1f, 0f);
        sequence.Group(Tween.Alpha(ui.animatedBgImage, 0f, 1f, 1f, Ease.InCubic, startDelay: 0.1f));
        sequence.ChainDelay(1.6f);

        sequence.OnComplete(() => {
            player.gameObject.SetActive(true);
            camera.pixelPerfect.assetsPPU = initialPPU;
            onCompleteCallback?.Invoke();
        });
    }

    static Vector2Int lastScreenSize;

    static void CheckForScreenSizeChange() {
        if (lastScreenSize == ScreenSize) return;
        SettingsOnScreenSizeChanged();
        UIOnScreenSizeChanged();
        lastScreenSize = ScreenSize;
    }

}