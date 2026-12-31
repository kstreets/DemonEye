using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;
using static GameData;
using Random = UnityEngine.Random;

public static partial class Game {
    static void InitHideout(GameState gameState) {
        hideoutState = gameState?.hideoutState ?? new();
        InitTrader(gameState);
        InitSkillsPanel();
        InitQuestPanel();
        SetPentagramFill(0f);
    }

    static void UpdateHideoutNotifiers() {
        bool oneOrMoreQuestsReadyToSubmit = false;
        foreach (QuestPackage questPkg in quests.activePkgs) {
            Quest quest = questPkg.questNode.curQuest;
            bool questIsComplete = QuestIsComplete(quest);
            oneOrMoreQuestsReadyToSubmit = questIsComplete || oneOrMoreQuestsReadyToSubmit;
            bool showingQuest = quests.presentingPkg == questPkg;
            questPkg.questToggleButton.notifier.SetActive(questIsComplete && !showingQuest);
        }
        hideoutTabs.questsButton.notifier.SetActive(oneOrMoreQuestsReadyToSubmit && !OnQuestsTab);
    }
    
    // ************************
    // Trader
    // ************************

    static void InitTrader(GameState gameState) {
        config.trader.state = gameState?.traderState ?? new();
        CheckForTraderRestock();
        MarkTraderItemsAsTraderOwned();
        CalculateAndSetTraderRepBars();
    }

    static void TraderOnExitRaid() {
        config.trader.state.raidsUntilRestock--;
        CheckForTraderRestock();
    }

    static void CheckForTraderRestock(bool forceRestock = false) {
        ref int raidsUntilRestock = ref config.trader.state.raidsUntilRestock;

        if (forceRestock) {
            raidsUntilRestock = 0;
        }
        
        if (raidsUntilRestock <= 0) {
            SetTradingSlot(null, tweenSize: false);
            FillTraderInventoryWithItems();
            raidsUntilRestock = config.gameplay.raidsPerTraderRestock;
        }

        if (raidsUntilRestock == 1) {
            traderPanel.itemRefreshTimeText.text = "Items restock after next raid";
            return;
        }
        traderPanel.itemRefreshTimeText.text = $"Items restock in {raidsUntilRestock} more raids";
    }

    static void IncreaseTraderRep(int repGain) {
        if (config.trader.ReachedMaxLevel()) return;

        int wouldGainLevels = config.trader.LevelsGainedFromXp(repGain);
        config.trader.state.reputation += repGain;
        
        bool increasedLevel = wouldGainLevels > 0;
        if (increasedLevel) {
            CheckForTraderRestock(forceRestock: true);
            ui.levelUpNotification.Show($"Reached Trader Level {config.trader.GetLevel()}");
        }
        CalculateAndSetTraderRepBars();
    }

    static void CalculateAndSetTraderRepBars() {
        int levelIndex = config.trader.GetLevel();
        
        if (config.trader.ReachedMaxLevel()) {
            SetTraderRepBarViewAsMaxLevel(traderPanel.repBar, levelIndex);
            SetTraderRepBarViewAsMaxLevel(questsPanel.traderRepBar, levelIndex);
            return;
        }

        float fill = config.trader.CurrentLevelCompletion();
        int repLeftToGo = config.trader.XpUntilNextLevel();
        SetTraderRepBarView(traderPanel.repBar, fill, repLeftToGo, levelIndex);
        SetTraderRepBarView(questsPanel.traderRepBar, fill, repLeftToGo, levelIndex);
    }

    static void SetTraderRepBarView(TraderRepBar bar, float fill, int repLeftToGo, int level) {
        bar.xpLevelFill.fillAmount = fill;
        bar.remainingXpText.text = $"{repLeftToGo} Rep Left";
        bar.levelText.text = $"Level {level}";
    }

    static void SetTraderRepBarViewAsMaxLevel(TraderRepBar bar, int level) {
        bar.xpLevelFill.fillAmount = 1f;
        bar.remainingXpText.text = string.Empty;
        bar.levelText.text = $"Level {level} (Max)";
    }

    public static void FillTraderInventoryWithItems() {
        ClearInventory(inventories.trader);
        int curTraderLevel = config.trader.GetLevel();
        
        float raritySkew = curTraderLevel switch { 
            0 => 0.13f, 
            1 => 0.25f, 
            2 => 0.40f,
            3 => 0.50f,
            _ => 0.60f,
        };
        
        float stockCountSkew = curTraderLevel switch { 
            0 => 0f, 
            1 => 0.12f, 
            2 => 0.20f,
            3 => 0.40f,
            4 => 0.60f,
            _ => 0.80f,
        };
        
        using var _ = ListPool<Item>.Get(out var items);
        GetUniqueItemsFromDropPool(dropPools.trader, traderInventoryColCount * traderInventoryRowCount, ref items, null);
        items = items.OrderBy(x => TraderTypeOrder(x.type)).ThenBy(x => x.type.name).ThenBy(x => x.GetRarity()).ThenBy(x => x.buyPrice).ToList();

        foreach (Item item in items) {
            if (item.traderSpawning.levelRequired > curTraderLevel) continue;

            int lowerRange = item.traderSpawning.stockRange.x;
            int maxUpperRange = item.traderSpawning.stockRange.y;
            int weightedUpperRange = lowerRange + ((maxUpperRange - lowerRange) / 2);
            while (weightedUpperRange < maxUpperRange && RollProbability(stockCountSkew)) {
                weightedUpperRange++;
            }
            int stackCount = Random.Range(lowerRange, weightedUpperRange + 1); // Int Random.Range excludes the max
            TryAddItemToInventory(inventories.trader, item, stackCount);
        }
        
        MarkTraderItemsAsTraderOwned();
    }
    
    // Any type not listed here gets placed after these, ordered by type name
    static int TraderTypeOrder(ItemType type) {
        ItemType[] typeOrder = { itemTypes.quickUse, itemTypes.backpack, itemTypes.wearableModifier, itemTypes.eyeUpgrade };
        for (int i = 0; i < typeOrder.Length; i++) {
            if (type == typeOrder[i]) return i;
            foreach (ItemType derivative in typeOrder[i].derivativeItemTypes) {
                if (derivative == type) return i;
            }
        }
        return typeOrder.Length;
    }

    static void MarkTraderItemsAsTraderOwned() {
        for (int i = 0; i < inventories.trader.slots.Length; i++) {
            InventorySlot slot = inventories.trader.slots[i];
            if (slot.itemInstance == null) continue;
            slot.itemInstance.traderOwned = true;
            slot.itemInstance.traderSlotIndex = i;
        }
    }

    static void ClearItemsAsTraderOwned(Inventory inventory) {
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) continue;
            slot.itemInstance.traderOwned = false;
            slot.itemInstance.traderSlotIndex = -1;
        }
    }

    static InventorySlot curTradingInventorySlot;

    static void SetTradingSlot(InventorySlot traderInventorySlot, bool tweenSize) {
        traderInventorySlot ??= inventories.trader.slots[0];
        
        curTradingInventorySlot?.ui.ClearSelectionUnderlay();
        curTradingInventorySlot = traderInventorySlot;
        curTradingInventorySlot?.ui.SetSelectionUnderlay();
        
        if (tweenSize && curTradingInventorySlot != null) {
            ItemUI itemUI = curTradingInventorySlot.ui.itemUI;
            Tween.PunchScale(itemUI.rectTransform, Vector3.one * 0.3f, 0.12f, 5f);
            PlayAudioClip(audio.itemSelectClip);
        }

        ItemInstance tradingItemInstance = curTradingInventorySlot?.itemInstance;
        transactionPanel.transaction.UpdateBuyItem(tradingItemInstance);
        if (tradingItemInstance != null && transactionState == TransactionState.Selling) {
            transactionPanel.transaction.toggleGroup.ManualyToggle(transactionPanel.transaction.buyToggle);
        }
    }

    static void ReduceTradingItemStock() {
        int slotIndex = curTradingInventorySlot.itemInstance.traderSlotIndex;
        ReduceItemCountInInventory(inventories.trader, slotIndex, keepOnEmpty: true);
    }

    enum TransactionState { Selling, Buying }

    static TransactionState transactionState;

    static void OnBuyTogglePressed() {
        transactionState = TransactionState.Buying;
        transactionPanel.inventoryParent.gameObject.SetActive(false);

        SetTradingSlot(curTradingInventorySlot, tweenSize: false);
        if (UsingControllerAsPointer) {
            SetControllerSelection(curTradingInventorySlot.ui.rectTransform);
        }

        // Move any selling items back to stash
        foreach (InventorySlot slot in inventories.transaction.slots) {
            if (slot.itemInstance == null) continue;
            TryAddItemToInventory(inventories.stash, slot.itemInstance);
        }
        ClearInventory(inventories.transaction);
    }

    // A controller has no way to click the buy tab while moving around, so landing on a trader item switches to buying
    static void CheckToSwitchToBuying(InventoryHoverInfo hoverInfo) {
        if (!UsingControllerAsPointer || !OnTradingTab || transactionState != TransactionState.Selling || IsDraggingItem) return;
        if (hoverInfo.inventory != inventories.trader || !PlayerMovedPointerThisFrame()) return;
        if (!TryGetItemFromHoverInfo(hoverInfo, out _)) return;
        SetTradingSlot(hoverInfo.inventory.slots[hoverInfo.slotIndex], tweenSize: false);
    }

    static void OnSellTogglePressed() {
        transactionState = TransactionState.Selling;
        transactionPanel.inventoryParent.gameObject.SetActive(true);
        curTradingInventorySlot?.ui.ClearSelectionUnderlay();

        // Move the controller pointer over to the stash from the traders inventory
        if (UsingControllerAsPointer && lastInventoryHoverInfo.inventory == inventories.trader) {
            SelectDefaultNavTarget();
        }
    }

    static void OnSellButtonPressed() {
        if (transactionState == TransactionState.Selling && GetInventoryItemCount(inventories.transaction) <= 0) return;
        int sellPrice = GetInventoryValue(inventories.transaction, InventoryValueType.Sell);
        player.state.coinCurrency += sellPrice;
        ClearInventory(inventories.transaction);
        SuppressInventoryPopup();
        PlayAudioClip(audio.cashRegisterClip);
        thisFrame.flags |= FrameFlags.SoldToTrader;
    }

    static void OnMoneyPurchaseButtonPressed() {
        if (transactionState == TransactionState.Buying && curTradingInventorySlot == null) return;
        Item curTradingItem = curTradingInventorySlot.itemInstance.ItemRef;
        int buyPrice = curTradingItem.buyPrice;
        if (player.state.coinCurrency >= buyPrice) {
            player.state.coinCurrency -= buyPrice;
            TryAddItemToInventory(inventories.stash, curTradingItem, 1);
            ReduceTradingItemStock();
            // After buying items we just make sure all items in stash are no longer trader owned
            ClearItemsAsTraderOwned(inventories.stash);
            TriggerTraderShopDialogue(TraderShopDialogueType.Purchase);
            PlayAudioClip(audio.purchaseClip);
        }
    }

    static void OnBarterPurchaseButtonPressed() {
        if (curTradingInventorySlot == null) return;

        Item curTradingItem = curTradingInventorySlot.itemInstance.ItemRef;
        if (!OwnsAllItemsOfCounts(curTradingItem.traderSpawning.barterRequirements)) return;
            
        RemoveOwnedItemsFromInventories(curTradingItem.traderSpawning.barterRequirements);
        TryAddItemToInventory(inventories.stash, curTradingItem, 1);
        ReduceTradingItemStock();
        TriggerTraderShopDialogue(TraderShopDialogueType.Purchase);
        PlayAudioClip(audio.purchaseClip);
    }

    static void UpdateTransactionUI() {
        if (!OnTradingTab) return;
        
        if (transactionState == TransactionState.Buying) {
            transactionPanel.transaction.UpdateBuyItem(curTradingInventorySlot?.itemInstance);
            transactionPanel.transaction.toggleGroup.ManualyToggleCosmetically(transactionPanel.transaction.buyToggle);
            transactionPanel.transaction.ClearSellPrice();
        }
        else if (transactionState == TransactionState.Selling) {
            int sellPrice = GetInventoryValue(inventories.transaction, InventoryValueType.Sell);
            if (thisFrame.flags.HasFlag(FrameFlags.SoldToTrader)) {
                transactionPanel.transaction.ClearSellPrice();
            }
            else {
                transactionPanel.transaction.UpdateSellPrice(sellPrice);
            }
            transactionPanel.transaction.toggleGroup.ManualyToggleCosmetically(transactionPanel.transaction.sellToggle);
            transactionPanel.transaction.sellButton.SetClickableState(GetInventoryItemCount(inventories.transaction) > 0);
        }
    }

    enum TraderShopDialogueType { Greeting, Purchase }

    static Tween traderDialogueTween;
    static string prevTraderDialogue;
    static int raidCountOnLastDialogueTrigger = -1;

    static void TriggerTraderShopDialogue(TraderShopDialogueType dialogueType) {
        bool canPlayNewDialogue = raidCountOnLastDialogueTrigger != curSession.raidsEntered;
        if (!canPlayNewDialogue) return;
        
        raidCountOnLastDialogueTrigger = curSession.raidsEntered;
        
        traderDialogueTween.Stop();
        traderPanel.shopTextTypewriter.gameObject.SetActive(false);

        // The delay just looks nice 
        traderDialogueTween = Tween.Delay(0.1f, () => {
            var typewriter = traderPanel.shopTextTypewriter;
            if (dialogueType == TraderShopDialogueType.Greeting) {
                string dialogue = traderGreetings.GetRandom(prevTraderDialogue);
                prevTraderDialogue = dialogue;
                typewriter.ShowText("{ffade}{shake}" + dialogue);
            }
            typewriter.gameObject.SetActive(true);
        });
    }
    
    // ************************
    // Eye Forge 
    // ************************

    enum ForgeMode { Empty, Forging, UpgradingDemonEye, PostForgeOrUpgrade, RepairingDemonEye, PostRepair }

    static ForgeMode forgeMode;

    enum ForgeError { Nothing, ForgingButJustEye, ForgingButWithoutEye, ForgingButMissingUpgrades, PentagramLevelTooLow, NeedsToOwnMoreEyeUpgrades, NeedsMoreShards }

    static ForgeError forgeError;
    static bool forgeModeChangedThisFrame;
    static bool ForgeIsOnCrafting => eyeForgePanel.forgingParent.activeInHierarchy;
    static bool ForgeIsOnLevelUp => eyeForgePanel.levelUpParent.activeInHierarchy;

    static void UpdateForgeState() {
        forgeModeChangedThisFrame = false;
        
        bool showingForge = eyeForgePanel.panel.gameObject.activeInHierarchy;
        if (!showingForge) return;

        int crucibleItemCount = GetInventoryItemCount(inventories.eyeForge);
        ItemInstance eyeSlotItemInstance = inventories.eyeForge.slots[0].itemInstance;
        
        ForgeMode prevForgeMode = forgeMode;
        
        bool tutorialEyePlacedBack = InTutorialFirstForge && crucibleItemCount == 1 && eyeSlotItemInstance is { isDemonEye: true }; // No upgrading in the tutorial
        if ((forgeMode == ForgeMode.PostForgeOrUpgrade && crucibleItemCount == 1) || tutorialEyePlacedBack) {
            forgeMode = ForgeMode.PostForgeOrUpgrade;
            forgeError = ForgeError.Nothing;
        }
        else if (crucibleItemCount <= 0) {
            forgeMode = ForgeMode.Empty;
            forgeError = ForgeError.Nothing;
        }
        else if (eyeSlotItemInstance is { isDemonEye: true } && eyeSlotItemInstance.brokenRunes != 0) {
            forgeMode = ForgeMode.RepairingDemonEye;
            bool canRepairAll = GetOwnedCountOfItem(config.gameplay.runeRepairItem) >= GetFullRepairCost(eyeSlotItemInstance);
            forgeError = canRepairAll ? ForgeError.Nothing : ForgeError.NeedsMoreShards;
        }
        else if (forgeMode == ForgeMode.PostRepair && eyeSlotItemInstance is { isDemonEye: true }) {
            forgeError = ForgeError.Nothing; // Stays until continuing, so the repaired runes don't turn straight into upgrade requirements
        }
        else if (eyeSlotItemInstance != null && eyeSlotItemInstance.isDemonEye) {
            forgeMode = ForgeMode.UpgradingDemonEye;
            if (eyeSlotItemInstance.DemonEyeLevel > hideoutState.pentagramLevelIndex) {
                forgeError = ForgeError.PentagramLevelTooLow;
            }
            else if (!OwnsEyeUpgradesRequiredToUpgradeDemonEye(eyeSlotItemInstance)) {
                forgeError = ForgeError.NeedsToOwnMoreEyeUpgrades;
            }
            else {
                forgeError = ForgeError.Nothing;
            }
        }
        else {
            forgeMode = ForgeMode.Forging;
            if (eyeSlotItemInstance != null && crucibleItemCount == 1) {
                forgeError = ForgeError.ForgingButJustEye;
            }
            else if (eyeSlotItemInstance == null) {
                forgeError = ForgeError.ForgingButWithoutEye;
            }
            else if (crucibleItemCount < inventories.eyeForge.slots.Length) {
                forgeError = ForgeError.ForgingButMissingUpgrades;
            }
            else {
                forgeError = ForgeError.Nothing;
            }
        }
        
        forgeModeChangedThisFrame = prevForgeMode != forgeMode;
        
        if (forgeModeChangedThisFrame) { // Clear the strict slot accepting from any previous upgrade session 
            foreach (InventorySlot slot in inventories.eyeForge.slots[1..]) {
                slot.ui.onlyAcceptedItem = null;
                slot.ui.acceptsNothing = forgeMode is ForgeMode.RepairingDemonEye;
            }
        }
        
        if (InTutorialFirstForge) return;
        bool shouldShowPlayerPanel = (forgeMode is ForgeMode.Empty or ForgeMode.PostForgeOrUpgrade) || forgeError is ForgeError.ForgingButJustEye;
        
        if (shouldShowPlayerPanel) {
            if (!ShowingPlayerPanel) {
                ToggleHideoutPanels(playerPanel.panel, eyeForgePanel.panel, stashPanel.panel);
                ToggleSlimPlayerPanel(true);
            }
        }
        else if (ShowingPlayerPanel) {
            ToggleHideoutPanels(eyeForgeDetailsPanel.panel, eyeForgePanel.panel, stashPanel.panel);
        }
    }

    static void UpdateForgePanel() {
        bool showingForge = eyeForgePanel.panel.gameObject.activeInHierarchy;
        if (!showingForge) return;
        
        int curPentagramLevel = hideoutState.pentagramLevelIndex + 1;
        if (eyeForgePanel.showingPentagramLevel != curPentagramLevel && !InTutorialFirstForge) {
            eyeForgePanel.panelTitle.text = $"Pentagram {ColorSprite(GetTextMeshRomanNumeralIndex(curPentagramLevel), config.styles.textColor)}";
            eyeForgePanel.subHeaderTextMesh.text = $"Unlocks Demon Eye Level {curPentagramLevel + 1}";
            eyeForgePanel.showingPentagramLevel = curPentagramLevel;
        }
        
        eyeForgePanel.forgeHintTextMesh.text = string.Empty;
        
        if (forgeMode != ForgeMode.UpgradingDemonEye && eyeForgePanel.animatingInUpgradesSequence.isAlive) {
            eyeForgePanel.animatingInUpgradesSequence.Complete();
        }
        
        if (ForgeIsOnCrafting && !PlayingForgeAnimation) {
            ButtonFeel forgeButton = eyeForgePanel.forgeButton;
            
            if (forgeMode is ForgeMode.PostForgeOrUpgrade) {
                if (InTutorialFirstForge) {
                    forgeButton.text.text = "Craft";
                    forgeButton.SetClickableState(false);
                }
                else {
                    forgeButton.text.text = "Continue";
                    forgeButton.SetClickableState(true);
                }
                return;
            }
            
            if (forgeMode is ForgeMode.RepairingDemonEye or ForgeMode.PostRepair) {
                UpdateForgeRepairDisplay();
                return;
            }
            
            forgeButton.text.text = forgeMode is ForgeMode.UpgradingDemonEye ? "Upgrade" : "Craft";
            
            if (forgeMode is ForgeMode.UpgradingDemonEye) {
                ItemInstance eyeItemInstance = inventories.eyeForge.slots[0].itemInstance;
                
                if (forgeError is ForgeError.PentagramLevelTooLow) {
                    int pentagramLevelNeeded = eyeItemInstance.DemonEyeLevel + 1;
                    eyeForgePanel.forgeHintTextMesh.text = $"Requires Pentagram level {pentagramLevelNeeded} to upgrade";
                }
                
                if (forgeModeChangedThisFrame) {
                    MoveEyeUpgradesOutOfForge();
                }
                
                var upgrades = ListPool<EyeUpgrade>.Get();
                GetDemonEyeCoreUpgrades(eyeItemInstance, ref upgrades);
                
                var upgradeCountLookup = DictionaryPool<EyeUpgrade, int>.Get();
                foreach (EyeUpgrade upgrade in upgrades) {
                    upgradeCountLookup.TryAdd(upgrade, 0);
                    upgradeCountLookup[upgrade]++;
                }
                
                for (int i = 0; i < upgrades.Count; i++) {
                    InventorySlot slot = inventories.eyeForge.slots[i + 1];
                    
                    bool alreadyPlacedUpgradeForThisSlot = slot.itemInstance != null;
                    if (alreadyPlacedUpgradeForThisSlot) continue;
                    
                    EyeUpgrade upgrade = upgrades[i];
                    int ownedCount = GetOwnedCountOfItem(upgrade, useLooseAugmentMatching: true);
                    slot.ui.SetPlaceHolderItemImage(upgrade.placeholderSprite);
                    slot.ui.onlyAcceptedItem = upgrade;
                    slot.ui.itemUI.UpdateOwnedVsRequiredCount(ownedCount, upgradeCountLookup[upgrade]);
                }
                
                if (forgeModeChangedThisFrame) { // Animate in the eye upgrades needed when changed to this mode
                    const float startDelay = 0.08f;
                    const float endDelay = 0.03f;
                    
                    eyeForgePanel.animatingInUpgradesSequence.Complete();
                    eyeForgePanel.animatingInUpgradesSequence = Sequence.Create();
                    Sequence seq = eyeForgePanel.animatingInUpgradesSequence;
                    
                    int curIndex = 0;
                    float curDelay = startDelay;
                    foreach (InventorySlot slot in inventories.eyeForge.slots[1..]) {
                        slot.ui.itemUI.gameObject.SetActive(false);
                        seq.Chain(Tween.Delay(slot.ui.itemUI, curDelay, static (itemUI) => {
                            itemUI.gameObject.SetActive(true);
                            TweenItemMove(itemUI);
                        }));
                        curDelay = Mathf.Lerp(startDelay, endDelay, ++curIndex / 5f);
                    }
                }
                
                ListPool<EyeUpgrade>.Release(upgrades);
                DictionaryPool<EyeUpgrade, int>.Release(upgradeCountLookup);
            }
            
            bool canForge = false;
            if (forgeMode == ForgeMode.Forging) {
                canForge = EverySlotHasAnItem(inventories.eyeForge);
            }
            if (forgeMode == ForgeMode.UpgradingDemonEye) {
                canForge = forgeError != ForgeError.PentagramLevelTooLow && EverySlotHasAnItem(inventories.eyeForge);
            }
            
            if (canForge && forgeButton.isDisabled) {
                forgeButton.Enable();
            }
            else if (!canForge && !forgeButton.isDisabled) {
                forgeButton.Disable();
            }
        }
        else if (ForgeIsOnLevelUp) {
            int upgradeIndex = hideoutState.pentagramLevelIndex;
            bool levelUpExists = config.eyeForgeUpgradePath.pathUpgrades.IndexInRange(upgradeIndex);
            
            if (levelUpExists) {
                List<ItemWithCount> itemRequirements = config.eyeForgeUpgradePath.pathUpgrades[upgradeIndex].requirements;
                eyeForgePanel.levelUpRequirementList.Show(itemRequirements);
                eyeForgePanel.levelUpButton.SetClickableState(OwnsAllItemsOfCounts(itemRequirements));
                eyeForgePanel.maxLevelReachedNotifier.SetActive(false);
            }
            else {
                eyeForgePanel.levelUpRequirementList.gameObject.SetActive(false);
                eyeForgePanel.levelUpButton.SetClickableState(false);
                eyeForgePanel.maxLevelReachedNotifier.SetActive(true);
            }
        }
    }

    // We want to remove any previously placed eye upgrades because the upgrade placehoder items will hide them.
    // Note we try to move the items to the Stash, but if not enough space, then the Player inventory, but if they are full then
    // we just do nothing because we don't have a safe way of moving the item, should probably dynamically add a slot in the case but eh.
    static void MoveEyeUpgradesOutOfForge() {
        for (int i = 1; i < inventories.eyeForge.slots.Length; i++) {
            if (inventories.eyeForge.slots[i].itemInstance != null) {
                MoveItemBetweenInventories(inventories.eyeForge, inventories.stash, i, MoveItemOption.FullStack);
            }
            if (inventories.eyeForge.slots[i].itemInstance != null) {
                MoveItemBetweenInventories(inventories.eyeForge, inventories.player, i, MoveItemOption.FullStack);
            }
        }
    }

    public const string ShardSprite = "<sprite=\"BloodRuneShard\" index=0>";

    // Shows the eye's runes in the slots, the broken ones grayed out with what they cost to repair
    static void UpdateForgeRepairDisplay() {
        if (forgeModeChangedThisFrame) {
            MoveEyeUpgradesOutOfForge();
        }
        
        ItemInstance eyeItemInstance = inventories.eyeForge.slots[0].itemInstance;
        int ownedShards = GetOwnedCountOfItem(config.gameplay.runeRepairItem);
        
        using var _ = ListPool<EyeUpgrade>.Get(out var upgrades);
        GetDemonEyeCoreUpgrades(eyeItemInstance, ref upgrades);
        for (int i = 0; i < upgrades.Count; i++) {
            InventorySlot slot = inventories.eyeForge.slots[i + 1];
            if (slot.itemInstance != null) continue;
            
            if (eyeItemInstance.RuneIsBroken(i)) {
                slot.ui.SetPlaceHolderItemImage(upgrades[i].placeholderSprite);
                slot.ui.itemUI.UpdateRepairCost(ownedShards, GetRuneRepairCost(upgrades[i]));
            }
            else {
                slot.ui.SetItem(upgrades[i], count: 1);
                slot.ui.itemUI.countText.text = "";
            }
        }
        
        ButtonFeel forgeButton = eyeForgePanel.forgeButton;
        if (forgeMode is ForgeMode.PostRepair) {
            forgeButton.text.text = "Continue";
            forgeButton.SetClickableState(true);
            return;
        }
        eyeForgePanel.forgeHintTextMesh.text = ColorText("Click a broken rune to repair it", config.styles.headerTextColor);
        forgeButton.text.text = $"Repair All {ShardSprite} {GetFullRepairCost(eyeItemInstance)}";
        forgeButton.SetClickableState(forgeError != ForgeError.NeedsMoreShards);
    }

    static void CheckToRepairRune(InventoryHoverInfo hoverInfo) {
        if (forgeMode != ForgeMode.RepairingDemonEye || hoverInfo.inventory != inventories.eyeForge) return;
        if (!inputs.select.WasPressedThisFrame()) return;
        
        const int firstRuneSlot = 1; // The eye is in the slot before it
        if (hoverInfo.slotIndex < firstRuneSlot || inventories.eyeForge.slots[hoverInfo.slotIndex].itemInstance != null) return;
        TryRepairRuneInForge(hoverInfo.slotIndex - firstRuneSlot);
    }

    static void RepairAllRunesInForge() {
        for (int i = 0; i < Config.demonEyeCoreUpgradeCount; i++) {
            TryRepairRuneInForge(i);
        }
    }

    static void TryRepairRuneInForge(int runeIndex) {
        ItemInstance eyeItemInstance = inventories.eyeForge.slots[0].itemInstance;
        if (!eyeItemInstance.RuneIsBroken(runeIndex)) return;
        if (IsDraggingItem) return; // Dragged shards count as owned but can't be spent
        
        using var _ = ListPool<EyeUpgrade>.Get(out var upgrades);
        GetDemonEyeCoreUpgrades(eyeItemInstance, ref upgrades);
        EyeUpgrade upgrade = upgrades[runeIndex];
        
        Item shard = config.gameplay.runeRepairItem;
        int cost = GetRuneRepairCost(upgrade);
        if (GetOwnedCountOfItem(shard) < cost) return;
        
        RemoveNumberOfOwnedItems(shard, cost);
        RepairRune(eyeItemInstance, runeIndex);
        PlayItemReveal(inventories.eyeForge.slots[runeIndex + 1].ui, new(upgrade), Vector2.zero);
        
        if (eyeItemInstance.brokenRunes == 0) {
            forgeMode = ForgeMode.PostRepair;
        }
    }

    static bool OwnsEyeUpgradesRequiredToUpgradeDemonEye(ItemInstance eyeItemInstance) {
        using var _ = ListPool<EyeUpgrade>.Get(out var upgrades);
        using var __ = ListPool<ItemWithCount>.Get(out var itemsWithCount);
        GetDemonEyeCoreUpgrades(eyeItemInstance, ref upgrades);
        ItemListToUniqueItemsWithCount(upgrades, ref itemsWithCount);
        return OwnsAllItemsOfCounts(itemsWithCount);
    }

    static void UpdateForgeInfoPanel() {
        if (!OnEyeForgeTab || !ShowingForgeDetailsPanel || PlayingForgeAnimation) return;
        
        TextMeshProUGUI panelText = eyeForgeDetailsPanel.panelHeaderText;
        DemonEyeDescList demonEyeDesc = eyeForgeDetailsPanel.demonEyeDesc;
        ItemInstance eyeSlotItemInstance = inventories.eyeForge.slots[0].itemInstance;
        
        panelText.text = "Details";
        eyeForgeDetailsPanel.upgradeHeader.SetActive(false);
        
        if (forgeMode is ForgeMode.RepairingDemonEye or ForgeMode.PostRepair) {
            panelText.text = forgeMode is ForgeMode.RepairingDemonEye ? "Repairing Demon Eye" : "Demon Eye Repaired";
            demonEyeDesc.UpdateDisplay(EyeUpgradeSetFromDemonEye(eyeSlotItemInstance), showCountsAsIncrease: false);
            if (forgeModeChangedThisFrame) {
                demonEyeDesc.SlideInElements();
            }
            return;
        }
        
        if (forgeMode == ForgeMode.UpgradingDemonEye) {
            panelText.text = "Upgrading Demon Eye";
            eyeForgeDetailsPanel.upgradeHeader.SetActive(true);
            eyeForgeDetailsPanel.upgradeFromNumeral.sprite = config.styles.RomanNumeralSprite(eyeSlotItemInstance.DemonEyeLevel);
            eyeForgeDetailsPanel.upgradeToNumeral.sprite = config.styles.RomanNumeralSprite(eyeSlotItemInstance.DemonEyeLevel + 1);
        }
        else {
            int eyeForgeInventoryCount = GetInventoryItemCount(inventories.eyeForge);
            int eyeUpgradeCount = forgeError == ForgeError.ForgingButWithoutEye ? eyeForgeInventoryCount : eyeForgeInventoryCount - 1;
            Color textColor = eyeUpgradeCount == Config.demonEyeCoreUpgradeCount ? config.styles.increaseDescColor : config.styles.decreaseDescColor;
            panelText.text = $"Previewing Upgrades {ColorText(eyeUpgradeCount.ToString(), textColor)}/{Config.demonEyeCoreUpgradeCount}";
        }
        
        using var _ = ListPool<int>.Get(out var uuids);
        
        if (forgeMode == ForgeMode.UpgradingDemonEye) {
            int curUpgradeCount = eyeSlotItemInstance.DemonEyeLevel * Config.demonEyeCoreUpgradeCount;
            for (int i = 0; i < curUpgradeCount; i++) {
                int index = i % Config.demonEyeCoreUpgradeCount;
                uuids.Add(eyeSlotItemInstance.nestedUuids[index]);
            }
            
            foreach (InventorySlot slot in inventories.eyeForge.slots[1..]) {
                if (slot.itemInstance == null) continue;
                uuids.Add(slot.itemInstance.itemOrInstanceUuid);
            }
        }
        
        if (forgeMode == ForgeMode.Forging) {
            foreach (InventorySlot slot in inventories.eyeForge.slots[1..]) {
                if (slot.itemInstance == null) continue;
                uuids.Add(slot.itemInstance.itemOrInstanceUuid);
            }
        }
        
        bool showCountsAsIncrease = forgeMode == ForgeMode.UpgradingDemonEye;
        demonEyeDesc.UpdateDisplay(EyeUpgradeSetFromIds(uuids), showCountsAsIncrease, animateChanges: forgeMode == ForgeMode.Forging);

        if (forgeModeChangedThisFrame && forgeMode == ForgeMode.UpgradingDemonEye) {
            demonEyeDesc.SlideInElements();
        }
    }

    static void OnForgeButtonPressed() {
        if (PlayingForgeAnimation) return;

        HideHint();
        SuppressInventoryPopup();
        
        if (forgeMode is ForgeMode.PostForgeOrUpgrade or ForgeMode.PostRepair) {
            forgeMode = ForgeMode.Empty;
            return;
        }
        if (forgeMode is ForgeMode.RepairingDemonEye) {
            RepairAllRunesInForge();
            return;
        }

        ItemInstance eyeItemInstance = inventories.eyeForge.slots[0].itemInstance;
        if (eyeItemInstance == null) return;
        
        eyeForgePanel.animatingInUpgradesSequence.Complete(); // In case we quickly upgrade while we are still animating in
        
        ButtonFeel forgeButton = eyeForgePanel.forgeButton;
        forgeButton.KeepPressed();
        forgeButton.text.text = forgeMode is ForgeMode.Forging ? "Crafting..." : "Upgrading...";
        
        PlayAudioClip(audio.startForgingClip);
        
        // if (forgeMode is ForgeMode.Forging) {
            PlayEyeForgeAnimation(OnEyeForgeAnimationFinished);
            // return;
        // }
        
        // using var _ = ListPool<EyeUpgrade>.Get(out var upgrades);
        // GetDemonEyeCoreUpgrades(eyeItemInstance, ref upgrades);
        //
        // const float startFillingUpgradesDelay = 0.2f;
        // const float perUpgradeFillDelay = 0.08f;
        // for (int i = 0; i < upgrades.Count; i++) {
        //     inventories.eyeForge.slots[i + 1].ui.ClearItem();
        //     Tween.Delay(upgrades[i], startFillingUpgradesDelay + (i * perUpgradeFillDelay), static (eyeUpgrade) => {
        //         ReduceOwnedCountOfItem(eyeUpgrade);
        //         Inventory eyeForgeInventory = inventories.eyeForge;
        //         InventorySlot slot = FindFirstEmptyInventorySlot(eyeForgeInventory);
        //         slot.itemInstance = new(eyeUpgrade);
        //         TweenItemMove(slot.ui.itemUI);
        //     });
        // }
        //
        // const float startForgeDelay = 0.2f;
        // float totalStartForgeDelay = startForgeDelay + ((upgrades.Count * perUpgradeFillDelay));
        // Tween.Delay(totalStartForgeDelay, static () => PlayEyeForgeAnimation(OnEyeForgeAnimationFinished));
    }

    static void OnEyeForgeAnimationFinished() {
        const int eyeSlotIndex = 0;
        
        ButtonFeel forgeButton = eyeForgePanel.forgeButton;
        forgeButton.StopKeepPressed();

        ItemInstance eyeSlotItemInstance = inventories.eyeForge.slots[eyeSlotIndex].itemInstance;
        using var _ = ListPool<ItemInstance>.Get(out var eyeUpgradeItemInstances);

        foreach (InventorySlot slot in inventories.eyeForge.slots) {
            slot.ui.itemUI.rectTransform.anchoredPosition = Vector2.zero;
            slot.ui.itemUI.rectTransform.localScale = Vector3.one;
            slot.ui.itemUI.forgeEffect.SetMaterialFill(1f);
                
            if (slot.itemInstance == null) continue;
                
            if (slot.ui.AcceptsItemType(itemTypes.eyeUpgrade)) {
                eyeUpgradeItemInstances.Add(slot.itemInstance);
            }
            slot.itemInstance = null;
        }
            
        InventorySlot eyeSlot = inventories.eyeForge.slots[eyeSlotIndex];
        if (eyeSlotItemInstance.isDemonEye) {
            UpgradeDemonEye(eyeSlotItemInstance, eyeUpgradeItemInstances);
            eyeSlot.itemInstance = eyeSlotItemInstance;
        }
        else {
            string demonEyeName = randomDemonEyeNames.GetRandom();
            ItemInstance newDemonEye = CreateNewDemonEyeItemInstance(demonEyeName, eyeUpgradeItemInstances);
            eyeSlot.itemInstance = newDemonEye;
        }
        thisFrame.data.forgedDemonEye = eyeSlot.itemInstance;

        // Shown right away so the reveal pops in the finished eye instead of whatever was there before the next refresh
        eyeSlot.ui.SetItem(eyeSlot.itemInstance);
        PlayItemReveal(eyeSlot.ui, eyeSlot.itemInstance, Vector2.zero);

        forgeMode = ForgeMode.PostForgeOrUpgrade;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // For trailers, crafts the eye in the forge while the upgrade slots cycle through each testing inventory's upgrades
    static void UpdateTrailerForgeMontage() {
        UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null || !keyboard.f10Key.wasPressedThisFrame) return;

        List<TestingInventory> montage = eyeForgePanel.trailerForgeMontage;
        ItemInstance eyeSlotItemInstance = inventories.eyeForge.slots[0].itemInstance;
        if (!OnEyeForgeTab || !ForgeIsOnCrafting || PlayingForgeAnimation || montage.Count == 0) return;
        if (eyeSlotItemInstance == null || eyeSlotItemInstance.isDemonEye) return;

        SetForgeUpgradesFromTestingInventory(montage[0], punch: false);
        forgeMode = ForgeMode.Forging; // The forge state only catches up next frame
        OnForgeButtonPressed();

        // Swaps spread across the pentagram fill, which takes 5.5s
        const float firstSwapTime = 1f;
        const float lastSwapTime = 3.5f;
        float swapInterval = (lastSwapTime - firstSwapTime) / Mathf.Max(montage.Count - 2, 1);
        for (int i = 1; i < montage.Count; i++) {
            Tween.Delay(montage[i], firstSwapTime + (i - 1) * swapInterval, static testingInventory => SetForgeUpgradesFromTestingInventory(testingInventory, punch: true));
        }
    }

    // Only swaps the items, so the forge animation tweens on the slots keep running
    static void SetForgeUpgradesFromTestingInventory(TestingInventory testingInventory, bool punch) {
        using var _ = ListPool<int>.Get(out var uuids);
        InventorySlot[] slots = inventories.eyeForge.slots;
        for (int i = 1; i < slots.Length; i++) {
            UuidScriptableObject upgrade = testingInventory.demonEyeUpgrades[i - 1];
            InventorySlot slot = slots[i];
            slot.itemInstance = upgrade != null ? new(upgrade) : null;
            if (slot.itemInstance == null) {
                slot.ui.ClearItem();
                continue;
            }
            
            slot.ui.SetItem(slot.itemInstance);
            uuids.Add(slot.itemInstance.itemOrInstanceUuid);
            if (punch) {
                Tween.PunchScale(slot.ui.rectTransform, Vector3.one * 0.15f, 0.2f);
            }
        }

        // The details panel stops updating while the forge animation plays, so it's set here without the slide animations
        if (ShowingPlayerPanel) { // Just the eye in the forge shows the player panel instead
            ToggleHideoutPanels(eyeForgeDetailsPanel.panel, eyeForgePanel.panel, stashPanel.panel);
        }
        Color countColor = uuids.Count == Config.demonEyeCoreUpgradeCount ? config.styles.increaseDescColor : config.styles.decreaseDescColor;
        eyeForgeDetailsPanel.panelHeaderText.text = $"Previewing Upgrades {ColorText(uuids.Count.ToString(), countColor)}/{Config.demonEyeCoreUpgradeCount}";
        eyeForgeDetailsPanel.upgradeHeader.SetActive(false);
        eyeForgeDetailsPanel.demonEyeDesc.UpdateDisplay(EyeUpgradeSetFromIds(uuids), showCountsAsIncrease: false, animateChanges: false);
    }
#endif

    static Sequence eyeForgeSequence;
    static bool PlayingForgeAnimation => eyeForgeSequence.isAlive || eyeForgePanel.forgeButton.beingKeptPressed;

    static void PlayEyeForgeAnimation(Action onAnimationEndCallback) {
        PlayAudioClip(audio.forgingClip);
        
        const float fillDuration = 5.5f;
        const float perUpgradeExplosionDelay = 0.2f;
        const float perUpgradeDissolveDelay = 0.6f;
        const float popOutDuration = 0.1f;

        float upgradeExplosionsDuration = perUpgradeExplosionDelay * (GetInventoryItemCount(inventories.eyeForge) - 1);
        float totalAnimationDuration = fillDuration + upgradeExplosionsDuration + popOutDuration;

        InventorySlot[] slots = inventories.eyeForge.slots;
        
        ItemInstance eyeInstance = inventories.eyeForge.slots[0].itemInstance;
        int demonEyeSpriteIndex = eyeInstance.isDemonEye ? eyeInstance.DemonEyeLevel : 0;
        slots[0].ui.itemUI.forgeEffect.SetIntoSprite(config.demonEyeLevels.items[demonEyeSpriteIndex].inventorySprite);
        slots[0].ui.itemUI.forgeEffect.UseSmoothing(false);
        
        Tween.Custom(0f, 1f, fillDuration, ease: Ease.Linear, onValueChange: static val => {
            SetPentagramFill(curves.pentagramFill.Evaluate(val));
        });
        
        Tween.Custom(1f, 0f, fillDuration * 0.3f, startDelay: totalAnimationDuration, ease: Ease.Linear, onValueChange: static val => {
            SetPentagramFill(curves.pentagramFill.Evaluate(val));
        });

        {
            Ease ease = Ease.Linear;
            float duration = 2.5f;
            
            Tween.Custom(slots[0], 1f, 0f, fillDuration * 0.85f, ease: Ease.OutCubic, startDelay: perUpgradeDissolveDelay, onValueChange: (targetSlot, val) => {
                targetSlot.ui.itemUI.forgeEffect.SetMaterialFill(val);
            });
            
            Tween.Custom(slots[1], 1f, 0f, duration, ease: ease, onValueChange: (targetSlot, val) => {
                targetSlot.ui.itemUI.forgeEffect.SetMaterialFill(val);
            });
            
            Tween.Custom(slots[2], 1f, 0f, duration, ease: ease, startDelay: perUpgradeDissolveDelay * 2, onValueChange: (targetSlot, val) => {
                targetSlot.ui.itemUI.forgeEffect.SetMaterialFill(val);
            });
            Tween.Custom(slots[5], 1f, 0f, duration, ease: ease, startDelay: perUpgradeDissolveDelay * 2, onValueChange: (targetSlot, val) => {
                targetSlot.ui.itemUI.forgeEffect.SetMaterialFill(val);
            });
            
            Tween.Custom(slots[3], 1f, 0f, duration, ease: ease, startDelay: perUpgradeDissolveDelay * 4, onValueChange: (targetSlot, val) => {
                targetSlot.ui.itemUI.forgeEffect.SetMaterialFill(val);
            });
            Tween.Custom(slots[4], 1f, 0f, duration, ease: ease, startDelay: perUpgradeDissolveDelay * 4, onValueChange: (targetSlot, val) => {
                targetSlot.ui.itemUI.forgeEffect.SetMaterialFill(val);
            });
        }
        
        for (int i = 0; i < slots.Length; i++) {
            InventorySlot slot = slots[i];
            if (slot.itemInstance == null) continue;

            RectTransform rectTransform = slot.ui.itemUI.rectTransform;

            // Use our own shake because primetween shake's curve does not work
            rectTransform.DoTweenShake(10f, 3.3f, totalAnimationDuration, curves.pentagramItemShake);

            Sequence sequence = Sequence.Create();

            bool isEyeSlot = i == 0;
            if (isEyeSlot) {
                sequence.Chain(Tween.Scale(rectTransform, Vector3.one, Vector3.one * 1.42f, new() {
                    duration = fillDuration,
                    ease = Ease.InCubic,
                }));
                
                sequence.ChainDelay(perUpgradeExplosionDelay);
                
                sequence.Chain(Tween.Scale(rectTransform, Vector3.one * 1.35f, Vector3.one, new() {
                    duration = popOutDuration,
                    ease = Ease.InOutBounce,
                }));
                
                sequence.Group(Tween.Delay(popOutDuration, () => {
                    SpawnEntityOneShot(entityPools.forgeExplosion, slot.ui.rectTransform.position, Quaternion.identity, eyeForgePanel.panel);
                    Tween.PunchScale(eyeForgePanel.panel, Vector3.one * 0.035f, 1f, 12f);
                }));
                
                eyeForgeSequence = sequence;
                eyeForgeSequence.OnComplete(onAnimationEndCallback);
            }
            else {
                sequence.Chain(Tween.Scale(rectTransform, Vector3.one, Vector3.one * 0.87f, new() {
                    duration = fillDuration,
                    ease = Ease.InCubic,
                }));
                
                sequence.ChainDelay(perUpgradeExplosionDelay + popOutDuration + 0.025f);
                
                sequence.ChainCallback(() => {
                    SpawnEntityOneShot(entityPools.forgeDust, slot.ui.rectTransform.position, Quaternion.identity, eyeForgePanel.panel);
                    Entity fractureParticles = SpawnEntity(entityPools.upgradeFractureParticles, slot.ui.rectTransform.position, Quaternion.identity, ui.mainCanvasRectTransform);
                    DestroyEntity(fractureParticles, 1.1f);
                });
            }
        }
    }

    static Sequence levelUpPentagramSequence;

    static void OnLevelUpPentagramPressed() {
        SuppressInventoryPopup();
        PlayAudioClip(audio.burnClip);
        
        levelUpPentagramSequence.Complete();
        levelUpPentagramSequence = Sequence.Create();
        
        eyeForgePanel.burnEffectImage.material.SetFloat(ShaderIds.completion, 0f);
        levelUpPentagramSequence.Group(
            Tween.Custom(eyeForgePanel.burnEffectImage, 0f, 1f, 1.5f, static (image, comp) => {
                image.material.SetFloat(ShaderIds.completion, comp);
            })
        );
        
        levelUpPentagramSequence.Group(
            Tween.Delay(0.25f, static () => {
                List<ItemWithCount> reqs = config.eyeForgeUpgradePath.pathUpgrades[hideoutState.pentagramLevelIndex].requirements;
                RemoveOwnedItemsFromInventories(reqs);
                hideoutState.pentagramLevelIndex++;
                SaveGameState();
            })
        );
        
        ui.levelUpNotification.Show($"Pentagram Level {hideoutState.pentagramLevelIndex + 2}", delay: 0.62f);
    }

    static void OnPentagramForgeTogglePressed() {
        eyeForgePanel.levelUpParent.SetActive(false);
        eyeForgePanel.forgingParent.SetActive(true);
    }

    static void OnPentagramLevelUpTogglePressed() {
        eyeForgePanel.levelUpParent.SetActive(true);
        eyeForgePanel.forgingParent.SetActive(false);
    }

    static void SetPentagramFill(float value) {
        eyeForgePanel.pentagramFillImage.material.SetFloat(ShaderIds.fill, value);
    }
    
    // ************************
    // Quests 
    // ************************
    
    public class QuestPackage {
        public QuestGraphRuntime.Node questNode;
        public QuestUI questUI;
        public ToggleButton questToggleButton;
    }

    static void InitQuestPanel() {
        questsPanel.scortchedOverlayImage.material.SetFloat(ShaderIds.opacity, 0f);
        
        const int questUiPoolSize = 6;
        for (int i = 0; i < questUiPoolSize; i++) {
            ReleaseQuestPackage(CreateQuestPackage());
        }
        
        FillActiveQuests();
        RefreshQuestDisplays();
    }

    // More than this pushes the controller input prompts off the quest panel
    const int maxActiveQuests = 4;

    // Unlocked quests past the limit wait until one is submitted
    static void FillActiveQuests() {
        HashSet<QuestGraphRuntime.Node> unlockedQuestNodes = new();
        foreach (QuestGraphRuntime.Node node in quests.graph.rootNode.nextNodes) {
            FindStartingQuestNodes(unlockedQuestNodes, node);
        }
        
        foreach (QuestGraphRuntime.Node questNode in unlockedQuestNodes) {
            if (quests.activePkgs.Count >= maxActiveQuests) break;
            if (QuestIsActive(questNode.curQuest)) continue;
            AddQuestToDisplay(questNode);
        }
    }

    static void FindStartingQuestNodes(HashSet<QuestGraphRuntime.Node> nodes, QuestGraphRuntime.Node curNode) {
        bool questHasBeenSubmitted = quests.stateLookupFromUuid[curNode.curQuest.uuid].submitted;
        
        if (!questHasBeenSubmitted) {
            nodes.Add(curNode);
            return;
        }
        
        foreach (QuestGraphRuntime.Node nextNode in curNode.nextNodes) {
            FindStartingQuestNodes(nodes, nextNode);
        }
    }

    public static void RefreshQuestDisplays() {
        if (quests.activePkgs.Count <= 0) return;

        if (quests.presentingPkg == null || quests.presentingPkg.questNode == null) {
            quests.presentingPkg = quests.activePkgs[0];
            questsPanel.toggleButtonGroup.ManualyToggle(quests.presentingPkg.questToggleButton);
        }
        
        foreach (QuestPackage questPackage in quests.activePkgs) {
            questPackage.questUI.gameObject.SetActive(false);
        }
        
        quests.presentingPkg.questUI.gameObject.SetActive(true);
        quests.presentingPkg.questUI.Display(quests.presentingPkg.questNode.curQuest);
        questsPanel.toggleButtonGroup.ManualyToggle(quests.presentingPkg.questToggleButton);
    }

    static void AddQuestToDisplay(QuestGraphRuntime.Node questNode) {
        QuestPackage questPackage = GetQuestPackage();
        questPackage.questNode = questNode;
        questPackage.questToggleButton.gameObject.SetActive(true);
        questPackage.questToggleButton.text.text = questNode.curQuest.title;
        quests.activePkgs.Add(questPackage);
    }

    static void RemoveQuestFromDisplay(QuestPackage questPackage) {
        quests.activePkgs.Remove(questPackage);
        ReleaseQuestPackage(questPackage);
    }

    static QuestPackage GetQuestPackage() {
        return quests.reservedPkgs.TryDequeue(out QuestPackage reserved) ? reserved : CreateQuestPackage();
    }

    static void ReleaseQuestPackage(QuestPackage package) {
        package.questUI.gameObject.SetActive(false);
        package.questToggleButton.gameObject.SetActive(false);
        package.questUI.completeButton.StopKeepPressed();
        package.questNode = null;
        quests.reservedPkgs.Enqueue(package);
    }

    static QuestPackage CreateQuestPackage() {
        QuestUI questUI = UnityEngine.Object.Instantiate(prefabs.quest, questsPanel.questsParent).GetComponent<QuestUI>();
        questUI.Init();
        
        ToggleButton toggle = UnityEngine.Object.Instantiate(prefabs.questSelectionToggle, questsPanel.questSelectionParent).GetComponent<ToggleButton>();
        questsPanel.toggleButtonGroup.Add(toggle);

        QuestPackage questPackage = new() {
            questNode = null,
            questUI = questUI,
            questToggleButton = toggle,
        };
            
        toggle.button.onClick.AddListener(() => OnQuestToggleClicked(questPackage));
        questUI.completeButton.AddListener(() => OnQuestCompleteClicked(questPackage));
        
        return questPackage;
    }

    static void OnQuestToggleClicked(QuestPackage questPackage) {
        quests.presentingPkg = questPackage;
        RefreshQuestDisplays();
    }

    static void OnQuestCompleteClicked(QuestPackage questPackage) {
        PlayAudioClip(audio.burnClip);
        
        QuestGraphRuntime.Node compQuestNode = questPackage.questNode;
        IncreaseTraderRep(compQuestNode.curQuest.traderReputationReward);
        compQuestNode.curQuest.state.submitted = true;
        
        foreach (ObjectiveData obj in questPackage.questNode.curQuest.objectives) {
            bool isFetch = obj.type is QuestObjectiveTypes.FetchByItem or QuestObjectiveTypes.FetchByType;
            if (isFetch && !obj.keepFetchedItems) {
                RemoveNumberOfOwnedItems(obj.targetItem, obj.targetValue);
            }
        }
        
        // Set to null so that we can show the newly unlocked quest, or keep it null
        // if there is none because RefreshQuestDisplays() will handle the null for us
        quests.presentingPkg = null;
        
        // Removed first so it frees its spot and RefreshQuestDisplays() doesn't choose it
        quests.activePkgs.Remove(questPackage);
        
        int activeCountBeforeFill = quests.activePkgs.Count;
        FillActiveQuests();
        if (quests.activePkgs.Count > activeCountBeforeFill) {
            quests.presentingPkg = quests.activePkgs[^1];
        }
        
        RefreshQuestDisplays();
        SaveGameState();
        
        questPackage.questToggleButton.gameObject.SetActive(false);
        questPackage.questUI.completeButton.KeepPressed();
        
        const float burnTime = 1.4f;
        const float scortchFadeTime = 1.6f;
        const float fadeScortchDelay = 0.6f;

        // Animate the black scortched overlay
        float aspect = questsPanel.scortchedOverlayImage.rectTransform.AspectRatio();
        questsPanel.scortchedOverlayImage.material.SetFloat(ShaderIds.aspectRatio, aspect);
        questsPanel.scortchedOverlayImage.material.SetFloat(ShaderIds.opacity, 1f);
        questsPanel.scortchedOverlayImage.rectTransform.SetAsLastSibling();
        Tween.Custom(1f, 0f, scortchFadeTime, startDelay: fadeScortchDelay, onValueChange: static (comp) => {
            questsPanel.scortchedOverlayImage.material.SetFloat(ShaderIds.opacity, comp);
        });
            
        // Burn the quest body
        questPackage.questUI.transform.SetAsLastSibling();
        questPackage.questUI.Burn(burnTime, curves.questBurn, curves.questBurnEmbers);
        
        // When done burning, release the quest package. The shader finishes a little early so we modify the duration.
        Tween.Delay(questPackage, burnTime, static (burningQuestPkg) => {
            RemoveQuestFromDisplay(burningQuestPkg); 
        });
    }

    static bool QuestIsActive(Quest quest) {
        foreach (QuestPackage activeQuestPackage in quests.activePkgs) {
            if (quest == activeQuestPackage.questNode.curQuest) {
                return true;
            }
        } 
        return false;
    }
    
    // ************************
    // Leveling Skills
    // ************************

    static void InitSkillsPanel() {
        skillsPanel.panel.hasteSkillRow.Init(skillUpgradePaths.haste.MaxLevel, 
            $"{DisplayProbIncrease(config.gameplay.movementSpeedIncPerLevel)} Movement Speed\n" +
            $"{DisplayProbIncrease(config.gameplay.lootingSpeedIncPerLevel)} Looting Speed\n" +
            $"{DisplayProbIncrease(config.gameplay.firerateIncPerLevel)} Rate of Fire"
        );
        skillsPanel.panel.intellectSkillRow.Init(skillUpgradePaths.intellect.MaxLevel, 
            $"{DisplayProbIncrease(config.gameplay.critChanceIncPerLevel)} Critical Strike Chance\n" +
            $"{DisplayMultiplierIncrease(config.gameplay.critMultiplierIncPerLevel)} Critical Strike Multiplier"
        );
        skillsPanel.panel.lifeBloodSkillRow.Init(skillUpgradePaths.lifeBlood.MaxLevel, 
            $"{DisplayIncrease(config.gameplay.healthIncPerLevel)} Max Health\n" +
            $"{DisplayProbIncrease(config.gameplay.itemHealingIncPerLevel)} Item Healing\n" +
            $"{DisplayProbIncrease(config.gameplay.healingSpeedIncPerLevel)} Healing Speed"
        );
        skillsPanel.panel.strengthSkillRow.Init(skillUpgradePaths.strength.MaxLevel, 
            $"{DisplayProbIncrease(config.gameplay.bleedResistIncPerLevel)} Bleed Resist\n" +
            $"{DisplayIncrease(config.gameplay.carryCapacityIncPerLevel)} Carry Capacity\n" +
            $"{DisplayMultiplierIncrease(config.gameplay.damageMultiplierIncPerLevel)} Damage"
        );
    }

    static void OnSkillLevelUpButtonPressed(SkillLevelUpRow skillRow, SkillUpgradePath upgradePath, int playerStatLevel) {
        UpgradeStatResult result = CanUpgradeSkill(upgradePath, playerStatLevel);
        if (result == UpgradeStatResult.CantAfford || result == UpgradeStatResult.AtMaxLevel) return;
        
        thisFrame.flags |= FrameFlags.SkillUpgraded;
        player.state.bankedSouls -= upgradePath.soulsNeededPerLevel[playerStatLevel];
        
        skillRow.levelUpButton.KeepPressed();
        string restoreText = skillRow.levelUpButton.text.text;
        skillRow.levelUpButton.text.text = "Leveling...";
        
        const float burnAnimationTime = 1.5f;
        skillRow.Burn(burnAnimationTime, curves.skillBurn, curves.skillBurnEmbers);
        PlayAudioClip(audio.burnClip);
        
        const float delayBeforeUpgradeHappens = burnAnimationTime * 0.23f;
        Tween.Delay(delayBeforeUpgradeHappens, () => 
        {
            if (upgradePath == skillUpgradePaths.haste) {
                player.state.hasteSkillLevel++;
            }
            else if (upgradePath == skillUpgradePaths.intellect) {
                player.state.intellectSkillLevel++;
            }
            else if (upgradePath == skillUpgradePaths.lifeBlood) {
                int prevFullPlayerHealth = FullPlayerHealth();
                player.state.lifeBloodSkillLevel++;
                int newFullPlayerHealth = FullPlayerHealth();
                player.health += newFullPlayerHealth - prevFullPlayerHealth;
            }
            else if (upgradePath == skillUpgradePaths.strength) {
                player.state.strengthSkillLevel++;
            }
        
            SaveGameState();
            RefreshSkillsPanel();
        });
        
        const float delayBetweenRapidUpgrades = burnAnimationTime * 0.65f;
        Tween.Delay(delayBetweenRapidUpgrades, () => 
        {
            skillRow.levelUpButton.StopKeepPressed();
            skillRow.levelUpButton.text.text = restoreText;
        });
    }

    static void RefreshSkillsPanel() {
        PlayerStatsPanel pStats = skillsPanel.playerStatsPanel;
        SkillsPanel skills = skillsPanel.panel;
        
        pStats.carryCapacityRow.statValueText.text = ((int)GetPlayerStat(PlayerStat.CarryCapacity)).ToString();
        pStats.critChanceRow.statValueText.text = DisplayProbNoColor(GetPlayerStat(PlayerStat.CritChance));
        pStats.critMultiRow.statValueText.text = DisplayMultiplierNoColor(GetPlayerStat(PlayerStat.CritMulti));
        pStats.damageRow.statValueText.text = DisplayMultiplierNoColor(GetPlayerStat(PlayerStat.DamageMulti));
        pStats.firerateRow.statValueText.text = DisplayProbNoColor(GetPlayerStat(PlayerStat.FireratePercentage));
        pStats.healthRow.statValueText.text = ((int)(GetPlayerStat(PlayerStat.Health))).ToString();
        pStats.healingSpeedRow.statValueText.text = DisplayProbNoColor(GetPlayerStat(PlayerStat.HealingSpeed));
        pStats.itemHealingRow.statValueText.text = DisplayProbNoColor(GetPlayerStat(PlayerStat.ItemHealing));
        pStats.lootingSpeedRow.statValueText.text = DisplayProbNoColor(GetPlayerStat(PlayerStat.LootingSpeed));
        pStats.movementSpeedRow.statValueText.text = DisplayProbNoColor(GetPlayerStat(PlayerStat.MovementSpeedPercentage));
        
        RefreshSkillRow(skills.hasteSkillRow, skillUpgradePaths.haste, player.state.hasteSkillLevel);
        RefreshSkillRow(skills.intellectSkillRow, skillUpgradePaths.intellect, player.state.intellectSkillLevel);
        RefreshSkillRow(skills.lifeBloodSkillRow, skillUpgradePaths.lifeBlood, player.state.lifeBloodSkillLevel);
        RefreshSkillRow(skills.strengthSkillRow, skillUpgradePaths.strength, player.state.strengthSkillLevel);
    }

    static void RefreshSkillRow(SkillLevelUpRow skillLevelRow, SkillUpgradePath upgradePath, int playerStatLevel) {
        UpgradeStatResult result = CanUpgradeSkill(upgradePath, playerStatLevel);
        if (result == UpgradeStatResult.AtMaxLevel) {
            skillLevelRow.RefreshAtMaxLevel(upgradePath.MaxLevel);
            return;
        }

        int soulsRequired = upgradePath.soulsNeededPerLevel[playerStatLevel];
        bool enableButton = result == UpgradeStatResult.Affordable;
        skillLevelRow.Refresh(playerStatLevel, upgradePath.MaxLevel, soulsRequired, enableButton);
    }

    enum UpgradeStatResult { CantAfford, Affordable, AtMaxLevel }

    static UpgradeStatResult CanUpgradeSkill(SkillUpgradePath upgradePath, int playerSkillLevel) {
        if (!upgradePath.soulsNeededPerLevel.IndexInRange(playerSkillLevel)) {
            return UpgradeStatResult.AtMaxLevel;
        }
        if (player.state.bankedSouls >= upgradePath.soulsNeededPerLevel[playerSkillLevel]) {
            return UpgradeStatResult.Affordable;    
        }
        return UpgradeStatResult.CantAfford;
    }
    
    public static string[] traderGreetings = new[] {
        "Can you actually buy something this time?",
        "Can I interest you in a pyramid scheme?",
        "Nice to see you haven't given up yet.",
        "Are you finished with those quests yet?",
        "You're becoming my favorite client. Only 174% markup for you!",
        "I have made investments that might ruin me financially.",
        "Chop chop! I got a nap scheduled in 10 minutes.",
    };
    
    public static string[] postTutorialTraderGreetings = new[] {
        "If you need more money you can always load up on loot at the Starting Grounds and sell it all.",
        "Have you read my book yet? My other clients say they highly recommend it.",
    };
    
}