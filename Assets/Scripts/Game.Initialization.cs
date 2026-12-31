using UnityEngine;
using UnityEngine.Assertions;

public static partial class Game {
    
    static void InitGame() {
        SettingsState settingsState = LoadSettings();
        InitSettings(settingsState);

        GameState gameState = LoadGameState(GetGameStateSavePath(), out bool gameStateLoadFailed);
        persistentFlags = gameState?.persistentFlags ?? default;
        
        camera.defaultPPU = camera.pixelPerfect.assetsPPU;
        if (ScreenIsSmall) { // On Steamdeck lets zoom the camera in a bit more
            camera.defaultPPU = Mathf.RoundToInt(camera.defaultPPU * 1.3f);    
        }
        
        SetDeathWipe(1f, 1f); // Start fully covered, the raid enter sequence fades it out

        InitPlatform();
        InitInput();
        InitSettingsControlsPage();
        InitResources();
        InitDropPoolPity(gameState);
        InitAudio();
        InitMusic();
        DemonEyeTween.Init();
        InitDemonEye();
        InitButtonCallbacks();
        InitPauseMenu();
        InitEnemies();
        config.enemyColors.SetShaderGlobals();
        InitEntityPools();
        InitBlood();
        InitGameStates();
        InitMenuNavigation();
        InitHotBar();
        
        InitInventories(gameState);
        InitEntities(gameState);
        InitMaps(gameState);
        InitQuests(gameState);
        InitHideout(gameState);
        InitTutorial();
        
        InitUI();
        
        // Done last so the tutorial can't clear the player inventory after it's loaded
        LoadTestingInventoryFromSettings();

        bool createInitialSaveFile = gameState == null;
        if (createInitialSaveFile) {
            SaveGameState();
        }

        if (gameStateLoadFailed && gameState == null) {
            ui.messagePopup.Show("Your save couldn't be loaded, so a new game was started.", "OK", null, null);
        }
    }

    static void InitEntities(GameState gameState) { 
        entities.player = MakePlayer();
        InitPlayerState(player, gameState);
    }

    static void InitEntityPools() {
        entityPools.itemDrop = CreateEntityPool<Entity>(prefabs.itemDrop, 20, null);
        entityPools.bloodDrop = CreateEntityPool<Entity>(prefabs.bloodDrop, 10, null);
        entityPools.projectile = CreateEntityPool<Projectile>(prefabs.baseProjectile, 20, OnSpawnProjectile);
        entityPools.boneShatterProjectile = CreateEntityPool<Projectile>(prefabs.boneShatterProjectile, 20, OnSpawnProjectile);
        entityPools.gooProjectile = CreateEntityPool<Projectile>(prefabs.gooProjectile, 20, OnSpawnProjectile);
        entityPools.sulfurBossTwirlProjectile = CreateEntityPool<Projectile>(prefabs.sulfurBossTwirlProjectile, 5, OnSpawnProjectile);
        entityPools.smallFireballProjectile = CreateEntityPool<Projectile>(prefabs.smallFireballProjectile, 5, OnSpawnProjectile);
        entityPools.fireBossProjectile = CreateEntityPool<Projectile>(prefabs.firebossProjectile, 5, OnSpawnProjectile);
        entityPools.fireEmberProjectile = CreateEntityPool<Projectile>(prefabs.fireEmberProjectile, 5, OnSpawnProjectile);
        entityPools.piercingShotProjectile = CreateEntityPool<Projectile>(prefabs.piercingProjectile, 20, OnSpawnProjectile);
        entityPools.cannonProjectile = CreateEntityPool<Projectile>(prefabs.cannonProjectile, 10, OnSpawnProjectile);
        entityPools.soulProjectile = CreateEntityPool<Projectile>(prefabs.soulProjectile, 40, OnSpawnProjectile);
        
        entityPools.meteor = CreateEntityPool<Entity>(prefabs.meteor, 2, null);
        entityPools.poisonDebuff = CreateEntityPool<Entity>(prefabs.poisonDebuff, 10, null);
        entityPools.explosion = CreateEntityPool<Entity>(prefabs.explosion, 5, null);
        entityPools.projectileImpact = CreateEntityPool<Entity>(prefabs.projectileImpact, 20, null);
        entityPools.teleportIn = CreateEntityPool<Entity>(prefabs.teleportIn, 20, null);
        entityPools.teleportOut = CreateEntityPool<Entity>(prefabs.teleportOut, 20, null);
        entityPools.expressExitPortal = CreateEntityPool<Entity>(prefabs.expressExitPortal, 1, null);
        entityPools.bloodSplatter = CreateEntityPool<Entity>(prefabs.bloodSplatter, 20, null);
        entityPools.largeBloodSplatter = CreateEntityPool<Entity>(prefabs.largeBloodSplatter, 20, null);
        entityPools.runSmoke = CreateEntityPool<Entity>(prefabs.runSmoke, 5, null);
        entityPools.damageNumber = CreateEntityPool<Entity>(prefabs.damageNumber, 20, null);
        entityPools.forgeExplosion = CreateEntityPool<Entity>(prefabs.forgeExplosion, 1, null);
        entityPools.forgeDust = CreateEntityPool<Entity>(prefabs.forgeDust, 5, null);
        entityPools.upgradeFractureParticles = CreateEntityPool<Entity>(prefabs.upgradeFractureParticles, 5, null);
        entityPools.blast = CreateEntityPool<Entity>(prefabs.blast, 5, null);
        entityPools.poisonPool = CreateEntityPool<Hazard>(prefabs.poisonPool, 5, OnSpawnHazard);
        entityPools.poisonCloud = CreateEntityPool<Entity>(prefabs.poisonCloud, 3, null);
        entityPools.poisonCloudBurst = CreateEntityPool<Entity>(prefabs.poisonCloudBurst, 20, null);
        entityPools.lootReveal = CreateEntityPool<Entity>(prefabs.lootReveal, 1, null);
        entityPools.notification = CreateEntityPool<Entity>(prefabs.notification, 2, null);
        entityPools.eyeUpgradeReveal = CreateEntityPool<Entity>(prefabs.eyeUpgradeReveal, 1, null);
        entityPools.altarSoulSwirl = CreateEntityPool<Entity>(prefabs.altarSoulSwirl, 1, null);
        entityPools.attackCircle = CreateEntityPool<Entity>(prefabs.attackCircle, 10, null);
        entityPools.meteorExplosion = CreateEntityPool<Entity>(prefabs.meteorExplosion, 4, null);
        entityPools.muzzleFlash = CreateEntityPool<Entity>(prefabs.muzzleFlash, 10, null);
        entityPools.shockwave = CreateEntityPool<Entity>(prefabs.shockwave, 5, null);
        entityPools.shadow = CreateEntityPool<Entity>(prefabs.shadow, 40, null);
        entityPools.soulDrop = CreateEntityPool<SoulDrop>(prefabs.soulDrop, 40, null);
    }

    static void InitGameStates() {
        states.gameStateMachine = new();
        var gameStateMachine = states.gameStateMachine;
        
        states.mainMenu = gameStateMachine.CreateState(enter: OnMainMenuStateEnter, exit: OnMainMenuStateExit);
        states.settingsMenu = gameStateMachine.CreateState(enter: ShowSettingsMenuUI, exit: CloseSettingsMenuUI);
        states.hideout = gameStateMachine.CreateState(update: OnHideoutStateUpdate, lateUpdate: OnHideoutStateLateUpdate, enter: OnHideoutStateEnter, exit: OnHideoutStateExit);
        states.mapSelection = gameStateMachine.CreateState(update: OnMapSelectionUpdate, lateUpdate: OnMapSelectionLateUpdate, enter: OnMapSelectionEnter, exit: OnMapSelectionExit);
        states.raid = gameStateMachine.CreateState(update: OnRaidStateUpdate, fixedUpdate: OnRaidStateFixedUpdate, lateUpdate: OnRaidStateLateUpdate, enter: OnRaidStateEnter, exit: OnRaidStateExit);
        states.gameOver = gameStateMachine.CreateState(enter: OnGameOverEnter, exit: OnGameOverExit);
        states.earlyExit = gameStateMachine.CreateState(enter: OnEarlyExitEnter, exit: OnEarlyExitExit);
        states.winExit = gameStateMachine.CreateState(enter: OnWinExitEnter, exit: OnWinExitExit);
        
        states.raid.To(states.gameOver).When(() => player.health <= 0);
    }

    static void InitButtonCallbacks() {
        mainMenu.playButton.AddListener(() => {
            if (InTutorialSlaughterMap) {
                LoadMapAsync(config.tutorialSlaughterMap);
                return;
            }
            // After the tutorial raid the trader sends you to the hideout first
            if (InTutorialBeforeFirstHideoutVisit) return;
            State destination = InTutorialFirstForge ? states.hideout : states.mapSelection;
            states.gameStateMachine.SetStateIfNotCurrent(destination);
        });
        
        mainMenu.hideoutButton.AddListener(() => {
            states.gameStateMachine.SetStateIfNotCurrent(states.hideout);
        });
        
        mainMenu.settingsButton.AddListener(() => {
            states.gameStateMachine.SetStateIfNotCurrent(states.settingsMenu);
        });
        
        mainMenu.exitButton.AddListener(() => {
            ui.messagePopup.Show("Are you sure you would like to exit?", "Yes", "No", onYes: QuitGame);
        });

        mainMenu.discordButton.onClick.AddListener(() => Application.OpenURL(discordInviteUrl));

        settings.audioToggle.AddListener(() => ShowSettingsPage(settings.audioParent));
        settings.displayToggle.AddListener(() => ShowSettingsPage(settings.displayParent));
        settings.gameToggle.AddListener(() => ShowSettingsPage(settings.gameParent));
        settings.controlsToggle.AddListener(() => ShowSettingsPage(settings.controlsParent));
        
        ui.menuBackButton.AddListener(() => OnBackPressed());

        settings.backButton.AddListener(() => OnBackPressed());
        settings.applyChangesButton.AddListener(ApplySettings);
        settings.resetPageButton.AddListener(OnResetPagePressed);
        
        hideoutTabs.characterButton.AddListener(() => {
            ToggleHideoutPanels(playerPanel.panel, stashPanel.panel);
            QuickFadeInHideout();
            ToggleSlimPlayerPanel(false);
        });
        
        hideoutTabs.eyeForgeButton.AddListener(() => {
            ToggleHideoutPanels(playerPanel.panel, eyeForgePanel.panel, stashPanel.panel);
            QuickFadeInHideout();
            ToggleSlimPlayerPanel(true);
        });
        
        hideoutTabs.traderButton.AddListener(() => {
            ToggleHideoutPanels(traderPanel.panel, transactionPanel.panel, stashPanel.panel);
            QuickFadeInHideout();
            if (!InTutorial) { // The trader is already talking to us, don't make it talk over itself
                TriggerTraderShopDialogue(TraderShopDialogueType.Greeting); 
            }
        });
        
        hideoutTabs.questsButton.AddListener(() => {
            ToggleHideoutPanels(questsPanel.panel);
            QuickFadeInHideout();
            RefreshQuestDisplays();
        });
        
        hideoutTabs.skillsButton.AddListener(() => {
            ToggleHideoutPanels(skillsPanel.panel.rectTransform, skillsPanel.playerStatsPanel.rectTransform);
            QuickFadeInHideout();
        });

        SkillLevelUpRow hasteRow = skillsPanel.panel.hasteSkillRow;
        hasteRow.levelUpButton.AddListener(() => OnSkillLevelUpButtonPressed(hasteRow, skillUpgradePaths.haste, player.state.hasteSkillLevel));
        
        SkillLevelUpRow intellectRow = skillsPanel.panel.intellectSkillRow;
        intellectRow.levelUpButton.AddListener(() => OnSkillLevelUpButtonPressed(intellectRow, skillUpgradePaths.intellect, player.state.intellectSkillLevel));
        
        SkillLevelUpRow lifeBloodRow = skillsPanel.panel.lifeBloodSkillRow;
        lifeBloodRow.levelUpButton.AddListener(() => OnSkillLevelUpButtonPressed(lifeBloodRow, skillUpgradePaths.lifeBlood, player.state.lifeBloodSkillLevel));
        
        SkillLevelUpRow strengthRow = skillsPanel.panel.strengthSkillRow;
        strengthRow.levelUpButton.AddListener(() => OnSkillLevelUpButtonPressed(strengthRow, skillUpgradePaths.strength, player.state.strengthSkillLevel));

        eyeForgePanel.forgeToggle.AddListener(OnPentagramForgeTogglePressed);
        eyeForgePanel.levelUpToggle.AddListener(OnPentagramLevelUpTogglePressed);
        eyeForgePanel.forgeButton.AddListener(OnForgeButtonPressed);
        eyeForgePanel.levelUpButton.AddListener(OnLevelUpPentagramPressed);
        
        transactionPanel.transaction.buyToggle.AddListener(OnBuyTogglePressed);
        transactionPanel.transaction.sellToggle.AddListener(OnSellTogglePressed);
        transactionPanel.transaction.sellButton.AddListener(OnSellButtonPressed);
        transactionPanel.transaction.moneyPurchaseButton.AddListener(OnMoneyPurchaseButtonPressed);
        transactionPanel.transaction.barterPurchaseButton.AddListener(OnBarterPurchaseButtonPressed);
        
        playerPanel.transferToStashButton.AddListener(() => {
            playerPanel.transferToStashButton.KeepPressed();
            TransferPlayerInventoryToStash(() => {
                persistentFlags &= ~GameData.PersistentFlags.ShowStashTransferButton;
                playerPanel.transferToStashButton.StopKeepPressed();
                playerPanel.transferToStashButton.gameObject.SetActive(false);
            });
        });

        for (int i = 0; i < mapPanels.mapSelectionPanel.selectors.Length; i++) {
            ButtonFeel mapSelectionButton = mapPanels.mapSelectionPanel.selectors[i].selectionButton;
            MapData map = config.maps[i];
            mapSelectionButton.AddListener(() => ShowMapConfirmationUI(map));
        }
        
        mapPanels.confirmationPanel.teleportButton.AddListener(() => {
            LoadMapAsync(mapPanels.confirmationPanel.selectedMap);
        });

        // Game is static, so it can't be the target of an inspector event
        traderPanel.shopTextTypewriter.onCharacterVisible.AddListener(_ => PlayTypewritterCharacterShowSound());
        ui.openingDialogueTypewriter.onCharacterVisible.AddListener(_ => PlayTypewritterCharacterShowSound());
        ui.traderTutorialTypewriter.onCharacterVisible.AddListener(_ => PlayTypewritterCharacterShowSound());
    }

    static void InitHotBar() {
        hotBar.quickUseActions = new() {
            inputs.quickUse1, 
            inputs.quickUse2, 
            inputs.quickUse3, 
            inputs.quickUse4,
        };
        hotBar.slotUIs = ui.hotBarParent.GetComponentsInChildren<InventorySlotUI>();
        Assert.IsTrue(hotBar.slotUIs.Length == playerQuickUseSize, "Make sure to match hot bar inventory UIs count with quick use count");
    }
    
}
