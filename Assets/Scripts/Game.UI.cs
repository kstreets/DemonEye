using System;
using System.Collections.Generic;
using Febucci.TextAnimatorForUnity;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.TextCore;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public static partial class Game {
    static bool OnCharacterTab => hideoutTabs.toggleGroup.IsSelected(hideoutTabs.characterButton);
    static bool OnEyeForgeTab => hideoutTabs.toggleGroup.IsSelected(hideoutTabs.eyeForgeButton);
    static bool OnTradingTab => hideoutTabs.toggleGroup.IsSelected(hideoutTabs.traderButton);
    static bool OnQuestsTab => hideoutTabs.toggleGroup.IsSelected(hideoutTabs.questsButton);
    static bool ShowingMainMenu => mainMenu.parent.gameObject.activeInHierarchy;
    static bool ShowingPlayerPanel => playerPanel.panel.gameObject.activeInHierarchy;
    static bool ShowingForgeDetailsPanel => eyeForgeDetailsPanel.panel.gameObject.activeInHierarchy;
    static Texture2D shownCursorTexture;

    static void InitUI() {
        ui.bleedingNotifier.gameObject.SetActive(false);
        ui.skillXpBarsGroup.gameObject.SetActive(false);
        Cursor.visible = ShowCursorInMenus;
        SetCursorTexture(config.styles.cursorTexture);

        CloseSettingsMenuUI();
        CloseHideoutUI();
        CloseRaidUI();
        ShowMainMenuUI();
        InitCurrencyNumbers();
        InitUIHints();
        InitInputPrompts();

        ui.levelUpNotification.Init();
        // Its own copy so it doesn't fight the level up notification over the shared burn material
        raidInfo.foundExitPortalStreak.material = new Material(raidInfo.foundExitPortalStreak.material);
        ui.menuBackButton.gameObject.SetActive(false);
        ui.messagePopup.Hide();
        ui.largeRaidTextTypewriter.gameObject.SetActive(false);
        ui.openingDialogueTypewriter.gameObject.SetActive(false);
        ui.traderTutorialDialogueBox.SetActive(false);
        mainMenu.hideoutNotifier.SetActive(false);
        
        ui.screenScalingMaintainers = ui.mainCanvasRectTransform.GetComponentsInChildren<ScreenScalingMaintainer>(includeInactive: true);
        ui.damageNumberFontSize = prefabs.damageNumber.GetComponent<TextMeshProUGUI>().fontSize;
    }

    static void UpdateCursorStyle() {
        bool inRaidGameplay = InRaid && !MenuNavigationNeeded;
        
        bool showClosedEyeCrosshair = Time.time - player.lastShotTime <= 0.035f;
        Texture2D crosshair = showClosedEyeCrosshair ? config.styles.closedEyeCrosshair : config.styles.openEyeCrosshair;
        
        SetCursorTexture(inRaidGameplay && crosshair ? crosshair : config.styles.cursorTexture);
        if (inRaidGameplay) {
            Cursor.visible = !UsingController;
        }

        // The hardware cursor can't follow the stick without warping the mouse, which would switch the input device
        const float controllerCrosshairDistance = 0.6f;
        RawImage controllerCrosshair = ui.controllerCrosshair;
        Vector2 aimDir = Vector2.zero;
        bool showControllerCrosshair = inRaidGameplay && UsingController && TryGetAimDirection(out aimDir);
        if (controllerCrosshair.gameObject.activeSelf != showControllerCrosshair) {
            controllerCrosshair.gameObject.SetActive(showControllerCrosshair);
        }
        if (showControllerCrosshair) {
            controllerCrosshair.texture = crosshair;
            Vector3 crosshairWorldPos = GetPlayerEyePos() + (Vector3)(aimDir * controllerCrosshairDistance);
            controllerCrosshair.rectTransform.position = camera.main.WorldToScreenPoint(crosshairWorldPos);
        }
    }

    static void SetCursorTexture(Texture2D texture) {
        if (texture == shownCursorTexture) return;
        shownCursorTexture = texture;
        // The normal cursor points from its top left corner, the crosshair from its center
        Vector2 hotspot = texture == config.styles.cursorTexture ? Vector2.zero : new(texture.width / 2f, texture.height / 2f);
        Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
    }

    static Sequence mainMenuSequence;

    static void AnimateInMainMenu() {
        if (mainMenuSequence.isAlive) return;
        
        float halfScreenHeight = Screen.height / 2f;
        var logo = mainMenu.logo;
        var playButton = mainMenu.playButton;
        var hideoutButton = mainMenu.hideoutButton;
        var settingsButton = mainMenu.settingsButton;
        var exitButton = mainMenu.exitButton;
        
        mainMenuSequence = Sequence.Create();
        mainMenuSequence.Group(Tween.UIAnchoredPositionY(logo, halfScreenHeight, logo.anchoredPosition.y, 0.8f, Ease.OutExpo));
        mainMenuSequence.Group(Tween.UIAnchoredPositionY(playButton.rectTransform, -halfScreenHeight, playButton.rectTransform.anchoredPosition.y, 0.8f, Ease.OutExpo));
        mainMenuSequence.Group(Tween.UIAnchoredPositionY(hideoutButton.rectTransform, -halfScreenHeight, hideoutButton.rectTransform.anchoredPosition.y, 0.8f, Ease.OutExpo, startDelay: 0.1f));
        mainMenuSequence.Group(Tween.UIAnchoredPositionY(settingsButton.rectTransform, -halfScreenHeight, settingsButton.rectTransform.anchoredPosition.y, 0.8f, Ease.OutExpo, startDelay: 0.2f));
        mainMenuSequence.Group(Tween.UIAnchoredPositionY(exitButton.rectTransform, -halfScreenHeight, exitButton.rectTransform.anchoredPosition.y, 0.8f, Ease.OutExpo, startDelay: 0.3f));

        // Start everything off screen right away, in case the sequence is paused before it first updates
        logo.anchoredPosition = new(logo.anchoredPosition.x, halfScreenHeight);
        playButton.rectTransform.anchoredPosition = new(playButton.rectTransform.anchoredPosition.x, -halfScreenHeight);
        hideoutButton.rectTransform.anchoredPosition = new(hideoutButton.rectTransform.anchoredPosition.x, -halfScreenHeight);
        settingsButton.rectTransform.anchoredPosition = new(settingsButton.rectTransform.anchoredPosition.x, -halfScreenHeight);
        exitButton.rectTransform.anchoredPosition = new(exitButton.rectTransform.anchoredPosition.x, -halfScreenHeight);
    }

    static void ShowMainMenuUI() {
        ui.hideoutParent.gameObject.SetActive(true);
        ui.animatedBgImage.gameObject.SetActive(true);
        mainMenu.parent.gameObject.SetActive(true);
        mainMenu.hideoutNotifier.SetActive(InTutorial && tutorial.stateMachine.PassedThisState(tutorial.inSlaughterMap));
        AnimateInMainMenu();
    }

    static void CloseMainMenuUI() {
        ui.animatedBgImage.gameObject.SetActive(false);
        mainMenu.parent.gameObject.SetActive(false);
        mainMenu.hideoutNotifier.SetActive(false);
    }
    
    // The settings panel has its own back button, so the menu back button stays hidden
    static void ShowSettingsMenuUI() {
        ui.settingsParent.gameObject.SetActive(true);
        ui.animatedBgImage.gameObject.SetActive(true);
        settings.toggleGroup.ManualyToggle(settings.audioToggle);
    }

    static void CloseSettingsMenuUI() {
        ui.settingsParent.gameObject.SetActive(false);
        ui.animatedBgImage.gameObject.SetActive(false);
        SaveSettings();
    }

    static void ShowMapSelectionUI() {
        ShowHideoutUI();
        hideoutTabs.parent.gameObject.SetActive(false);
        playerInfo.parent.gameObject.SetActive(false);
        // The player info is hidden here, so keep the currencies in it so they're hidden too
        CheckToMoveCurrencyDisplays();
        ToggleHideoutPanels(playerPanel.panel, mapPanels.mapSelectionPanel.rectTransform);
        mapPanels.mapSelectionPanel.UpdateSelectorStates(config.maps);
        ui.teleportingIntoRaidHeader.gameObject.SetActive(true);
    }

    static void ReturnToMapSelection() {
        ToggleHideoutPanels(playerPanel.panel, mapPanels.mapSelectionPanel.rectTransform);
        mapPanels.mapSelectionPanel.UpdateSelectorStates(config.maps);
    }

    static void ShowMapConfirmationUI(MapData map) {
        mapPanels.mapSelectionPanel.gameObject.SetActive(false);
        mapPanels.confirmationPanel.gameObject.SetActive(true);
        mapPanels.confirmationPanel.Display(map);
    }

    static void CloseMapSelectionUI() {
        CloseHideoutUI();
    }

    static void ShowHideoutUI() {
        SetBleedingNotifierVisible(false);
        CheckToMoveCurrencyDisplays();
        hideoutTabs.toggleGroup.ManualyToggle(hideoutTabs.characterButton);
        ui.menuBackButton.gameObject.SetActive(true);
        inputPrompts.hideoutParent.gameObject.SetActive(!InMapSelection);
        playerInfo.coinsCurrencyParent.gameObject.SetActive(true);
        playerInfo.soulsCurrencyParent.gameObject.SetActive(false); // Souls don't leave the raid
        playerInfo.raidLevelBarParent.SetActive(false);
        playerInfo.healthBarParent.gameObject.SetActive(false);
        playerInfo.weightBarParent.gameObject.SetActive(false);
        playerInfo.parent.gameObject.SetActive(true);
        ui.animatedBgImage.gameObject.SetActive(true);
        hideoutTabs.parent.gameObject.SetActive(true);
        // The flag can outlive the items, so the pockets are checked too
        bool pocketsHaveItems = GetInventoryItemCountInRange(inventories.player, playerStorageRange) > 0;
        if (!pocketsHaveItems) {
            persistentFlags &= ~GameData.PersistentFlags.ShowStashTransferButton;
        }
        playerPanel.transferToStashButton.gameObject.SetActive(persistentFlags.HasFlag(GameData.PersistentFlags.ShowStashTransferButton));
    }

    static void CloseHideoutUI() {
        CheckToMoveCurrencyDisplays();
        ToggleHideoutPanels();
        HideInventoryItemPopup(); 
        HideHint();
        ToggleSlimPlayerPanel(false);
        ui.menuBackButton.gameObject.SetActive(false);
        inputPrompts.hideoutParent.gameObject.SetActive(false);
        playerInfo.parent.gameObject.SetActive(false);
        ui.animatedBgImage.gameObject.SetActive(false);
        ui.teleportingIntoRaidHeader.gameObject.SetActive(false);
        hideoutTabs.parent.gameObject.SetActive(false);
        playerPanel.transferToStashButton.gameObject.SetActive(false);
    }

    static void ShowRaidUI() {
        CheckToMoveCurrencyDisplays();
        UpdateRaidInventoryPanelHeights();
        playerInfo.healthBarParent.gameObject.SetActive(true);
        playerInfo.weightBarParent.gameObject.SetActive(true);
        playerInfo.coinsCurrencyParent.gameObject.SetActive(false);
        playerInfo.soulsCurrencyParent.gameObject.SetActive(true);
        playerInfo.raidLevelBarParent.SetActive(true);
        SnapSoulsDisplay();
        playerInfo.parent.gameObject.SetActive(true);
        raidInfo.parent.SetActive(true);
        raidInfo.swarmText.gameObject.SetActive(false);
        raidInfo.foundExitPortalText.gameObject.SetActive(false);
        bossBar.parent.SetActive(false);
        ui.hotBarParent.gameObject.SetActive(true);
        
        inputPrompts.inRaidParent.SetActive(true);

        // Initialize minimap for this raid (Tilemap GameObject must be active)
        {
            Tilemap tilemap = curRaid.mapInstance.mainTilemapRenderer.GetComponent<Tilemap>();
            tilemap.CompressBounds();
    
            Vector3 worldCenter = tilemap.LocalToWorld(tilemap.localBounds.center); 
            Vector3 worldSize = (Vector3)tilemap.cellBounds.size * tilemap.cellSize.x; 
    
            ui.minimap.Init(curRaid.map.minimapTexture, worldCenter, worldSize);
            ui.minimap.gameObject.SetActive(true);
        }
    }

    static void CloseRaidUI() {
        UpdateRaidInventoryPanelHeights();
        HideInventoryItemPopup(); 
        HideHint();
        ui.interactionPrompt.gameObject.SetActive(false);
        playerInfo.parent.gameObject.SetActive(false);
        raidInfo.parent.SetActive(false);
        raidInfo.swarmText.gameObject.SetActive(false);
        bossBar.parent.SetActive(false);
        foundExitPortalSequence.Stop();
        raidInfo.foundExitPortalText.gameObject.SetActive(false);
        ui.hotBarParent.gameObject.SetActive(false);
        ui.minimap.gameObject.SetActive(false);
        ui.bleedingNotifier.gameObject.SetActive(false);
        inputPrompts.inRaidParent.SetActive(false);
    }

    static void ToggleHideoutPanels(params RectTransform[] panels) {
        // Panels that stay showing aren't turned off and back on, otherwise their slots and buttons lose their hover highlight
        SetHideoutPanelActive(playerPanel.panel, panels);
        SetHideoutPanelActive(stashPanel.panel, panels);
        SetHideoutPanelActive(eyeForgePanel.panel, panels);
        SetHideoutPanelActive(eyeForgeDetailsPanel.panel, panels);
        SetHideoutPanelActive(ui.lootInventoryPanel, panels);
        SetHideoutPanelActive(traderPanel.panel, panels);
        SetHideoutPanelActive(transactionPanel.panel, panels);
        SetHideoutPanelActive(questsPanel.panel, panels);
        SetHideoutPanelActive(skillsPanel.panel.rectTransform, panels);
        SetHideoutPanelActive(skillsPanel.playerStatsPanel.rectTransform, panels);
        SetHideoutPanelActive(mapPanels.mapSelectionPanel.rectTransform, panels);
        SetHideoutPanelActive((RectTransform)mapPanels.confirmationPanel.transform, panels);
        
        void SetHideoutPanelActive(RectTransform panel, RectTransform[] panelsToShow) {
            panel.gameObject.SetActive(Array.IndexOf(panelsToShow, panel) >= 0);
        }
    }

    static Sequence FadeOutAndCollapsePanel(RectTransform panel, float fadeTime = 0.2f, float collapseTime = 0.35f) {
        HorizontalLayoutGroup layout = panel.parent.GetComponentInParent<HorizontalLayoutGroup>();
        CanvasGroup canvasGroup = panel.GetComponent<CanvasGroup>();
        LayoutElement layoutElement = panel.GetComponent<LayoutElement>();
        
        float startWidth = panel.rect.width;
        float startSpacing = layout.spacing;
        float origMinWidth = layoutElement.minWidth;
        float origPreferredWidth = layoutElement.preferredWidth;

        // Stop drags and clicks landing on a panel that's leaving
        canvasGroup.blocksRaycasts = false;
        HidePopupsFromPanel(panel);
        // Otherwise the content's min width stops the panel shrinking
        layoutElement.minWidth = 0f;

        return Sequence.Create()
            .Chain(Tween.Alpha(canvasGroup, 0f, fadeTime, Ease.OutQuad))
            .Chain(Tween.Custom(0f, 1f, collapseTime, ease: Ease.InOutCubic, onValueChange: t => {
                layoutElement.preferredWidth = Mathf.Lerp(startWidth, 0f, t);
                // Shrink the gap too, otherwise the remaining panel snaps sideways when this one is deactivated
                layout.spacing = Mathf.Lerp(startSpacing, 0f, t);
            }))
            .ChainCallback(() => {
                panel.gameObject.SetActive(false);
                // Restore everything so the panel shows normally next time
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                layoutElement.minWidth = origMinWidth;
                layoutElement.preferredWidth = origPreferredWidth;
                layout.spacing = startSpacing;
            });
    }

    // Hides the item and hint popups if they belong to something inside the panel
    static void HidePopupsFromPanel(RectTransform panel) {
        InventoryHoverInfo invHover = lastInventoryHoverInfo;
        if (invHover.inventory != null && invHover.slotIndex >= 0 && invHover.slotIndex < invHover.inventory.slots.Length) {
            if (invHover.inventory.slots[invHover.slotIndex].ui.rectTransform.IsChildOf(panel)) {
                HideInventoryItemPopup();
            }
        }

        RectTransform hintedTransform = uiHints.lastHintHoverInfo.hoveringTransform;
        if (hintedTransform && hintedTransform.IsChildOf(panel)) {
            HideHint();
            uiHints.lastHintHoverInfo = default; // Restarts the hover delay so it doesn't pop straight back up when the panel returns
        }
    }

    // Panels turn off their CanvasGroup's raycasts while fading, so anything inside one shouldn't count as hovered.
    // Otherwise popups that were just hidden would show again before the panel finishes fading.
    static bool InNonInteractableCanvasGroup(Transform trans) {
        for (Transform cur = trans; cur != null; cur = cur.parent) {
            if (!cur.TryGetComponent(out CanvasGroup group)) continue;
            if (!group.blocksRaycasts) return true;
            if (group.ignoreParentGroups) return false;
        }
        return false;
    }

    static Sequence FadeInAndExpandPanel(RectTransform panel, float expandTime = 0.35f, float fadeTime = 0.2f) {
        HorizontalLayoutGroup layout = panel.parent.GetComponentInParent<HorizontalLayoutGroup>();
        CanvasGroup canvasGroup = panel.GetComponent<CanvasGroup>();
        LayoutElement layoutElement = panel.GetComponent<LayoutElement>();

        float endSpacing = layout.spacing;
        float origMinWidth = layoutElement.minWidth;
        float origPreferredWidth = layoutElement.preferredWidth;

        canvasGroup.alpha = 0f;
        // Stop drags and clicks landing on a panel that's still arriving
        canvasGroup.blocksRaycasts = false;
        panel.gameObject.SetActive(true);
        // Measure before overriding the layout element, so this is the width the layout will give the panel once restored
        float endWidth = LayoutUtility.GetPreferredWidth(panel);

        layoutElement.minWidth = 0f;
        layoutElement.preferredWidth = 0f;
        layout.spacing = 0f;

        return Sequence.Create()
            .Chain(Tween.Custom(0f, 1f, expandTime, ease: Ease.InOutCubic, onValueChange: t => {
                layoutElement.preferredWidth = Mathf.Lerp(0f, endWidth, t);
                layout.spacing = Mathf.Lerp(0f, endSpacing, t);
            }))
            .Chain(Tween.Alpha(canvasGroup, 1f, fadeTime, Ease.OutQuad))
            .ChainCallback(() => {
                canvasGroup.blocksRaycasts = true;
                layoutElement.minWidth = origMinWidth;
                layoutElement.preferredWidth = origPreferredWidth;
                layout.spacing = endSpacing;
            });
    }

    static Sequence hideoutFadeSequence;

    static Sequence FadeInHideout(float riseDistance = 60f, float time = 1.4f, float startingAlpha = 0f) {
        if (hideoutFadeSequence.isAlive) {
            // A quick tab switch fade shouldn't cut short a longer one that's still playing, like the tutorial's
            float remainingTime = hideoutFadeSequence.durationTotal - hideoutFadeSequence.elapsedTimeTotal;
            if (remainingTime > time) return hideoutFadeSequence;
            // Finish it so the padding is back at rest, otherwise we'd capture a mid rise padding as the end values
            hideoutFadeSequence.Complete();
        }

        RectTransform hideout = ui.hideoutPanelsParent;
        LayoutGroup layout = hideout.GetComponent<LayoutGroup>();
        if (!hideout.TryGetComponent(out CanvasGroup canvasGroup)) {
            canvasGroup = hideout.gameObject.AddComponent<CanvasGroup>();
        }

        RectOffset padding = layout.padding;
        int endTop = padding.top;
        int endBottom = padding.bottom;

        canvasGroup.alpha = startingAlpha;
        // Stop drags and clicks landing on the hideout while it's still moving
        canvasGroup.blocksRaycasts = false;
        hideout.gameObject.SetActive(true);

        return hideoutFadeSequence = Sequence.Create()
            .Group(Tween.Alpha(canvasGroup, 1f, time, Ease.OutQuad))
            .Group(Tween.Custom(riseDistance, 0f, time, ease: Ease.OutCubic, onValueChange: offset => {
                // The content is centered, so shift both sides to move it by the full offset without changing the space it gets
                int pixelOffset = Mathf.RoundToInt(offset);
                padding.top = endTop + pixelOffset;
                padding.bottom = endBottom - pixelOffset;
                // Editing the padding's fields doesn't dirty the layout on its own
                LayoutRebuilder.MarkLayoutForRebuild(hideout);
            }))
            .ChainCallback(() => {
                canvasGroup.blocksRaycasts = true;
                padding.top = endTop;
                padding.bottom = endBottom;
                LayoutRebuilder.MarkLayoutForRebuild(hideout);
            });
    }

    public static Tween FadeIn(CanvasGroup canvasGroup, float time = 0.3f, Ease ease = Ease.OutQuad, float startDelay = 0f, float startAlpha = 0f) {
        canvasGroup.alpha = startAlpha;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.gameObject.SetActive(true);
        return Tween.Alpha(canvasGroup, 1f, time, ease, startDelay: startDelay)
        .OnComplete(canvasGroup, static canvasGroup => canvasGroup.blocksRaycasts = true);
    }

    public static Tween FadeIn(TMP_Text text, float time = 0.3f, Ease ease = Ease.OutQuad, float startDelay = 0f, float startAlpha = 0f) {
        text.alpha = startAlpha;
        text.gameObject.SetActive(true);
        return Tween.Alpha(text, 1f, time, ease, startDelay: startDelay);
    }

    // Its better just to have these as constants because the canvas layout recalculates in LateUpdate
    const float playerPanelWidth = 600f;
    const float slimPlayerPanelWidth = 440f;
    static bool PlayerInventoryIsSlim => !playerPanel.inventoryParent.gameObject.activeSelf;

    static void ToggleSlimPlayerPanel(bool toggle) {
        Vector2 defaultPlayerHalfAnchorPos = new(0f, playerPanel.playerHalfParent.anchoredPosition.y);
        if (toggle) {
            playerPanel.inventoryParent.gameObject.SetActive(false);
            playerPanel.panelLayoutElement.preferredWidth = slimPlayerPanelWidth;
            float centeringOffset = (slimPlayerPanelWidth - playerPanel.playerHalfParent.rect.width) / 2f;
            playerPanel.playerHalfParent.anchoredPosition = defaultPlayerHalfAnchorPos.Offset(x: centeringOffset);
            return;
        }
        playerPanel.inventoryParent.gameObject.SetActive(true);
        playerPanel.panelLayoutElement.preferredWidth = playerPanelWidth;
        playerPanel.playerHalfParent.anchoredPosition = defaultPlayerHalfAnchorPos;
    }

    static int prevSoulCurrency = int.MinValue;
    static int prevCoinCurrency = int.MinValue;
    static Sequence soulCurrencySequence;
    static Sequence coinCurrencySequence;

    static int DisplayedSouls => curRaid.data.souls;

    static void InitCurrencyNumbers() {
        SnapSoulsDisplay();
        playerInfo.coinCurrencyText.text = player.state.coinCurrency.ToString("N0");
        prevCoinCurrency = player.state.coinCurrency;
    }

    // Used when switching between the hideout and a raid, so it doesn't count between two unrelated totals
    static void SnapSoulsDisplay() {
        soulCurrencySequence.Stop();
        playerInfo.soulsCurrencyText.text = DisplayedSouls.ToString("N0");
        prevSoulCurrency = DisplayedSouls;
    }

    static void UpdateCurrencyNumbers() {
        if (prevSoulCurrency != DisplayedSouls) {
            soulCurrencySequence.Complete();
            soulCurrencySequence = AnimateCurrency(playerInfo.soulsCurrencyText, prevSoulCurrency, DisplayedSouls);
        }
        if (prevCoinCurrency != player.state.coinCurrency) {
            coinCurrencySequence.Complete();
            coinCurrencySequence = AnimateCurrency(playerInfo.coinCurrencyText, prevCoinCurrency, player.state.coinCurrency);
        }
        prevSoulCurrency = DisplayedSouls;
        prevCoinCurrency = player.state.coinCurrency;
    }
    
    public static Sequence AnimateCurrency(TextMeshProUGUI textMesh, int previous, int current) {
        const float duration = 0.25f;
        Sequence seq = Sequence.Create();
        seq.Group(Tween.Custom(textMesh, previous, current, duration, static (textMesh, val) => {
            textMesh.text = val.ToString("N0");
        }));
        seq.Group(Tween.PunchScale(textMesh.transform, Vector3.one * 0.22f, duration * 0.75f));
        return seq;
    }

    static int displayedWaveNumber;
    static int displayedSwarmSeconds = -1;
    static Sequence waveTextSequence;
    static string WaveCountText() => $"Wave {spawnManager.CurWaveNumber}/{spawnManager.TotalWaveCount}";

    static Tween bleedingNotifierTween;

    static void SetBleedingNotifierVisible(bool visible) {
        CanvasGroup notifier = ui.bleedingNotifier;
        if (notifier.gameObject.activeSelf == visible) return;

        notifier.gameObject.SetActive(visible);
        bleedingNotifierTween.Stop();
        if (visible) {
            // Pulses between fully visible and faded, never fully transparent
            const float minAlpha = 0.35f;
            const float halfPulseDuration = 1.2f;
            bleedingNotifierTween = Tween.Alpha(notifier, 1f, minAlpha, halfPulseDuration, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);
        }
    }

    static void UpdateInRaidUI() {
        ui.minimap.UpdateMinimap(player.position);
        UpdateFoundExitPortals();

        playerInfo.healthBar.fillImage.fillAmount = CurPlayerHealthPercentage();
        playerInfo.healthBar.bgFillImage.gameObject.SetActive(player.isHealingOverTime);
        if (player.isHealingOverTime) playerInfo.healthBar.bgFillImage.fillAmount = HealingToHealthPercentage();
        playerInfo.bleedDebuffIcon.gameObject.SetActive(player.bleeding);
        SetBleedingNotifierVisible(player.bleeding);

        RaidLevelData raidLevel = curRaid.data.raidLevel;
        List<int> soulsNeeded = config.gameplay.soulsNeededPerRaidLevel;
        playerInfo.raidLevelText.text = $"Lv {raidLevel.level + 1}";
        playerInfo.raidLevelFill.fillAmount = soulsNeeded.IndexInRange(raidLevel.level) ? raidLevel.souls / (float)soulsNeeded[raidLevel.level] : 1f;

        Enemy boss = entities.boss;
        if (boss != null && bossBar.parent.gameObject.activeInHierarchy && !bossBarFillSequence.isAlive) {
            bossBar.fillImage.fillAmount = Mathf.Clamp01(boss.health / (float)boss.data.health);
        }
        
        GetEncumberingWeightRange(out int startingEncumberingWeight, out _);
        int inventoryWeight = GetInventoryWeight(inventories.player);
        playerInfo.weightBar.fillImage.fillAmount = Mathf.Clamp01(inventoryWeight / (float)startingEncumberingWeight);
        
        float overweightComp = GetOverweightCompletion();
        if (overweightComp > 0f) {
            playerInfo.weightBar.fillImage.color = Color.Lerp(config.styles.startingOverWeightColor, config.styles.endingOverWeightColor, overweightComp);
        }
        else {
            playerInfo.weightBar.fillImage.color = config.styles.underWeightColor;
        }
        
        if (curRaid.stateSwitchedThisFrame) {
            if (curRaid.state == RaidState.InitialWaves) {
                waveTextSequence.Stop();
                raidInfo.waveText.transform.localScale = Vector3.one;
                raidInfo.waveText.gameObject.SetActive(true);
                raidInfo.waveText.text = WaveCountText();
                displayedWaveNumber = spawnManager.CurWaveNumber;
            }
            else if (curRaid.state == RaidState.FinalWave) {
                AnimateWaveTextChange("Final Wave");
                if (spawnManager.OnBossWave) {
                    AnimateInBossHealthBar();
                }
                else {
                    AnimateSmallRaidText(ColorText("Final Wave", config.styles.inRaidRedColor));
                }
            }
            else if (curRaid.state == RaidState.PostFinalWave) {
                raidInfo.waveText.gameObject.SetActive(false);
            }
        }

        if (curRaid.state == RaidState.InitialWaves && displayedWaveNumber != spawnManager.CurWaveNumber) {
            displayedWaveNumber = spawnManager.CurWaveNumber;
            AnimateWaveTextChange(WaveCountText());
        }

        if (spawnManager.swarmWarningStartedThisFrame) {
            AnimateSmallRaidText(ColorText("Swarm Incoming!", config.styles.inRaidRedColor));
        }

        // Gives the "Swarm Incoming" text time to play before the countdown shows up
        const float swarmCountdownShowDelay = 1.5f;
        bool showSwarmWarning = spawnManager.swarmState == SwarmState.Warning && spawnManager.swarmCountdown <= EnemySpawnManager.swarmWarningTime - swarmCountdownShowDelay;
        bool swarmTextJustShown = showSwarmWarning && !raidInfo.swarmText.gameObject.activeSelf;
        raidInfo.swarmText.gameObject.SetActive(showSwarmWarning);
        if (swarmTextJustShown) {
            Tween.Alpha(raidInfo.swarmText, startValue: 0f, endValue: 1f, duration: 0.5f);
        }
        if (showSwarmWarning) {
            int swarmSeconds = Mathf.CeilToInt(spawnManager.swarmCountdown);
            if (swarmSeconds != displayedSwarmSeconds) {
                displayedSwarmSeconds = swarmSeconds;
                raidInfo.swarmText.text = $"Swarm in {swarmSeconds}";
            }
        }
        else {
            displayedSwarmSeconds = -1;
        }

        if (spawnManager.swarmStartedThisFrame) {
            AnimateSmallRaidText(ColorText("Swarm!", config.styles.inRaidRedColor));
        }
    }

    static readonly List<Vector2> foundExitPortalPositions = new();
    static Sequence foundExitPortalSequence;

    // Exit portals show up on the minimap once the player has had them on screen
    static void UpdateFoundExitPortals() {
        // The camera is still settling on the player during the teleport in, so nothing can be found yet
        bool canFindPortals = !raidEnterSequence.isAlive;

        foundExitPortalPositions.Clear();
        foreach (Portal portal in curRaid.activeExitPortals) {
            if (portal.state == Portal.State.Closed) continue;
            if (canFindPortals && !portal.found && IsOnScreen(portal.transform.position)) {
                portal.found = true;
                AnimateFoundExitPortalText();
                // TEMP: tracking down portals being found on spawn in the Outskirts
                Debug.Log($"[PortalFound] frame={Time.frameCount} time={Time.time:0.00} " +
                          $"cam={camera.main.transform.position} ortho={camera.main.orthographicSize:0.00} player={player.position} portal={portal.transform.position}");
            }
            if (portal.found) {
                foundExitPortalPositions.Add(portal.transform.position);
            }
        }
        ui.minimap.UpdatePortalMarkers(foundExitPortalPositions);
    }

    static bool IsOnScreen(Vector2 worldPos) {
        Vector3 viewportPos = camera.main.WorldToViewportPoint(worldPos);
        return viewportPos.x is >= 0f and <= 1f && viewportPos.y is >= 0f and <= 1f;
    }

    // Same streak as the level up notification, then the text fades out 2 seconds after it's fully in
    static void AnimateFoundExitPortalText() {
        foundExitPortalSequence.Stop();
        TextMeshProUGUI text = raidInfo.foundExitPortalText;
        Image streak = raidInfo.foundExitPortalStreak;

        streak.material.SetFloat(ShaderIds.completion, 0f);
        text.gameObject.SetActive(true);

        const float fadeInDuration = 1f;
        const float holdDuration = 2f;
        foundExitPortalSequence = Sequence.Create()
            .Group(Tween.Custom(streak, 0f, 1f, 2.6f, static (streak, comp) => streak.material.SetFloat(ShaderIds.completion, comp)))
            .Group(Tween.Alpha(text, 0f, 1f, fadeInDuration))
            .Group(Tween.Alpha(text, 1f, 0f, 0.4f, startDelay: fadeInDuration + holdDuration))
            .OnComplete(text, static text => text.gameObject.SetActive(false));
    }

    // Grows the wave text, swaps the text at its largest, then shrinks it back down
    static void AnimateWaveTextChange(string newText) {
        waveTextSequence.Complete();
        TextMeshProUGUI waveText = raidInfo.waveText;
        waveTextSequence = Sequence.Create()
            .Chain(Tween.Scale(waveText.transform, 1.35f, 0.15f, Ease.OutQuad))
            .ChainCallback(() => waveText.text = newText)
            .Chain(Tween.Scale(waveText.transform, 1f, 0.3f, Ease.OutBack));
    }

    static Sequence bossBarFillSequence;

    static void AnimateInBossHealthBar() {
        Enemy boss = entities.boss;
        if (boss == null) return;
        bossBarFillSequence.Stop();
        bossBar.parent.SetActive(true);
        BossBarCanvasGroup().alpha = 1f; // Faded out by the last boss death
        bossBar.nameTextMesh.GetComponent<TypewriterComponent>().ShowText(boss.data.displayName);
        bossBarFillSequence = Sequence.Create();
        bossBarFillSequence.Chain(Tween.UIFillAmount(bossBar.fillImage, startValue: 0f, endValue: 1f, duration: 1.2f, ease: Ease.OutCubic));
        bossBarFillSequence.Group(Tween.Alpha(bossBar.backgroundImage, 0f, 1f, duration: 0.4f, Ease.OutCubic));
    }

    static void AnimateOutBossHealthBar() {
        if (!bossBar.parent.activeInHierarchy) return;
        bossBarFillSequence.Stop();
        bossBarFillSequence = Sequence.Create()
            .Chain(Tween.UIFillAmount(bossBar.fillImage, startValue: bossBar.fillImage.fillAmount, endValue: 0f, duration: 0.3f, ease: Ease.OutCubic))
            .Chain(Tween.Alpha(BossBarCanvasGroup(), 0f, 0.6f, Ease.InQuad))
            .ChainCallback(static () => bossBar.parent.SetActive(false));
    }

    static CanvasGroup BossBarCanvasGroup() {
        return bossBar.parent.TryGetComponent(out CanvasGroup group) ? group : bossBar.parent.AddComponent<CanvasGroup>();
    }

    static void UpdatePlayerPanelUI() {
        if (!PlayerInventoryIsOpen) return;
            
        playerPanel.healthText.text = $"<color=#5CF25B>{player.health}</color><size=22>/{FullPlayerHealth()}";

        int inventoryWeight = GetInventoryWeight(inventories.player);
        GetEncumberingWeightRange(out int startEncumberingWeight, out _);
        playerPanel.weightText.text = $"<color=#98C5CC>{inventoryWeight}</color><size=22>/{startEncumberingWeight}";
        
        if (InHideout) { // If we move all items manually to the stash then we need to hide the transfer button
            int pocketItemCount = GetInventoryItemCountInRange(inventories.player, playerStorageRange);
            if (pocketItemCount == 0 && persistentFlags.HasFlag(GameData.PersistentFlags.ShowStashTransferButton)) {
                persistentFlags &= ~GameData.PersistentFlags.ShowStashTransferButton;
                playerPanel.transferToStashButton.gameObject.SetActive(false); 
            }
        }
        
        Color boostedColor = config.styles.increaseDescColor;
        EquipedStatsPanel equipedStatsPanel = playerPanel.equipedStatsPanel;
        
        equipedStatsPanel.critChanceText.text = Boosted(PlayerStat.CritChance) ? 
            DisplayProb(GetAbsoluteStat(PlayerStat.CritChance), boostedColor) :
            DisplayProbNoColor(GetAbsoluteStat(PlayerStat.CritChance));
        
        equipedStatsPanel.critMultiText.text = Boosted(PlayerStat.CritMulti) ? 
            DisplayMultiplier(GetAbsoluteStat(PlayerStat.CritMulti), boostedColor) :
            DisplayMultiplierNoColor(GetAbsoluteStat(PlayerStat.CritMulti));
        
        equipedStatsPanel.damageText.text = Boosted(PlayerStat.DamageMulti) ? 
            DisplayMultiplier(GetAbsoluteStat(PlayerStat.DamageMulti), boostedColor) :
            DisplayMultiplierNoColor(GetAbsoluteStat(PlayerStat.DamageMulti));
        
        equipedStatsPanel.firerateText.text = Boosted(PlayerStat.FireratePercentage) ? 
            DisplayProb(GetAbsoluteStat(PlayerStat.FireratePercentage), boostedColor) :
            DisplayProbNoColor(GetAbsoluteStat(PlayerStat.FireratePercentage));
        
        equipedStatsPanel.projectileCountText.text = Boosted(PlayerStat.ProjectileCount) ? 
            DisplayNumber(GetAbsoluteStat(PlayerStat.ProjectileCount), boostedColor) :
            DisplayNumberNoColor(GetAbsoluteStat(PlayerStat.ProjectileCount));
        
        equipedStatsPanel.rangeText.text = Boosted(PlayerStat.RangePercentage) ? 
            DisplayProb(GetAbsoluteStat(PlayerStat.RangePercentage), boostedColor) :
            DisplayProbNoColor(GetAbsoluteStat(PlayerStat.RangePercentage));
        
        bool Boosted(PlayerStat stat) => GetEquipmentStatAdjustment(stat) > 0f; 
    }

    static void UpdateHotBarUI() {
        if (!ui.hotBarParent.gameObject.activeInHierarchy) return;
        UpdateHotBarPrompts();

        for (int i = 0; i < playerQuickUseSize; i++) {
            int itemIndex = i + playerEquipmentSize;
            hotBar.slotUIs[i].ClearItem();
            // The selected slot is highlighted. Not while the inventory is open, since the hotbar can't be used then.
            bool inventoryOpen = PlayerInventoryIsOpen || LootInventoryIsOpen;
            hotBar.slotUIs[i].SetOutlined(HotBarUsesSelection && !inventoryOpen && i == hotBar.selectedIndex);

            ItemInstance itemInstance = inventories.player.slots[itemIndex].itemInstance;
            if (itemInstance != null) {
                hotBar.slotUIs[i].SetItem(itemInstance);
            } 
        }
    }

    // With a selection only the selected slot and the move prompts show, otherwise each slot shows its own key
    static void UpdateHotBarPrompts() {
        bool useSelection = HotBarUsesSelection;
        for (int i = 0; i < playerQuickUseSize; i++) {
            List<GameAction> actions = inputPrompts.hotBarPrompts[i].boundActions;
            actions.Clear();
            if (!useSelection) {
                actions.Add(hotBar.quickUseActions[i]);
            }
            else if (i == hotBar.selectedIndex) {
                actions.Add(inputs.quickUseSelected);
            }
        }
        SetMovePrompt(inputPrompts.hotBarLeft, inputs.quickUsePrevious);
        SetMovePrompt(inputPrompts.hotBarRight, inputs.quickUseNext);

        void SetMovePrompt(InputPrompt prompt, GameAction action) {
            prompt.boundActions.Clear();
            if (useSelection) {
                prompt.boundActions.Add(action);
            }
        }
    }

    // Time to read the xp bars once they're finished, before leaving the raid
    const float skillXpReadTime = 1f;

    // Returns how long until the bars have finished animating, 0 when no xp was earned
    static float AnimateSkillXpBars(float startDelay) {
        ref SkillXpData skillXp = ref curRaid.data.skillXp;
        bool earnedXp = Mathf.RoundToInt(skillXp.haste.earned) > 0 || Mathf.RoundToInt(skillXp.intellect.earned) > 0 ||
                        Mathf.RoundToInt(skillXp.lifeBlood.earned) > 0 || Mathf.RoundToInt(skillXp.strength.earned) > 0;
        if (!earnedXp) {
            return 0f;
        }

        CanvasGroup group = ui.skillXpBarsGroup;
        group.gameObject.SetActive(true);
        group.alpha = 0f;

        const float fadeDuration = 0.25f;
        const float fillDuration = 1.2f;
        Tween.Alpha(group, 0f, 1f, fadeDuration, startDelay: startDelay);

        float fillDelay = startDelay + fadeDuration;
        AnimateSkillXpBar(ui.hasteXpBar, skillUpgradePaths.haste, skillXp.haste, fillDelay, fillDuration);
        AnimateSkillXpBar(ui.intellectXpBar, skillUpgradePaths.intellect, skillXp.intellect, fillDelay, fillDuration);
        AnimateSkillXpBar(ui.lifeBloodXpBar, skillUpgradePaths.lifeBlood, skillXp.lifeBlood, fillDelay, fillDuration);
        AnimateSkillXpBar(ui.strengthXpBar, skillUpgradePaths.strength, skillXp.strength, fillDelay, fillDuration);
        return fillDelay + fillDuration;
    }

    static void AnimateSkillXpBar(SkillXpBar bar, SkillUpgradePath path, RaidSkillXp xp, float startDelay, float duration) {
        // Progress counted in levels, 2.5 is halfway through level 2
        float startProgress = SkillLevelProgress(path, xp.startLevel, xp.startXp);
        float endProgress = SkillLevelProgress(path, xp.endLevel, xp.endXp);
        SetSkillXpBar(bar, path, startProgress);

        int gained = Mathf.RoundToInt(xp.earned);
        bar.xpGainedText.text = gained > 0 ? $"+{gained:N0} XP" : "";
        if (endProgress <= startProgress) return;

        int shownLevel = xp.startLevel;
        Tween.Custom(startProgress, endProgress, duration, ease: Ease.OutQuad, startDelay: startDelay, onValueChange: progress => {
            SetSkillXpBar(bar, path, progress);
            int level = Mathf.FloorToInt(progress);
            if (level > shownLevel) {
                shownLevel = level;
                Tween.PunchScale(bar.levelText.transform, Vector3.one * 0.3f, 0.3f);
            }
        });
    }

    static float SkillLevelProgress(SkillUpgradePath path, int level, int xp) {
        if (level >= path.MaxLevel) return path.MaxLevel;
        return level + xp / (float)path.xpNeededPerLevel[level];
    }

    static void SetSkillXpBar(SkillXpBar bar, SkillUpgradePath path, float progress) {
        int level = Mathf.Min(Mathf.FloorToInt(progress), path.MaxLevel);
        bool atMax = level >= path.MaxLevel;
        bar.fillImage.fillAmount = atMax ? 1f : progress - level;
        bar.levelText.text = atMax ? $"Lv {level} (Max)" : $"Lv {level}";
    }

    static void AnimateLargeRaidText(string text, float typewriterSpeed) {
        ui.largeRaidText.gameObject.SetActive(true);
        ui.largeRaidText.characterSpacing = 0;
        
        ui.largeRaidTextTypewriter.ShowText($"{{incr}}{{fade}}{{wave}}{{#fade}}{{#wave}}{text}");
        ui.largeRaidTextTypewriter.SetTypewriterSpeed(typewriterSpeed);
        ui.largeRaidTextTypewriter.onTextShowed.AddListener(OnTypewriterFinish);
        
        void OnTypewriterFinish() {
            Sequence sequence = Sequence.Create();
            sequence.Chain(Tween.Custom(0, 30, 0.5f, startDelay: 0.3f, ease: Ease.OutBack, onValueChange: static (val) => {
                ui.largeRaidText.characterSpacing = val;
            }));
            sequence.ChainDelay(0.35f);
            sequence.ChainCallback(static () => ui.largeRaidTextTypewriter.StartDisappearingText());
        }
    }

    static void AnimateSmallRaidText(string text) {
        ui.smallRaidText.gameObject.SetActive(true);
        ui.smallRaidTextTypewriter.ShowText($"{{incr}}{{fade}}{{smallwave}}{{#fade}}{{#smallwave}}{text}");
        ui.smallRaidTextTypewriter.onTextShowed.AddListener(OnTypewriterFinish);
        
        void OnTypewriterFinish() {
            Sequence sequence = Sequence.Create();
            sequence.ChainDelay(0.8f);
            sequence.ChainCallback(static () => ui.smallRaidTextTypewriter.StartDisappearingText());
        }
    }
    
    // *******************************
    // Gameplay Text Pop Ups
    // *******************************

    enum DamageColor { Normal, Crit, Blood, Hemorrhage, Poison }

    static void SpawnPlayerDamageNumber(int damage) {
        var healthBar = playerInfo.healthBar.fillImage;
        var healthBarRect = healthBar.rectTransform;
        Vector3 spawnPosAlongHealthBar = healthBarRect.position.Offset(x: healthBarRect.rect.width * healthBar.fillAmount);
        
        Vector3 startSize = Vector3.one * 0.8f;
        Vector3 endSize = Vector3.one;
        
        float normalizedScaleFromDamage = Mathf.Clamp01(damage / 30f);
        
        float xOffset = healthBarRect.rect.width * 0.35f;
        float yOffset = Mathf.Lerp(-50f, -200f, normalizedScaleFromDamage);
        Vector2 endDamageNumPos = spawnPosAlongHealthBar.Offset(x: xOffset, y: yOffset);

        Entity damageNumber = SpawnEntity(entityPools.damageNumber, spawnPosAlongHealthBar, Quaternion.identity, playerInfo.damageNumberSpawnPos);
        damageNumber.textMesh.text = $"-{damage}";
        damageNumber.textMesh.color = config.styles.playerDamageColor;
        
        float playerDamageFontSize = Mathf.Lerp(40f, 55f, normalizedScaleFromDamage);
        damageNumber.textMesh.fontSize = playerDamageFontSize;
        
        const float moveDuration = 0.6f;
        const float scaleUpDuration = 0.35f;
        const float popOutDuration = 0.4f;

        Tween.Position(damageNumber.trans, endDamageNumPos, moveDuration, Ease.OutBack)
            .Group(Tween.Scale(damageNumber.trans, startSize, endSize, scaleUpDuration, Ease.InOutBack))
            .Chain(Tween.Scale(damageNumber.trans, 0f, popOutDuration, Ease.InBack));
        DestroyEntity(damageNumber, moveDuration + popOutDuration);
    }

    static void SpawnDamageNumber(Vector3 spawnPos, int damage, DamageColor damageColor) {
        Vector3 startSize = Vector3.one * 0.8f;
        Vector3 endSize = Vector3.one * damageColor switch {
            DamageColor.Normal     => 1.0f,
            DamageColor.Crit       => 1.25f,
            DamageColor.Blood      => 0.8f,
            DamageColor.Hemorrhage => 1.25f,
            DamageColor.Poison     => 0.8f,
            _                      => 1f,
        };
        
        float xOffset = Random.Range(-0.08f, 0.08f);
        float yOffset = Random.Range(0.05f, 0.1f);
        Vector2 endDamageNumPos;
        
        if (damageColor == DamageColor.Blood || damageColor == DamageColor.Hemorrhage) {
            spawnPos = OffsetY(spawnPos, 0.05f);
            endDamageNumPos = OffsetY(spawnPos, yOffset * 2.3f);
        }
        else {
            endDamageNumPos = OffsetY(OffsetX(spawnPos, xOffset), yOffset);
        }

        Entity damageNumber = SpawnEntity(entityPools.damageNumber, spawnPos, Quaternion.identity, ui.damageNumbersParent);
        damageNumber.textMesh.text = damage.ToString();
        
        const float worldDamageNumberFontSize = 0.11f;
        damageNumber.textMesh.fontSize = worldDamageNumberFontSize;
        
        const float alpha = 0.68f;
        switch (damageColor) {
            case DamageColor.Normal:
                damageNumber.textMesh.color = config.styles.normalDamageColor.Alpha(alpha);
                break;
            case DamageColor.Crit:
                damageNumber.textMesh.color = config.styles.critDamageColor.Alpha(alpha);
                break;
            case DamageColor.Blood:
                damageNumber.textMesh.color = config.styles.bleedDamageColor.Alpha(alpha);
                break;
            case DamageColor.Hemorrhage:
                damageNumber.textMesh.color = config.styles.hemorrhageDamageColor.Alpha(alpha);
                break;
            case DamageColor.Poison:
                damageNumber.textMesh.color = config.styles.poisonDamageColor.Alpha(alpha);
                break;
        }

        if (damageColor == DamageColor.Blood) {
            const float bloodMoveDuration = 0.65f;
            const float bloodScaleUpDuration = 0.25f;
            const float bloodPopOutDuration = 0.3f;
            Tween.Position(damageNumber.trans, endDamageNumPos, bloodMoveDuration, Ease.OutCubic)
            .Group(Tween.Scale(damageNumber.trans, startSize, endSize, bloodScaleUpDuration, Ease.InOutBack))
            .Chain(Tween.Scale(damageNumber.trans, 0f, bloodPopOutDuration, Ease.InBack));
            DestroyEntity(damageNumber, bloodMoveDuration + bloodPopOutDuration);
            return;
        }

        float moveDuration = damageColor == DamageColor.Crit ? Random.Range(0.37f, 0.4f) : Random.Range(0.3f, 0.35f);
        const float scaleUpDuration = 0.25f;
        const float popOutDuration = 0.3f;

        Tween.Position(damageNumber.trans, endDamageNumPos, moveDuration, Ease.OutBack)
        .Group(Tween.Scale(damageNumber.trans, startSize, endSize, scaleUpDuration, Ease.InOutBack))
        .Chain(Tween.Scale(damageNumber.trans, 0f, popOutDuration, Ease.InBack));
        DestroyEntity(damageNumber, moveDuration + popOutDuration);
    }

    static Vector3 EnemyDamageNumberSpawnPos(Entity entity) {
        return OffsetY(entity.position, 0.28f);
    }

    static void SpawnTrinketActivationText(string text, Color? color = null) {
        SpawnTextPopIn(OffsetY(player.position, -0.1f), text);
    }

    static void SpawnTextPopIn(Vector3 spawnPos, string text, Vector3? endPos = default, Color? color = null) {
        Entity textEntity = SpawnEntity(entityPools.damageNumber, spawnPos, Quaternion.identity, ui.damageNumbersParent);
        textEntity.textMesh.text = text; 
        textEntity.textMesh.fontSize = ui.damageNumberFontSize;
        textEntity.textMesh.color = color ?? config.styles.popInTextColor;
        
        float moveDuration = Random.Range(0.37f, 0.4f);
        const float scaleUpDuration = 0.25f;
        const float popOutDuration = 0.3f;
        const float startSize = 0.8f;
        const float endSize = 1f;
        Vector3 endTextPos = endPos ?? OffsetY(player.position, -0.1f);

        Tween.Position(textEntity.trans, endTextPos, moveDuration, Ease.OutBack)
        .Group(Tween.Scale(textEntity.trans, startSize, endSize, scaleUpDuration, Ease.InOutBack))
        .Chain(Tween.Scale(textEntity.trans, 0f, popOutDuration, Ease.InBack));
        DestroyEntity(textEntity, moveDuration + popOutDuration);
    }
    
    // *******************************
    // Pop Ups
    // *******************************

    static void InitAugmentChoicePanel() {
        AugmentChoicePanel panel = ui.augmentChoicePanel;
        for (int i = 0; i < panel.cards.Length; i++) {
            int index = i;
            panel.cards[i].button.AddListener(() => OnAugmentChosen(index));
        }
        panel.gameObject.SetActive(false);
    }

    // Level up picks wait until nothing else is showing
    static void CheckForAugmentChoice() {
        bool canShow = curRaid.data.raidLevel.pendingPicks > 0 && !RaidFrozen && !ui.messagePopup.IsShowing &&
                       !cutscene.playing && !raidEnterSequence.isAlive && player.health > 0;
        if (canShow) {
            ShowAugmentChoice();
        }
    }

    static void ShowAugmentChoice() {
        AugmentChoicePanel panel = ui.augmentChoicePanel;
        RollAugmentChoices(panel.choices);
        if (panel.choices.Count == 0) return; // Nothing on the eye to augment yet, so the pick waits

        FreezeRaid(FreezeReason.AugmentChoice);

        int pending = curRaid.data.raidLevel.pendingPicks;
        panel.headerText.text = pending > 1 ? $"Level Up! ({pending} picks)" : "Level Up!";

        for (int i = 0; i < panel.cards.Length; i++) {
            AugmentChoiceCard card = panel.cards[i];
            bool hasChoice = i < panel.choices.Count;
            card.rectTransform.parent.gameObject.SetActive(hasChoice); // The layout slot, so fewer cards stay centered
            if (!hasChoice) continue;

            Augment augment = panel.choices[i];
            card.iconImage.sprite = augment.InventorySprite;
            card.rarityTag.image.color = config.styles.GetColorForRarity(augment.rarity);
            card.rarityTag.textMesh.text = augment.rarity.ToString();
            card.nameText.text = augment.DisplayName;
            card.secondIconImage.gameObject.SetActive(augment.IsSynergy);
            if (augment.IsSynergy) {
                EyeUpgrade otherUpgrade = augment.requiredUpgrades[0];
                card.secondIconImage.sprite = otherUpgrade.inventorySprite;
                card.nameText.text = $"{augment.DisplayName} + {otherUpgrade.displayName}";
            }
            int ownedStacks = GetEquipedAugmentStackCount(augment);
            card.descText.text = augment.GetDescription(ownedStacks + 1);
            card.stackText.text = ownedStacks == 0 ? "New" : $"x{ownedStacks}";

            // Each card slides up one after another from under a white flash
            const float cardStagger = 0.08f;
            const float slideDuration = 0.3f;
            const float slideDistance = 40f;
            float delay = i * cardStagger;
            card.rectTransform.anchoredPosition = new Vector2(0f, -slideDistance); // Start values only apply once a delay ends
            card.whiteOverlay.color = Color.white;
            Tween.UIAnchoredPositionY(card.rectTransform, -slideDistance, 0f, slideDuration, Ease.OutCubic, startDelay: delay, useUnscaledTime: true);
            Tween.Alpha(card.whiteOverlay, 1f, 0f, slideDuration + 0.1f, Ease.InQuad, startDelay: delay, useUnscaledTime: true);
            Tween.Delay(card, delay, static _ => PlayAudioClip(audio.slotRevealClip), useUnscaledTime: true);

            // Stops a click meant for shooting from picking straight away
            card.button.Disable();
            Tween.Delay(card.button, delay + slideDuration, static button => button.Enable(), useUnscaledTime: true);
        }

        panel.gameObject.SetActive(true);
        if (audio.raidLevelUpClip) {
            PlayAudioClip(audio.raidLevelUpClip);
        }
        IgnoreHeldNavigationInput();
        ClearControllerSelection();
        Cursor.visible = ShowCursorInMenus;
    }

    static void OnAugmentChosen(int index) {
        AugmentChoicePanel panel = ui.augmentChoicePanel;
        if (PauseMenuOpen || !panel.choices.IndexInRange(index)) return; // The pause menu can be open over the pick

        AddRaidAugmentToEquipedEye(panel.choices[index]);
        curRaid.data.raidLevel.pendingPicks--;
        CloseAugmentChoice(); // Another pending pick shows on the next update
    }

    static void CloseAugmentChoice() {
        ui.augmentChoicePanel.gameObject.SetActive(false);
        UnfreezeRaid(FreezeReason.AugmentChoice);
    }

    public static void PushNotification(string text) {
        Entity notification = SpawnEntity(entityPools.notification, Vector3.zero, Quaternion.identity, ui.notificationParent, EntityLifetime.Global);
        notification.gameObject.GetComponent<NotificationUI>().text.text = text;
        PlayAudioClip(audio.notificationClip);

        const float startWidth = 0f;
        float endWidth = ui.notificationParent.rect.width;
        
        TweenSettings inSettings = new() {
            duration = 0.4f,
            ease = Ease.OutBack,
        };

        Sequence.Create()
            .Chain(
                Tween.Custom(notification, startWidth, endWidth, inSettings, static (notification, width) => {
                    notification.gameObject.GetComponent<NotificationUI>().backgroundParent.ResizeWidth(width);
                })
            )
            .ChainDelay(4f)
            .Chain(AnimateNotificationOut(notification, endWidth));
    }

    static Sequence AnimateNotificationOut(Entity notification, float fromWidth) {
        TweenSettings outSettings = new() {
            duration = 0.25f,
            ease = Ease.Linear,
        };

        return Sequence.Create()
            .Chain(
                Tween.Custom(notification, fromWidth, 0f, outSettings, static (notification, width) => {
                    notification.gameObject.GetComponent<NotificationUI>().backgroundParent.ResizeWidth(width);
                })
            )
            .ChainCallback(notification, static (notification) => DestroyEntity(notification));
    }

    // Stopping all tweens (like on death) freezes notifications partway through, so they'd never go away on their own
    static void DismissNotificationsAfterTweensStopped() {
        foreach (Transform child in ui.notificationParent) {
            if (!child.gameObject.activeSelf) continue;
            if (!entities.lookup.TryGetValue(child.gameObject, out Entity notification)) continue;
            // Shrinks from whatever width it's at, since it might have been stopped partway through animating in
            float curWidth = child.GetComponent<NotificationUI>().backgroundParent.sizeDelta.x;
            AnimateNotificationOut(notification, curWidth);
        }
    }
    
    public static void FitPopupSize(RectTransform popupRect, params Rect[] rects) {
        float height = 0f;
        foreach (Rect rect in rects) {
            height += rect.height;
        }
        
        const int minHeight = 80;
        Rect newPopupRect = popupRect.rect;
        newPopupRect.height = Mathf.Clamp(height, minHeight, Mathf.Infinity);
        popupRect.sizeDelta = new(newPopupRect.width, newPopupRect.height);
    }
    
    public static void FitPopupSize(RectTransform popupRect, params ILayoutElement[] layouts) {
        float height = 0f;
        foreach (ILayoutElement layoutElm in layouts) {
            height += layoutElm.preferredHeight;
        }
        
        const int minHeight = 80;
        Rect newPopupRect = popupRect.rect;
        newPopupRect.height = Mathf.Clamp(height, minHeight, Mathf.Infinity);
        popupRect.sizeDelta = new(newPopupRect.width, newPopupRect.height);
    }
    
    public static void TweenPopUp(RectTransform popupRectTransform) {
        TweenSettings settings = new() {
            duration = 0.065f,
            ease = Ease.OutQuad,
        };
        Tween.Scale(popupRectTransform, Vector3.one * 0.75f, Vector3.one, settings);
    }
    
    // Maps unlocked since the last visit burn away their locked look to reveal themselves
    static void PlayPendingMapUnlockBurns() {
        MapSelection[] selectors = mapPanels.mapSelectionPanel.selectors;
        for (int i = 0; i < selectors.Length && i < config.maps.Count; i++) {
            MapData map = config.maps[i];
            if (!map.state.unlockRevealPending) continue;
            map.state.unlockRevealPending = false;

            MapSelection selector = selectors[i];
            const float delayBeforeBurn = 0.4f; // Gives the player a moment to see the map is still locked
            const float burnTime = 1.5f;
            const float revealTime = burnTime * 0.25f; // Same point that a skill upgrades during its burn

            Tween.Delay(delayBeforeBurn, () => {
                // Left the screen before it started, so just show it unlocked for next time
                if (!selector.isActiveAndEnabled) {
                    selector.SetState(map);
                    return;
                }
                selector.Burn(burnTime, curves.skillBurn, curves.skillBurnEmbers);
                PlayAudioClip(audio.burnClip);
                Tween.Delay(revealTime, () => selector.SetState(map, fadeIn: true));
            });
        }
    }
    
    public class UIHints {
        public readonly List<RectTransform> hoverableRectTransforms = new();
        public readonly List<InventorySlot> hoverableInventorySlots = new();
        public readonly Dictionary<RectTransform, string> descriptionLookup = new();
        public readonly Dictionary<RectTransform, Func<string>> descriptionCallbackLookup = new();
        public HintHoverInfo lastHintHoverInfo;
    }

    static UIHints uiHints = new();

    static void InitUIHints() {
        AddHint(inventories.player.slots[0], "Demon Eye Slot");
        AddHint(inventories.player.slots[1], "Backpack Slot");
        AddHint(inventories.player.slots[2], "Trinket Slot");
        
        const string quickUseDesc = "Items placed here are available on the hotbar during raids";
        AddHint(inventories.player.slots[3], quickUseDesc);
        AddHint(inventories.player.slots[4], quickUseDesc);
        AddHint(inventories.player.slots[5], quickUseDesc);
        AddHint(inventories.player.slots[6], quickUseDesc);
        AddHint(ui.quickUseHeaderText, quickUseDesc);
        
        AddHintWithCallback(inventories.eyeForge.slots[0], static () => {
            if (InTutorialFirstForge) {
                return "Place an Eyeball here to craft a Demon Eye";
            }
            return "Place an Eyeball or Demon Eye here to craft or level up a Demon Eye";
        });
        
        AddHintWithCallback(inventories.eyeForge.slots[1],  GetForgeSlotHint);
        AddHintWithCallback(inventories.eyeForge.slots[2],  GetForgeSlotHint);
        AddHintWithCallback(inventories.eyeForge.slots[3],  GetForgeSlotHint);
        AddHintWithCallback(inventories.eyeForge.slots[4],  GetForgeSlotHint);
        AddHintWithCallback(inventories.eyeForge.slots[5],  GetForgeSlotHint);
        
        static string GetForgeSlotHint() {
            if (forgeMode is ForgeMode.UpgradingDemonEye) {
                return "Blood Rune required for Demon Eye upgrade. Autofills on upgrade.";
            }
            return $"Place {DisplayNumber(1)} of {DisplayNumber(5)} Blood Runes here to craft a Demon Eye";
        }
        
        AddHint(ui.stashPanelHeaderText, "A place to keep all your items safe. Stashed items remain even after dying.");
        
        AddHintWithCallback(eyeForgePanel.forgeButton.rectTransform, static () => {
            if (PlayingForgeAnimation) {
                return string.Empty;
            }
            
            ForgeMode forgeMode = Game.forgeMode;
            ForgeError forgeError = Game.forgeError;
            Inventory eyeForgeInventory = inventories.eyeForge;
            
            if (forgeMode == ForgeMode.Empty) {
                return "Place an eyeball in the center to start the Demon Eye crafting process";
            }
            if (forgeError == ForgeError.ForgingButJustEye) {
                return $"Requires {DisplayNumber(5)} Blood Runes to craft a Demon Eye";
            }
            if (forgeError == ForgeError.ForgingButMissingUpgrades) {
                int curEyeUpgradeCount = GetInventoryItemCount(eyeForgeInventory) - 1;
                int eyeUpgradesStillNeeded = GameData.Config.demonEyeCoreUpgradeCount - curEyeUpgradeCount;
                if (eyeUpgradesStillNeeded == 1) {
                    return $"Requires {DisplayNumber(1)} more Blood Rune to craft a Demon Eye";
                }
                return $"Requires {DisplayNumber(eyeUpgradesStillNeeded)} more Blood Runes to craft a Demon Eye";
            }
            if (forgeError == ForgeError.ForgingButWithoutEye) {
                return "Missing eyeball in the center";
            }
            if (forgeError == ForgeError.PentagramLevelTooLow) {
                int pentegramLevelRequired = eyeForgeInventory.slots[0].itemInstance.DemonEyeLevel + 1;
                return $"Pentagram needs to be level {pentegramLevelRequired} to upgrade this Demon Eye";
            }
            if (forgeError == ForgeError.NeedsToOwnMoreEyeUpgrades) {
                return "Blood Rune requirements have not been met";
            }
            if (forgeMode == ForgeMode.UpgradingDemonEye) {
                return "Upgrade Demon Eye";
            }
            if (forgeMode == ForgeMode.PostForgeOrUpgrade) {
                return "Continue with upgrading the Demon Eye";
            }
            return "Craft Demon Eye";
        });
    }

    static void AddHint(InventorySlot slot, string description) {
        RectTransform rectTransform = slot.ui.rectTransform;
        Assert.IsFalse(uiHints.descriptionLookup.ContainsKey(rectTransform), "Hint RectTransform has already been added");
        uiHints.hoverableInventorySlots.Add(slot);
        uiHints.descriptionLookup.Add(rectTransform, description);
    }

    static void AddHint(RectTransform rectTransform, string description) {
        Assert.IsFalse(uiHints.descriptionLookup.ContainsKey(rectTransform), "Hint RectTransform has already been added");
        uiHints.hoverableRectTransforms.Add(rectTransform);
        uiHints.descriptionLookup.Add(rectTransform, description);
    }

    static void AddHintWithCallback(InventorySlot slot, Func<string> getDescriptionCallback) {
        RectTransform rectTransform = slot.ui.rectTransform;
        Assert.IsFalse(uiHints.descriptionLookup.ContainsKey(rectTransform), "Hint RectTransform has already been added");
        Assert.IsFalse(getDescriptionCallback == null, "Description callback should not be null");
        uiHints.hoverableInventorySlots.Add(slot);
        uiHints.descriptionCallbackLookup.Add(rectTransform, getDescriptionCallback);
    }

    static void AddHintWithCallback(RectTransform rectTransform, Func<string> getDescriptionCallback) {
        Assert.IsFalse(uiHints.descriptionLookup.ContainsKey(rectTransform), "Hint RectTransform has already been added");
        Assert.IsFalse(getDescriptionCallback == null, "Description callback should not be null");
        uiHints.hoverableRectTransforms.Add(rectTransform);
        uiHints.descriptionCallbackLookup.Add(rectTransform, getDescriptionCallback);
    }

    static void UpdateUIHints() {
        HintHoverInfo hoverInfo = UpdateHintHover();
        
        if (!hoverInfo.hoveringTransform) {
            HideHint();
            return;
        }
        
        const float hoverTimeUntilTooltip = 0.5f;
        bool spentEnoughTimeHovering = hoverInfo.timeSpentHovering >= hoverTimeUntilTooltip;
        
        if (spentEnoughTimeHovering) {
            ShowHint(hoverInfo);
        }
        else {
            HideHint();
        }
    }

    static void ShowHint(HintHoverInfo hoverInfo) {
        if (ui.hintPopup.gameObject.activeInHierarchy) {
            // This makes sure that hints that can change during runtime are always up to date when already showing
            if (uiHints.descriptionCallbackLookup.TryGetValue(hoverInfo.hoveringTransform, out Func<string> callback)) {
                ui.hintPopup.descText.text = callback.Invoke();
                
                // Hint callbacks that return nothing will make the hint hide
                if (string.IsNullOrEmpty(ui.hintPopup.descText.text)) {
                    HideHint();
                }
            }
            return;
        }
        
        Vector2 hoveredCenter = hoverInfo.hoveringTransform.WorldRect().center;
        Vector2 popupOffset = new(0f, hoverInfo.hoveringTransform.rect.height * 0.7f * CanvasScale);
        
        if (uiHints.descriptionLookup.TryGetValue(hoverInfo.hoveringTransform, out string desc)) {
            ui.hintPopup.Show(hoveredCenter + popupOffset, desc);
        }
        else if (uiHints.descriptionCallbackLookup.TryGetValue(hoverInfo.hoveringTransform, out Func<string> callback)) {
            string description = callback.Invoke();
            if (string.IsNullOrEmpty( description)) return;
            ui.hintPopup.Show(hoveredCenter + popupOffset, description);
        }
    }

    static void HideHint() {
        ui.hintPopup.Hide();
    }
    
    public struct HintHoverInfo {
        public RectTransform hoveringTransform;
        public float timeSpentHovering;
    }

    static HintHoverInfo UpdateHintHover() {
        HintHoverInfo info = new();
        Vector2 mousePos = PointerScreenPos;
        
        foreach (RectTransform element in uiHints.hoverableRectTransforms) {
            if (UpdateHintHoverInfoForRectTransform(element, mousePos, ref info)) break;
        }
        
        foreach (InventorySlot slot in uiHints.hoverableInventorySlots) {
            if (slot.itemInstance != null) continue; // Don't have hints show when slot has an item
            if (UpdateHintHoverInfoForRectTransform(slot.ui.rectTransform, mousePos, ref info)) break;
        }
        
        uiHints.lastHintHoverInfo = info;
        return info;
    }

    static bool UpdateHintHoverInfoForRectTransform(RectTransform element, Vector2 mousePos, ref HintHoverInfo info) {
        if (!element.gameObject.activeInHierarchy) return false;
        if (InNonInteractableCanvasGroup(element)) return false;

        Vector2 localMousePos = element.InverseTransformPoint(mousePos);
        Bounds localUiBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(element);
        if (!localUiBounds.Contains(localMousePos)) return false;
            
        info.hoveringTransform = element;
            
        bool hoveringOverPrevElement = info.hoveringTransform == uiHints.lastHintHoverInfo.hoveringTransform;
        if (hoveringOverPrevElement) {
            info.timeSpentHovering = uiHints.lastHintHoverInfo.timeSpentHovering + Time.unscaledDeltaTime; // Unscaled so hints work in the pause menu
        }
        else {
            info.timeSpentHovering = 0f;
        }
        
        return true;
    }

    static void InitInputPrompts() {
        List<InputPrompt> activePromptList = inputPrompts.hideoutPrompts;
        
        BindPromptToActiveList(0, inputs.select, inputs.sellSingleItem, inputs.place);
        BindPromptToActiveList(1, inputs.quickMove, inputs.sellStack);
        BindPromptToActiveList(2, inputs.splitStack, inputs.placeSingle);
        BindPromptToActiveList(3, inputs.cancel);

        activePromptList = inputPrompts.raidPrompts;

        BindPromptToActiveList(0, inputs.inventory);
        BindPromptToActiveList(1, inputs.select, inputs.place);
        BindPromptToActiveList(2, inputs.quickMove, inputs.quickDrop);
        BindPromptToActiveList(3, inputs.splitStack, inputs.placeSingle);
        BindPromptToActiveList(4, inputs.cancel);

        activePromptList = inputPrompts.hotBarPrompts;

        // Actions are set each frame, see UpdateHotBarPrompts
        foreach (InputPrompt prompt in inputPrompts.hotBarPrompts) {
            BindPromptToAction(prompt);
        }
        BindPromptToAction(inputPrompts.hotBarLeft);
        BindPromptToAction(inputPrompts.hotBarRight);
        // Keyboard and mouse can use them too, UpdateHotBarPrompts unbinds them when there's no selection
        inputPrompts.hotBarLeft.showWhenUsingDevice = InputPrompt.ShowWithDevice.All;
        inputPrompts.hotBarRight.showWhenUsingDevice = InputPrompt.ShowWithDevice.All;

        BindPromptToAction(hideoutTabs.toggleGroup.leftInputPrompt, inputs.menuTabLeft);
        BindPromptToAction(hideoutTabs.toggleGroup.rightInputPrompt, inputs.menuTabRight);
        
        BindPromptToAction(settings.toggleGroup.leftInputPrompt, inputs.menuTabLeft);
        BindPromptToAction(settings.toggleGroup.rightInputPrompt, inputs.menuTabRight);
        BindPromptToAction(settings.cancelRebindPrompt, inputs.cancelRebind);
        BindPromptToAction(settings.unbindPrompt, inputs.unbind);

        BindPromptToAction(eyeForgePanel.toggleButtonGroup.leftInputPrompt, inputs.menuSecondaryTabLeft);
        BindPromptToAction(eyeForgePanel.toggleButtonGroup.rightInputPrompt, inputs.menuSecondaryTabRight);
        
        BindPromptToAction(transactionPanel.transaction.toggleGroup.leftInputPrompt, inputs.menuSecondaryTabLeft);
        BindPromptToAction(transactionPanel.transaction.toggleGroup.rightInputPrompt, inputs.menuSecondaryTabRight);
        
        BindPromptToAction(questsPanel.toggleButtonGroup.leftInputPrompt, inputs.menuSecondaryTabLeft);
        BindPromptToAction(questsPanel.toggleButtonGroup.rightInputPrompt, inputs.menuSecondaryTabRight);
        
        void BindPromptToAction(InputPrompt prompt, params GameAction[] actions) {
            prompt.boundActions.AddRange(actions);
            if (!inputPrompts.allBoundPrompts.Contains(prompt)) {
                inputPrompts.allBoundPrompts.Add(prompt);
            }
        }

        void BindPromptToActiveList(int index, params GameAction[] actions) {
            BindPromptToAction(activePromptList[index], actions);
        }
    }

    static void UpdateInputPrompts() {
        foreach (InputPrompt prompt in inputPrompts.allBoundPrompts) {
            // Hidden while a higher layer has taken the action's binding, so only the winning action's prompt shows
            GameAction action = prompt.GetWinningAction();
            bool shouldShow = prompt.ShouldBeShowing(UsingController) && action != null;
            if (prompt.gameObject.activeSelf != shouldShow) {
                prompt.gameObject.SetActive(shouldShow);
            }
            if (action == null) continue;
            prompt.Set(action.GetCurrentDisplayGlyphs());
            prompt.SetLabel(action.label);
        }
    }

    static void EnableInteractionPrompt(Vector3 position, string interactionText, int soulsPrice = 0) {
        if (soulsPrice > 0) {
            Color soulsTextColor = curRaid.data.souls >= soulsPrice ? config.styles.soulCurrencyColor : config.styles.outOfStockCountColor;
            string soulCostString = $"<sprite=1>{ColorText(soulsPrice.ToString("N0"), soulsTextColor)}";
            interactionText += soulCostString;
        }
        
        InputPrompt prompt = ui.interactionPrompt;
        prompt.gameObject.SetActive(true);
        prompt.Set(inputs.interact.GetCurrentDisplayGlyphs());
        prompt.SetLabel(interactionText);
        prompt.transform.position = camera.main.WorldToScreenPoint(position);
    }

    static void DisableInteractionPrompt() {
        ui.interactionPrompt.gameObject.SetActive(false);
    }
    
    // Multiply canvas units (sizes and offsets authored at 1080p) by this to get screen pixels
    public static float CanvasScale => ui.mainCanvasRectTransform.lossyScale.x;
    public static bool ScreenIsSmall => Screen.height <= 1000;

    static void UIOnScreenSizeChanged() {
        ui.mainCanvasScaler.scaleFactor = Screen.height switch {
            >= 2160 => 1.4f,
            >= 1440 => 1.2f,
            >= 1080 => 1f, 
            >= 800 => 0.93f,
            >= 750 => 0.84f,
            >= 700 => 0.75f,
            >= 600 => 0.5f,
            >= 500 => 0.35f,
            _      => 0.2f,
        };
        
        foreach (ScreenScalingMaintainer maintainer in ui.screenScalingMaintainers) {
            maintainer.OnScreenSizeChanged(ui.mainCanvasScaler.scaleFactor);
        }
        
        const float UISpritePixelsPerUnit = 32f;
        const float UIAuthoredReferencePixelsPerUnit = 96f;
        float scale = ui.mainCanvasScaler.scaleFactor;
        float screenPixelsPerArtPixel = Mathf.Max(1f, Mathf.Round(UIAuthoredReferencePixelsPerUnit / UISpritePixelsPerUnit * scale));
        ui.mainCanvasScaler.referencePixelsPerUnit = UISpritePixelsPerUnit * screenPixelsPerArtPixel / scale;

        // Update global text size for smaller screens
        {
            FaceInfo faceInfo = ui.mainFontAsset.faceInfo;
            faceInfo.scale = ScreenIsSmall ? 1.15f : 1f;
            ui.mainFontAsset.faceInfo = faceInfo;
            TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, ui.mainFontAsset); // Tell text using this font to rebuild
        }

        // Update hideout margins for smaller screens
        {
            float margin = ScreenIsSmall ? 15f : 25f;
            hideoutTabs.parent.anchoredPosition = new(hideoutTabs.parent.anchoredPosition.x, -margin);
            ui.menuBackButton.rectTransform.anchoredPosition = new(ui.menuBackButton.rectTransform.anchoredPosition.x, margin);
            inputPrompts.hideoutParent.anchoredPosition = new(inputPrompts.hideoutParent.anchoredPosition.x, margin);
            
            float hideoutPanelSpacing = ScreenIsSmall ? 15f : 30f;
            ui.hideoutPanelsParent.GetComponent<HorizontalLayoutGroup>().spacing = hideoutPanelSpacing;
        }
        
        // Update in raid margins for smaller screens
        {
            float verticalMargin = ScreenIsSmall ? 15f : 25f;
            float horizontalMargin = ScreenIsSmall ? 15f : 50f;
            ((RectTransform)playerInfo.parent.transform).anchoredPosition = new(horizontalMargin, -verticalMargin);
            ((RectTransform)raidInfo.parent.transform).anchoredPosition = new(-horizontalMargin, -verticalMargin);
            
            float scaler = ScreenIsSmall ? 0.85f : 1f;
            playerInfo.parent.transform.localScale = Vector3.one * scaler;
            raidInfo.parent.transform.localScale = Vector3.one * scaler;
        }
        
        CheckToMoveCurrencyDisplays();
        Canvas.ForceUpdateCanvases();
    }

    static void CheckToMoveCurrencyDisplays() {
        Transform coins = playerInfo.coinsCurrencyParent.transform;
        Transform souls = playerInfo.soulsCurrencyParent.transform;

        bool useSmallScreenSpot = InHideout && ScreenIsSmall;
        if (useSmallScreenSpot && coins.parent != ui.currencyForSmallScreensParent) {
            coins.SetParent(ui.currencyForSmallScreensParent, worldPositionStays: false);
            souls.SetParent(ui.currencyForSmallScreensParent, worldPositionStays: false);
            return;
        }
        
        Transform currencyInfoParent = playerInfo.parent.transform;
        if (coins.parent != currencyInfoParent) {
            coins.SetParent(currencyInfoParent, worldPositionStays: false);
            souls.SetParent(currencyInfoParent, worldPositionStays: false);
            coins.SetSiblingIndex(2);
            souls.SetSiblingIndex(3);
        }
    }

    static float? _restoreInventoryPanelHeight;
    
    // We need to shorten the player and loot inventories for steamdeck, otherwise they overlap with the hotbar
    static void UpdateRaidInventoryPanelHeights() {
        _restoreInventoryPanelHeight ??= playerPanel.panelLayoutElement.preferredHeight;
        if (InRaid && ScreenIsSmall) {
            playerPanel.panelLayoutElement.preferredHeight = 625;
            ui.lootInventoryLayoutElement.preferredHeight = 625;
            return;
        } 
        playerPanel.panelLayoutElement.preferredHeight = _restoreInventoryPanelHeight.Value;
        ui.lootInventoryLayoutElement.preferredHeight = _restoreInventoryPanelHeight.Value;
    }
    
    public static void PlayTypewritterCharacterShowSound() {
        PlayAudioClip(audio.textCharAppearClip);
    }

}
