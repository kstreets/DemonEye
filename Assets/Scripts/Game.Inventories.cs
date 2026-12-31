using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;
using Debug = UnityEngine.Debug;

public static partial class Game {
    
    [Serializable]
    public class ItemInstance {
        public int itemOrInstanceUuid;
        public List<int> nestedUuids;
        public int count = 1;
        
        public bool isDemonEye;
        public string demonEyeName;
        public int brokenRunes; // One bit per core rune slot, set while that rune is broken
        
        [NonSerialized] public bool notDiscovered;
        [NonSerialized] public bool traderOwned;
        [NonSerialized] public int traderSlotIndex;

        public Item ItemRef {
            get {
                if (demonEye.instanceFromItemId.ContainsKey(itemOrInstanceUuid)) {
                    return config.demonEyeLevels.items[DemonEyeLevel - 1];
                }
                
                bool found = res.lookup.TryGetValue(itemOrInstanceUuid, out UuidScriptableObject uuidObject);
                Assert.IsTrue(found, "ItemInstance uuid isn't a resource or a Demon Eye instance. Clone the ItemInstance instead of rebuilding it from ItemRef.");
                return uuidObject switch {
                    Item item => item,
                    Augment augment => augment.augmentedEyeUpgrade,
                    _ => null, 
                };
            }
        }
        
        // Demon Eyes all share the same item ref, so their rarity is the average rarity of the eye upgrades forged into them
        public Item.Rarity GetRarity() {
            if (!isDemonEye) return ItemRef.GetRarity();
            if (nestedUuids == null || nestedUuids.Count == 0) return Item.Rarity.Common;

            int raritySum = 0;
            foreach (int uuid in nestedUuids) {
                Item upgradeItem = res.lookup[uuid] switch {
                    Item item => item,
                    Augment augment => augment.augmentedEyeUpgrade,
                    _ => null,
                };
                raritySum += upgradeItem != null ? (int)upgradeItem.GetRarity() : 0;
            }
            return (Item.Rarity)Mathf.RoundToInt(raritySum / (float)nestedUuids.Count);
        }

        public bool IsFullStack => count == ItemRef.MaxStackCount;
        public int DemonEyeLevel => nestedUuids.Count / GameData.Config.demonEyeCoreUpgradeCount;
        
        public bool RuneIsBroken(int runeIndex) {
            int slotIndex = runeIndex % GameData.Config.demonEyeCoreUpgradeCount; // Upgrades repeat the same slots
            int slotBit = 1 << slotIndex;
            return (brokenRunes & slotBit) != 0;
        }
        
        public ItemInstance(UuidScriptableObject uuidObject = null, int count = 1) {
            if (uuidObject == null) return;
            this.itemOrInstanceUuid = uuidObject.uuid;
            this.count = count;
        }
        
        public ItemInstance Clone() {
            ItemInstance clonedItemInstance = new() {
                itemOrInstanceUuid = itemOrInstanceUuid,
                count = count,
                isDemonEye = isDemonEye,
                demonEyeName = demonEyeName,
                brokenRunes = brokenRunes,
                notDiscovered = notDiscovered,
                traderOwned = traderOwned,
                traderSlotIndex = traderSlotIndex,
            };

            if (nestedUuids != null) {
                foreach (int uuid in nestedUuids) {
                    clonedItemInstance.nestedUuids ??= new();     
                    clonedItemInstance.nestedUuids.Add(uuid);
                }
            }

            return clonedItemInstance;
        }
        
    }
    
    public class InventorySlot {
        public ItemInstance itemInstance;
        public InventorySlotUI ui;
    }

    public class Inventory {
        public InventorySlot[] slots;
        public RectTransform parent;
        public bool isLocked;
    }
    
    public const int playerPocketSize = 12;
    public const int playerQuickUseSize = 4;
    public const int playerEquipmentSize = 3;
    public const int traderInventoryColCount = 6;
    public const int traderInventoryRowCount = 5;
    
    public static Range playerStorageRange => new (playerEquipmentSize + playerQuickUseSize)..;
    static int NakedPlayerInventorySize => playerPocketSize + playerQuickUseSize + playerEquipmentSize;
    static bool PlayerInventoryIsOpen => playerPanel.panel.gameObject.activeInHierarchy;
    static bool LootInventoryIsOpen => ui.lootInventoryPanel.gameObject.activeInHierarchy;
    static bool StashInventoryIsOpen => stashPanel.panel.gameObject.activeInHierarchy;

    static void InitInventories(GameState gameState) {
        const int maxBackpackSize = 30;
        SpawnUiSlots(playerPanel.quickUseParent, playerQuickUseSize);
        SpawnUiSlots(playerPanel.pocketParent, playerPocketSize + maxBackpackSize);
        inventories.player = CreateInventory(playerPanel.panel, NakedPlayerInventorySize);

        InventorySlotUI[] quickUseSlots = playerPanel.quickUseParent.GetComponentsInChildren<InventorySlotUI>();
        foreach (InventorySlotUI slotUI in quickUseSlots) {
            slotUI.onlyAcceptedItemType = itemTypes.quickUse;
            slotUI.itemUI.placeholderSprite = config.styles.quickUsePlaceholderSprite;
        }
        
        const int stashInventorySize = 45;
        SpawnUiSlots(stashPanel.inventoryParent, stashInventorySize);
        inventories.stash = CreateInventory(stashPanel.inventoryParent, stashInventorySize);
       
        const int cachedLootInventorySize = 12;
        SpawnUiSlots(ui.lootInventoryParent, cachedLootInventorySize); 
        inventories.lootPtr = CreateInventory(ui.lootInventoryParent, cachedLootInventorySize);
        inventories.lootSlotUis = ui.lootInventoryParent.GetComponentsInChildren<InventorySlotUI>(true);

        const int traderInventorySize = traderInventoryRowCount * traderInventoryColCount;
        SpawnUiSlots(traderPanel.inventoryParent, traderInventorySize);
        inventories.trader = CreateInventory(traderPanel.inventoryParent, traderInventorySize);
        
        const int transactionInventorySize = 25;
        SpawnUiSlots(transactionPanel.inventoryParent, transactionInventorySize);
        inventories.transaction = CreateInventory(transactionPanel.inventoryParent, transactionInventorySize);

        const int crucibleInventorySize = GameData.Config.demonEyeCoreUpgradeCount + 1;
        SpawnUiSlots(eyeForgePanel.pentagramParent, crucibleInventorySize, prefabs.eyeForgeSlot);
        inventories.eyeForge = CreateInventory(eyeForgePanel.pentagramParent, crucibleInventorySize);
        SetupEyeForgeInventorySlots();

        if (gameState != null) {
            InitInventoryItems(gameState.playerInventoryItems, inventories.player);
            InitInventoryItems(gameState.stashInventoryItems, inventories.stash);
            InitInventoryItems(gameState.traderInventoryItems, inventories.trader);
            InitInventoryItems(gameState.forgeInventoryItems, inventories.eyeForge);
        }
        
        RefreshAllInventoryDisplays(); // Refreshing prevents single frame flickering when showing for first time
    }

    static void SetupEyeForgeInventorySlots() {
        int inventoryLength = inventories.eyeForge.slots.Length;
        for (int i = 0; i < inventoryLength; i++) {
            bool isCenterSlot = i == 0;
            InventorySlotUI slotUI = inventories.eyeForge.slots[i].ui;
            slotUI.disallowItemStacking = true;
            slotUI.onlyAcceptedItemType = isCenterSlot ? itemTypes.eye : itemTypes.eyeUpgrade;
            slotUI.itemUI.placeholderSprite = isCenterSlot ? config.styles.simpleEyePlaceholderSprite : config.styles.eyeUpgradePlaceholderSprite;
            slotUI.itemUI.forgeEffect.Init(isCenterSlot ? ForgeEffect.FillDirection.None : ForgeEffect.FillDirection.Up);

            if (isCenterSlot) {
                slotUI.gameObject.transform.position = eyeForgePanel.pentagramParent.position;
                continue;
            }
            
            float deg = 360f / (inventoryLength - 1) * (i - 1);
            Vector3 spawnDir = (Quaternion.AngleAxis(deg, Vector3.forward) * Vector2.up) * 180f;
            slotUI.gameObject.transform.position = eyeForgePanel.pentagramParent.position + spawnDir;
        }
    }

    static void InitInventoryItems(List<ItemInstance> itemInstances, Inventory inventory) {
        if (itemInstances == null) return;

        if (inventory == inventories.player && itemInstances.Count != inventory.slots.Length) {
            ChangeInventorySize(inventory, itemInstances.Count);
        }
        
        // Items can be null because we save all inventory slots, including empty ones
        for (int i = 0; i < itemInstances.Count; i++) {
            ItemInstance itemInstance = itemInstances[i];
            if (itemInstance == null) continue;
            if (!SavedItemStillExists(itemInstance)) {
                Debug.LogWarning($"Dropped a saved item that no longer exists, uuid {itemInstance.itemOrInstanceUuid}");
                itemInstances[i] = null;
                continue;
            }
            if (itemInstance.isDemonEye) {
                BuildAndRegisterDemonEye(itemInstance);
            }
        }
        
        CopyItemsToInventory(itemInstances, inventory);
    }
    
    // Items deleted or whose uuid changed since the save would throw when looked up
    static bool SavedItemStillExists(ItemInstance itemInstance) {
        // Demon Eyes get a new instance uuid on load, so only what's forged into them needs to exist
        if (itemInstance.isDemonEye) {
            if (itemInstance.nestedUuids == null) return false;
            foreach (int uuid in itemInstance.nestedUuids) {
                if (!res.lookup.ContainsKey(uuid)) return false;
            }
            return true;
        }
        return res.lookup.ContainsKey(itemInstance.itemOrInstanceUuid);
    }

    static void CopyItemsToInventory(List<ItemInstance> items, Inventory toInventory) {
        if (items == null || toInventory == null) return;
        
        for (int i = 0; i < toInventory.slots.Length; i++) {
            if (!toInventory.slots.IndexInRange(i) || !items.IndexInRange(i)) break;
            toInventory.slots[i].itemInstance = items[i];
        }
    }

    static InventorySlot[] CreateLootInventoryInstance(List<ItemInstance> inventoryItems) {
        var slots = new InventorySlot[inventories.lootPtr.slots.Length];
        
        for (int i = 0; i < inventories.lootPtr.slots.Length; i++) {
            ItemInstance itemInstance = null;
            if (inventoryItems.IndexInRange(i)) {
                itemInstance = inventoryItems[i];
            }
            slots[i] = new() {
                itemInstance = itemInstance,
                ui = inventories.lootSlotUis[i],
            };
        }
        
        return slots;
    }

    static InventorySlot[] CreateLootInventoryFromItems(List<Item> items, DropPool dropPool) {
        using var _ = ListPool<ItemInstance>.Get(out var itemInstances);
            
        foreach (Item item in items) {
            int stackCount = 1;
            int maxStackCount = item.GetDropOrigin(dropPool)?.maxStackCount ?? 1;

            const float minStackTaperRate = 0.05f;
            const float maxStackTaperRate = 0.95f;
            float x = Mathf.Clamp01(maxStackCount / 8f);
            float stackTaperRate = Mathf.Pow(1 - x, 3.5f); // Curve where higher possible stacks means higher value on [0, 1]
            stackTaperRate = Mathf.Clamp(stackTaperRate, minStackTaperRate, maxStackTaperRate);
            
            float taperingChance = Mathf.Lerp(GetDropChanceOfItem(item, curRaid.map, dropPool.usesMapRarityIncrease), 0f, stackTaperRate);
            while (stackCount < maxStackCount && RollProbability(taperingChance)) {
                stackCount++;
                taperingChance = Mathf.Lerp(taperingChance, 0f, stackTaperRate);
            }
            itemInstances.Add(new(item, stackCount) { notDiscovered = true });
        }
        
        return CreateLootInventoryInstance(itemInstances);
    }

    static bool AppendToLootInventory(InventorySlot[] lootSlots, Item item, int stackCount) {
        foreach (InventorySlot slot in lootSlots) {
            if (slot.itemInstance != null) continue;
            slot.itemInstance = new(item, stackCount) { notDiscovered = true };
            return true;
        }
        return false;
    }

    static void UpdateInventory() {
        CheckForEquipmentChange();
        HandleInventoryVisibility();

        if (NoOpenInventories()) {
            HideInventoryItemPopup();
            return;
        }
        
        KeepStashSorted();

        // Opening an inventory can be from an action that also has an inventory action meaning
        // so to prevent opening an inventory and doing something, we just stop early before doing something
        if (thisFrame.flags.HasFlag(GameData.FrameFlags.InventoryOpened)) return;

        InventoryHoverInfo invHoverInfo = UpdateInventoryHover();
        CheckToMoveItem(invHoverInfo);
        CheckToSwitchToBuying(invHoverInfo);
        CheckToRepairRune(invHoverInfo);

        bool draggingItem = UpdateInventoryDragAndDrop(invHoverInfo);
        if (draggingItem) {
            HideInventoryItemPopup();
        }
        else {
            UpdateInventoryItemPopup(invHoverInfo);
            CheckToConsumeItem(invHoverInfo);
        }
    }

    static void KeepStashSorted() {
        // Leaves the held item's slot empty until it's placed, so the stash doesn't shift under the cursor
        if (!StashInventoryIsOpen || IsDraggingItem) return;
        
        if (IsStashSorted(inventories.stash)) return;
        SortStash();
    }

    static void SortStash() {
        Inventory stash = inventories.stash;
        using var _ = ListPool<ItemInstance>.Get(out var sortingList);
        foreach (InventorySlot slot in stash.slots) {
            if (slot.itemInstance == null) continue;
            sortingList.Add(slot.itemInstance);
        }
        
        sortingList.Sort(CompareStashItems);
        MergeSortedStacks(sortingList);
        
        for (int i = 0; i < stash.slots.Length; i++) {
            stash.slots[i].itemInstance = i < sortingList.Count ? sortingList[i] : null;
        }
    }

    static bool IsStashSorted(Inventory stash) {
        ItemInstance previous = null;
        bool seenEmptySlot = false;
        
        foreach (InventorySlot slot in stash.slots) {
            ItemInstance item = slot.itemInstance;
            if (item == null) {
                seenEmptySlot = true;
                continue;
            }
            
            if (seenEmptySlot) {
                return false;
            }
            
            if (previous != null) {
                if (CompareStashItems(previous, item) > 0) {
                    return false;
                }
                if (CanMergeStacks(previous, item)) {
                    return false;
                }
            }
            previous = item;
        }
        
        return true;
    }

    static int CompareStashItems(ItemInstance x, ItemInstance y) {
        Item xItem = x.ItemRef;
        Item yItem = y.ItemRef;
        
        int result = string.Compare(xItem.type ? xItem.type.displayName : null, yItem.type ? yItem.type.displayName : null, StringComparison.Ordinal);
        if (result != 0) return result;
        
        result = yItem.GetRarity().CompareTo(xItem.GetRarity());
        if (result != 0) return result;
        
        result = string.Compare(xItem.displayName, yItem.displayName, StringComparison.Ordinal);
        if (result != 0) return result;
        
        result = x.itemOrInstanceUuid.CompareTo(y.itemOrInstanceUuid);
        if (result != 0) return result;
        
        return y.count.CompareTo(x.count);
    }

    static bool CanMergeStacks(ItemInstance into, ItemInstance from) {
        return into.itemOrInstanceUuid == from.itemOrInstanceUuid && into.count < into.ItemRef.MaxStackCount;
    }

    static void MergeSortedStacks(List<ItemInstance> sortedItems) {
        for (int i = 0; i < sortedItems.Count; i++) {
            ItemInstance into = sortedItems[i];
            int next = i + 1;
            
            while (next < sortedItems.Count && CanMergeStacks(into, sortedItems[next])) {
                ItemInstance from = sortedItems[next];
                int moveCount = Mathf.Min(into.ItemRef.MaxStackCount - into.count, from.count);
                into.count += moveCount;
                from.count -= moveCount;
                
                if (from.count <= 0) {
                    sortedItems.RemoveAt(next);
                }
                else {
                    next++;
                }
            }
        }
    }

    static void HandleInventoryVisibility() {
        if (!InRaid || !inputs.inventory.WasPressedThisFrame()) return;
        
        // Global action, so it's still active behind popups
        if (RaidFrozen || player.paused || ui.messagePopup.IsShowing) return;

        // On controller the inventory button also splits stacks, so it only opens the inventory and escape closes it
        if (UsingController && PlayerInventoryIsOpen) return;
        
        if (PlayerInventoryIsOpen) {
            ClosePlayerInventory(); 
        }
        else {
            OpenPlayerInventory();
        }
        if (LootInventoryIsOpen) {
            CloseLootInventory();
        }
    }

    static bool NoOpenInventories() {
        foreach (Inventory inventory in inventories.all) {
            if (inventory.parent.gameObject.activeInHierarchy) {
                return false;
            }
        }
        return true;
    }

    static InventoryHoverInfo? suppressedHoverInfo;
    static int suppressCaptureFrame = -1;

    static void SuppressInventoryPopup() {
        suppressedHoverInfo = null;
        suppressCaptureFrame = Time.frameCount + 1;
        HideInventoryItemPopup();
    }

    static bool IsInventoryPopupSuppressed(InventoryHoverInfo invHoverInfo) {
        if (suppressCaptureFrame != -1) {
            if (Time.frameCount < suppressCaptureFrame) {
                return true;
            }
            suppressCaptureFrame = -1;
            suppressedHoverInfo = invHoverInfo;
            return true;
        }

        if (!suppressedHoverInfo.HasValue) {
            return false;
        }

        bool inventoriesMatch = suppressedHoverInfo.Value.inventory == invHoverInfo.inventory;
        bool slotsMatch = suppressedHoverInfo.Value.slotIndex == invHoverInfo.slotIndex;
        if (inventoriesMatch && slotsMatch) {
            return true;
        }

        // The UI layout rebuilding can make it so we hover start hovering over something different 
        if (!PlayerMovedPointerThisFrame()) {
            suppressedHoverInfo = invHoverInfo;
            return true;
        }

        // Moved to a different slot so popups are back to normal
        suppressedHoverInfo = null;
        return false;
    }

    static void UpdateInventoryItemPopup(InventoryHoverInfo invHoverInfo) {
        if (IsInventoryPopupSuppressed(invHoverInfo)) {
            HideInventoryItemPopup();
            return;
        }

        bool hoveringOverItem = TryGetItemFromHoverInfo(invHoverInfo, out ItemInstance _);
        
        const float hoverTimeUntilTooltip = 0.5f;
        bool spentEnoughTimeHovering = invHoverInfo.timeSpentHovering >= hoverTimeUntilTooltip;
        
        if (hoveringOverItem && spentEnoughTimeHovering) {
            ShowInventoryItemPopup(invHoverInfo);
        }
        else {
            HideInventoryItemPopup();
        }
    }

    static void ShowInventoryItemPopup(InventoryHoverInfo info) {
        if (ui.itemDescPopupInv.gameObject.activeInHierarchy) return;

        InventorySlot hoveredSlot = info.inventory.slots[info.slotIndex];
        
        // Set popup position
        Vector2 popupPosition = Vector2.zero;
        Vector2 hoveredSlotCenter = hoveredSlot.ui.rectTransform.WorldRect().center;
        float halfPopupWidth = ui.itemDescPopupInv.rectTransform.rect.width / 2f;
        Vector2 popupOffset = new Vector2(45 + halfPopupWidth, 40) * CanvasScale;
        
        if (hoveredSlotCenter.x < ScreenCenter.x) {
            popupPosition = hoveredSlotCenter + popupOffset;
        }
        else {
            popupPosition = hoveredSlotCenter + new Vector2(-popupOffset.x, popupOffset.y);
        }
            
        ui.itemDescPopupInv.Show(hoveredSlot.itemInstance, popupPosition);
    }

    static void HideInventoryItemPopup() {
        if (!ui.itemDescPopupInv.IsShowing) return;
        ui.itemDescPopupInv.Hide();
        ui.mechanicDescPopup.nameText.text = string.Empty;
        ui.mechanicDescPopup.descText.text = string.Empty;
        ui.mechanicDescPopup.gameObject.SetActive(false);
        lastInventoryHoverInfo.timeSpentHovering = 0f;
    }

    static void CheckToMoveItem(InventoryHoverInfo invHoverInfo) {
        bool quickMove = inputs.quickMove.WasPressedThisFrame();
        bool singleSell = inputs.sellSingleItem.WasPressedThisFrame();
        bool stackSell = inputs.sellStack.WasPressedThisFrame();
        bool quickDrop = inputs.quickDrop.WasPressedThisFrame();

        if (!quickMove && !singleSell && !stackSell && !quickDrop) return;

        Inventory hoveredInventory = invHoverInfo.inventory;
        if (hoveredInventory == null || hoveredInventory.isLocked) return;
        
        if (!TryGetItemFromHoverInfo(invHoverInfo, out ItemInstance hoverdItemInstance)) return;
        if (NotAllowedToMoveOrPickupItem(invHoverInfo)) return;
        if (ClickedOnEquipedBackpackWithItems(invHoverInfo.inventory, invHoverInfo.slotIndex)) return;

        if (quickDrop) {
            DropItemFromInventory(hoverdItemInstance);
            RemoveItemFromInventory(hoveredInventory, invHoverInfo.slotIndex);
            SuppressInventoryPopup();
            return;
        }

        // When attempting to move items in stash, make it change to selling
        if (OnTradingTab && hoveredInventory == inventories.stash && transactionState == TransactionState.Buying) {
            OnSellTogglePressed();
        }

        MoveItemOption moveOption = singleSell ? MoveItemOption.Single : MoveItemOption.FullStack;
        Inventory destinationInventory = null;
        
        if (InRaid) {
            if (hoveredInventory == inventories.player && LootInventoryIsOpen) {
                destinationInventory = inventories.lootPtr;
            }
            else if (hoveredInventory == inventories.lootPtr) {
                destinationInventory = inventories.player;
            }
        }
        else if (OnCharacterTab) {
            if (hoveredInventory == inventories.player) {
                destinationInventory = inventories.stash;
            }
            else if (hoveredInventory == inventories.stash) {
                destinationInventory = inventories.player;
            }
        }
        else if (OnEyeForgeTab) {
            if (hoveredInventory == inventories.stash) {
                destinationInventory = inventories.eyeForge;
            }
            else if (hoveredInventory == inventories.eyeForge) {
                if (hoverdItemInstance.isDemonEye) { // We choose player if there is no eye equiped
                    // Note: This also allows the tutorial quick move to work
                    destinationInventory = inventories.player.slots[0].itemInstance == null ? inventories.player : inventories.stash;
                    if (destinationInventory == inventories.player) {
                        TweenItemMove(inventories.player.slots[0].ui.itemUI, force: true);
                    }
                }
                else {
                    destinationInventory = inventories.stash;
                }
            }
            else if (hoveredInventory == inventories.player) {
                destinationInventory = inventories.eyeForge;
            }
        }
        else if (OnTradingTab) {
            if (transactionState == TransactionState.Selling) {
                if (hoveredInventory == inventories.stash) {
                    destinationInventory = inventories.transaction;
                }
                else if (hoveredInventory == inventories.transaction) {
                    destinationInventory = inventories.stash;
                }
            }
        }

        if (destinationInventory == null) return;
        int countBeforeMove = hoverdItemInstance.count;
        MoveItemBetweenInventories(hoveredInventory, destinationInventory, invHoverInfo.slotIndex, moveOption);

        ItemInstance itemLeftInSlot = hoveredInventory.slots[invHoverInfo.slotIndex].itemInstance;
        bool movedPartOfStack = itemLeftInSlot != null && itemLeftInSlot.count < countBeforeMove;
        if (movedPartOfStack) {
            SuppressInventoryPopup();
        }
    }

    static void CheckToConsumeItem(InventoryHoverInfo invHoverInfo) {
        if (!inputs.useItem.WasPressedThisFrame()) return;
        // Consume is on the navigation stick's press, so ignore it while the stick is being pushed in case it was accidental
        if (UsingController && inputs.menuMove.ReadVector2().magnitude > GameData.ControllerNavigation.stickDeadzone) return;
        if (!TryGetItemFromHoverInfo(invHoverInfo, out ItemInstance hoveredItem)) return;
        if (hoveredItem.ItemRef.type != itemTypes.quickUse) return;
        HavePlayerConsumeItem(invHoverInfo.inventory, invHoverInfo.slotIndex);
        SuppressInventoryPopup(); // Annoying to have the popup still there after consuming
    }

    static bool TryGetItemFromHoverInfo(InventoryHoverInfo invHoverInfo, out ItemInstance hoveredItemInstance) {
        hoveredItemInstance = null;
        
        int hoveredSlot = invHoverInfo.slotIndex;
        Inventory hoveredInventory = invHoverInfo.inventory;
        
        if (hoveredInventory == null) return false;
        if (!hoveredInventory.slots.IndexInRange(hoveredSlot)) return false;
        if (hoveredInventory.slots[hoveredSlot].itemInstance == null) return false;
        if (hoveredInventory.slots[hoveredSlot].itemInstance.notDiscovered) return false;
        
        hoveredItemInstance = hoveredInventory.slots[hoveredSlot].itemInstance;
        return true;
    }

    static bool IsHoveredItemGrayedOut(InventoryHoverInfo invHoverInfo) {
        Assert.IsTrue(TryGetItemFromHoverInfo(invHoverInfo, out _), 
            $"Method requires that you're hovering over an item, call {nameof(TryGetItemFromHoverInfo)} before to make sure.");
        
        int hoveredSlot = invHoverInfo.slotIndex;
        Inventory hoveredInventory = invHoverInfo.inventory;
        return hoveredInventory.slots[hoveredSlot].ui.IsGrayedOut;
    }

    static bool NotAllowedToMoveOrPickupItem(InventoryHoverInfo info) {
        if (IsHoveredItemGrayedOut(info)) {
            return true;
        }
        // Because we wait to reduce the consumed inventory item count until the consuming tween has finished,
        // we can't drag it from its slot, why not just use decrement a reference to InventoryItem? Because when moving it 
        // between inventories the item reference may become stale.
        if (player.isConsumingItem && info.inventory == player.consumption.inventory && info.slotIndex == player.consumption.slotIndex) {
            return true;
        }
        if (info.inventory == inventories.eyeForge && PlayingForgeAnimation) {
            return true;
        }
        return false;
    }

    static void SpawnUiSlots(RectTransform parent, int numSlots, GameObject slotPrefab = null) {
        for (int i = 0; i < numSlots; i++) {
            UnityEngine.Object.Instantiate(slotPrefab ? slotPrefab : prefabs.inventorySlot, Vector3.zero, Quaternion.identity, parent);
        }
    }

    static Inventory CreateInventory(RectTransform uiParent, int slotCount) {
        Inventory inventory = new() {
            parent = uiParent,
            slots = new InventorySlot[slotCount],
        };
        inventory.slots.InitalizeWithDefault();
        LinkInventoryWithUiSlots(inventory);
        inventories.all.Add(inventory);
        return inventory;
    }

    static void LinkInventoryWithUiSlots(Inventory inventory) {
        InventorySlotUI[] slotUis = inventory.parent.GetComponentsInChildren<InventorySlotUI>(true);
        Assert.IsTrue(slotUis.Length >= inventory.slots.Length, $"Inventory needs {inventory.slots.Length} slot UIs but only has {slotUis.Length}");
        for (int i = 0; i < slotUis.Length; i++) {
            bool inUse = i < inventory.slots.Length;
            slotUis[i].gameObject.SetActive(inUse);
            if (!inUse) continue;
            inventory.slots[i].ui = slotUis[i];
        }
    }

    static void ChangeInventorySize(Inventory inventory, int newSlotCount) {
        bool expanding = newSlotCount > inventory.slots.Length;

        InventorySlot[] oldSlots = inventory.slots;
        inventory.slots = new InventorySlot[newSlotCount];
        inventory.slots.InitalizeWithDefault();

        int existingUiSlots = inventory.parent.GetComponentsInChildren<InventorySlotUI>(true).Length;
        if (newSlotCount > existingUiSlots) {
            SpawnUiSlots(inventory.parent, newSlotCount - existingUiSlots);
        }
        LinkInventoryWithUiSlots(inventory);
        int copyLength = expanding ? oldSlots.Length : inventory.slots.Length;
        for (int i = 0; i < copyLength; i++) {
            inventory.slots[i] = oldSlots[i];
        }
    }

    static bool IsEquipmentSlot(Inventory inventory, int slotIndex) {
        return inventory == inventories.player && slotIndex < playerEquipmentSize;
    }

    static bool EquipedBackpackHasItems() {
        int startingIndex = NakedPlayerInventorySize;
        for (int i = startingIndex; i < inventories.player.slots.Length; i++) {
            if (inventories.player.slots[i].itemInstance != null) {
                return true;
            }
        }
        return false;
    }

    static bool ClickedOnEquipedBackpackWithItems(Inventory inventory, int slotIndex) {
        if (inventory.slots[slotIndex].itemInstance.ItemRef.type != itemTypes.backpack) {
            return false;
        }
        return IsEquipmentSlot(inventory, slotIndex) && EquipedBackpackHasItems();
    }

    static ItemInstance prevEquippedEyeItemInstance;
    static ItemInstance prevEquippedBackpackItemInstance;
    static ItemInstance prevEquippedTrinketItemInstance;

    static void CheckForEquipmentChange() {
        ItemInstance curEyeItemInstance = inventories.player.slots[0].itemInstance;
        ItemInstance curBackpackItemInstance = inventories.player.slots[1].itemInstance;
        ItemInstance curTrinketItemInstance = inventories.player.slots[2].itemInstance;

        if (prevEquippedEyeItemInstance != curEyeItemInstance) {
            prevEquippedEyeItemInstance = curEyeItemInstance;
            DemonEyeInstance newDemonEye = curEyeItemInstance == null ? demonEye.empty : demonEye.instanceFromItemId[curEyeItemInstance.itemOrInstanceUuid];
            OnEquipDemonEye(newDemonEye, curEyeItemInstance);
        }
        
        if (prevEquippedBackpackItemInstance != curBackpackItemInstance) {
            prevEquippedBackpackItemInstance = curBackpackItemInstance;
            if (curBackpackItemInstance != null) {
                Assert.IsTrue(curBackpackItemInstance.ItemRef is BackpackItem);
                int backpackSize = (curBackpackItemInstance.ItemRef as BackpackItem)!.additionalStorageSlots;
                ChangeInventorySize(inventories.player, NakedPlayerInventorySize + backpackSize);
            }
            else {
                ChangeInventorySize(inventories.player, NakedPlayerInventorySize);
            }
        }
        
        if (prevEquippedTrinketItemInstance != curTrinketItemInstance) {
            prevEquippedTrinketItemInstance = curTrinketItemInstance;
            if (curTrinketItemInstance != null) {
                Assert.IsTrue(curTrinketItemInstance.ItemRef is Trinket);
                Trinket trinket = curTrinketItemInstance.ItemRef as Trinket;
                OnEquipTrinket(trinket);
            }
            else {
                OnEquipTrinket(null);
            }
        }
    }

    public struct InventoryHoverInfo {
        public Inventory inventory;
        public int slotIndex;
        public float timeSpentHovering;
    }

    static InventoryHoverInfo lastInventoryHoverInfo;

    static InventoryHoverInfo UpdateInventoryHover() {
        InventoryHoverInfo info = new();
        Vector2 mousePos = PointerScreenPos;
        
        foreach (Inventory inventory in inventories.all) {
            if (!inventory.parent.gameObject.activeInHierarchy) continue;
            if (InNonInteractableCanvasGroup(inventory.parent)) continue;

            Vector2 localMousePos = inventory.parent.InverseTransformPoint(mousePos);
            Bounds localUiBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(inventory.parent);
            if (!localUiBounds.Contains(localMousePos)) continue;
            
            info.inventory = inventory;
            info.slotIndex = GetHoveredInventorySlot(inventory);

            bool hoveringOverPrevSlot = info.inventory == lastInventoryHoverInfo.inventory && info.slotIndex == lastInventoryHoverInfo.slotIndex;
            if (hoveringOverPrevSlot && !IsDraggingItem) {
                info.timeSpentHovering = lastInventoryHoverInfo.timeSpentHovering + Time.deltaTime;
            }
            else {
                info.timeSpentHovering = 0f;
            }
            
            break;
        }

        lastInventoryHoverInfo = info;
        return info;
    }

    static int GetHoveredInventorySlot(Inventory inventory) {
        Vector2 mousePos = PointerScreenPos;
        for (int i = 0; i < inventory.slots.Length; i++) {
            RectTransform rectTrans = inventory.slots[i].ui.rectTransform;
            if (!rectTrans.gameObject.activeInHierarchy) continue;
            bool mouseInRect = RectTransformUtility.RectangleContainsScreenPoint(rectTrans, mousePos);
            if (mouseInRect) {
                return i;
            }
        }
        return -1;
    }

    static ItemInstance dragItemInstance;
    static InventoryHoverInfo startDragInfo;
    static bool IsDraggingItem => dragItemInstance != null;

    static bool UpdateInventoryDragAndDrop(InventoryHoverInfo hoverInfo) {
        if (inputs.cancel.WasPressedThisFrame()) {
            CancelItemDrag();
            return IsDraggingItem;
        }

        bool pickupInputUsed = inputs.select.WasPressedThisFrame() || inputs.splitStack.WasPressedThisFrame();
        bool placeInputUsed = inputs.place.WasPressedThisFrame() || inputs.placeSingle.WasPressedThisFrame();

        bool inventoryIsLocked = hoverInfo.inventory?.isLocked ?? false;
        
        if ((!pickupInputUsed && !placeInputUsed) || inventoryIsLocked) {
            return IsDraggingItem;
        }

        // We don't allow trader items to be picked up
        if (hoverInfo.inventory == inventories.trader && !IsDraggingItem) {
            if (TryGetItemFromHoverInfo(hoverInfo, out _)) {
                SetTradingSlot(hoverInfo.inventory.slots[hoverInfo.slotIndex], tweenSize: true);
                SuppressInventoryPopup(); // Its annoying to have the popup still show after selection
            }
            return IsDraggingItem;
        }

        // Selecting something in the stash while buying switches over to selling, so it can be put in the transaction panel.
        bool selectingStashItem = hoverInfo.inventory == inventories.stash && TryGetItemFromHoverInfo(hoverInfo, out _);
        if (!IsDraggingItem && OnTradingTab && transactionState == TransactionState.Buying && selectingStashItem) {
            OnSellTogglePressed();
        }

        // If we are putting trader items back, then we also don't want to pick up the items
        if (!IsDraggingItem && hoverInfo.inventory == inventories.transaction && transactionState == TransactionState.Buying) {
            MoveItemBetweenInventories(inventories.transaction, inventories.trader, hoverInfo.slotIndex, MoveItemOption.Single);
            return IsDraggingItem;
        }
        
        bool pickingUpItem = dragItemInstance == null;
        if (pickingUpItem && pickupInputUsed) {
            if (!TryGetItemFromHoverInfo(hoverInfo, out ItemInstance item)) {
                return IsDraggingItem;
            }

            if (NotAllowedToMoveOrPickupItem(hoverInfo)) {
                return IsDraggingItem;
            }
            
            if (ClickedOnEquipedBackpackWithItems(hoverInfo.inventory, hoverInfo.slotIndex)) {
                return IsDraggingItem;
            }

            bool splittingStack = inputs.splitStack.WasPressedThisFrame() && item.count > 1;
            if (splittingStack) {
                int firstHalf = item.count / 2;
                int secondHalf = item.count - firstHalf;
                
                dragItemInstance = item.Clone();
                dragItemInstance.count = secondHalf;
                
                AdjustItemCountInInventory(hoverInfo.inventory, hoverInfo.slotIndex, firstHalf);
            }
            else {
                dragItemInstance = item;
                RemoveItemFromInventory(hoverInfo.inventory, hoverInfo.slotIndex);
            }

            startDragInfo = hoverInfo;
            ui.dragAndDropItemUI.gameObject.SetActive(true);
            ui.dragAndDropItemUI.SetItem(dragItemInstance.ItemRef, dragItemInstance.count);
            TweenItemMove(ui.dragAndDropItemUI);
        }

        bool placingItem = !pickingUpItem;
        if (placingItem && placeInputUsed) {
            bool droppingItemInHideout = hoverInfo.inventory == null && InHideout;
            bool tryingToPlaceItemToSellWhileBuying = hoverInfo.inventory == inventories.transaction && transactionState == TransactionState.Buying;
            bool tryingToPlaceInTraderInventory = hoverInfo.inventory == inventories.trader;
            // bool tryingToPlaceWhileUpgradingDemonEye = hoverInfo.inventory == inventories.eyeForge && forgeMode == ForgeMode.UpgradingDemonEye;
            
            if (droppingItemInHideout || tryingToPlaceItemToSellWhileBuying || tryingToPlaceInTraderInventory) {
                TryAddItemToInventory(startDragInfo.inventory, dragItemInstance, startDragInfo.slotIndex);
                EndDragAndDropItem();
                return IsDraggingItem;
            }

            bool droppingItemInRaid = hoverInfo.inventory == null && InRaid;
            if (droppingItemInRaid) {
                bool droppingEntireStack = inputs.place.WasPressedThisFrame();
                if (droppingEntireStack) {
                    DropItemFromInventory(dragItemInstance);
                    dragItemInstance.count = 0;
                }
                else {
                    DropItemFromInventory(dragItemInstance, 1);
                    dragItemInstance.count--;
                    ui.dragAndDropItemUI.UpdateCount(dragItemInstance.count);
                }

                if (dragItemInstance.count <= 0) {
                    EndDragAndDropItem();
                }
                return IsDraggingItem;
            }

            // The stash sorts itself, so where an item is dropped in it doesn't matter, it just gets added
            bool droppingIntoStash = hoverInfo.inventory == inventories.stash;
            int dropSlotIndex = droppingIntoStash ? -1 : hoverInfo.slotIndex;
            
            bool swappingItems = false;
            ItemInstance swapItem = null;
            if (!droppingIntoStash && TryGetItemFromHoverInfo(hoverInfo, out swapItem)) {
                // The same item with room in its stack gets placed onto instead, which tops it up and keeps any leftovers dragging
                bool stackOntoSwapItem = swapItem.itemOrInstanceUuid == dragItemInstance.itemOrInstanceUuid
                    && !swapItem.IsFullStack && !hoverInfo.inventory.slots[hoverInfo.slotIndex].ui.disallowItemStacking;
                swappingItems = !stackOntoSwapItem && inputs.place.WasPressedThisFrame();
            }
            
            if (swappingItems && IsHoveredItemGrayedOut(hoverInfo)) {
                return IsDraggingItem;
            }
            
            if (swappingItems) {
                InventorySlot targetSlot = hoverInfo.inventory.slots[hoverInfo.slotIndex];
                if (targetSlot.ui.disallowItemStacking && dragItemInstance.count > 1) {
                    return IsDraggingItem;
                }
                if (!targetSlot.ui.AcceptsAllTypes && targetSlot.ui.onlyAcceptedItemType != dragItemInstance.ItemRef.type) {
                    return IsDraggingItem;
                }

                targetSlot.itemInstance = dragItemInstance;
                dragItemInstance = swapItem;
                ui.dragAndDropItemUI.SetItem(dragItemInstance.ItemRef, dragItemInstance.count);
                TweenItemMove(ui.dragAndDropItemUI);

                return IsDraggingItem;
            }

            bool placingSingleItemFromStack = inputs.placeSingle.WasPressedThisFrame();
            if (placingSingleItemFromStack) {
                ItemInstance singleItem = dragItemInstance.Clone();
                singleItem.count = 1;
                InventoryAddResult result = TryAddItemToInventory(hoverInfo.inventory, singleItem, dropSlotIndex, onlyVisibleSlots: true);

                dragItemInstance.count -= result.addedCount;
                if (dragItemInstance.count <= 0) {
                    EndDragAndDropItem();
                }
                else {
                    ui.dragAndDropItemUI.SetItem(dragItemInstance.ItemRef, dragItemInstance.count);
                    TweenItemMove(ui.dragAndDropItemUI);
                }
            }

            bool placingEntireStack = !placingSingleItemFromStack;
            if (placingEntireStack) {
                InventoryAddResult result = TryAddItemToInventory(hoverInfo.inventory, dragItemInstance, dropSlotIndex, onlyVisibleSlots: true);
                if (result.type == InventoryAddResult.ResultType.Success) {
                    EndDragAndDropItem();
                }
                else if (result.type == InventoryAddResult.ResultType.FailureToAddAll) {
                    dragItemInstance.count -= result.addedCount;
                    ui.dragAndDropItemUI.SetItem(dragItemInstance.ItemRef, dragItemInstance.count);
                    TweenItemMove(ui.dragAndDropItemUI);
                }
            }
        }

        return IsDraggingItem;
    }

    static void DropItemFromInventory(ItemInstance itemInstance, int count = -1) {
        Vector2 mouseWorldPos = camera.main.ScreenToWorldPoint(PointerScreenPos);
        Vector2 dropDir = (mouseWorldPos - (Vector2)player.position).normalized;
        
        int dropCount = count == -1 ? itemInstance.count : count;
        
        Vector3 endPos = player.position + RandomizeVectorAngle(dropDir, 20f) * 0.2f;
        Entity itemDropEntity = SpawnItemAsEntity(itemInstance.ItemRef, dropCount, player.position, Quaternion.identity);
        
        AddBounceEffect(itemDropEntity, endPos, 0.8f);
    }

    static void UpdateDragAndDropItemToCursor() {
        if (dragItemInstance == null) return;
        Vector2 mousePos = PointerScreenPos;
        if (UsingControllerAsPointer) {
            // Offset so the dragged item doesn't completely cover the selected slot
            mousePos += new Vector2(20f, -20f) * CanvasScale;
        }
        ui.dragAndDropItemUI.GetComponent<RectTransform>().position = mousePos;
    }

    static void EndDragAndDropItem() {
        if (dragItemInstance == null) return;
        dragItemInstance = null;
        ui.dragAndDropItemUI.ClearItem();
        ui.dragAndDropItemUI.gameObject.SetActive(false);
    }

    static void CancelItemDrag() {
        if (!IsDraggingItem) return;
        TryAddItemToInventory(startDragInfo.inventory, dragItemInstance, startDragInfo.slotIndex);
        EndDragAndDropItem();
    }

    public struct InventoryAddResult {
        public enum ResultType { Success, Failure, FailureToAddAll };
        public ResultType type;
        public int addedCount;
    }
    
    public static InventoryAddResult TryAddItemToInventory(Inventory inventory, Item item, int count, int slotIndex = -1, bool onlyVisibleSlots = false) {
        ItemInstance newItemInstance = new(item, count);
        return TryAddItemToInventory(inventory, newItemInstance, slotIndex, onlyVisibleSlots);
    }

    public static InventoryAddResult TryAddItemToInventory(Inventory inventory, ItemInstance itemInstance, int slotIndex = -1, bool onlyVisibleSlots = false) {
        if (inventory == inventories.stash) {
            return TryAddItemToStash(itemInstance, onlyVisibleSlots);
        }
        return AddItemToInventorySlots(inventory, itemInstance, slotIndex, onlyVisibleSlots);
    }

    static InventoryAddResult AddItemToInventorySlots(Inventory inventory, ItemInstance itemInstance, int slotIndex, bool onlyVisibleSlots) {
        InventoryAddResult result = new() { type = InventoryAddResult.ResultType.Failure };
        bool tweenSlots = inventory != inventories.stash; // The stash tweens after it re-sorts
        
        bool allowInfiniteStacking = inventory == inventories.trader;
        bool droppingItemInSpecificSlot = slotIndex != -1 && inventory != inventories.stash;

        using var _ = ListPool<InventorySlot>.Get(out List<InventorySlot> availableSlots);
        
        if (droppingItemInSpecificSlot) {
            availableSlots.Add(inventory.slots[slotIndex]);
        }
        else {
            availableSlots.AddRange(inventory.slots[..]);
        }
        
        if (onlyVisibleSlots) {
            availableSlots.RemoveAll(static slot => !slot.ui.gameObject.activeInHierarchy);
        }

        int remainingItemCount = itemInstance.count;

        // If we can stack the item then we just do that
        foreach (InventorySlot slot in availableSlots) {
            if (slot.itemInstance == null || slot.itemInstance.itemOrInstanceUuid != itemInstance.itemOrInstanceUuid) continue;
            if (slot.ui.disallowItemStacking || (!allowInfiniteStacking && slot.itemInstance.IsFullStack)) continue;

            if (tweenSlots) TweenItemMove(slot.ui.itemUI);
                
            if (allowInfiniteStacking) {
                slot.itemInstance.count += itemInstance.count;
                result.addedCount += itemInstance.count;
                result.type = InventoryAddResult.ResultType.Success;
                return result;
            }
            
            int overflowAmount = (remainingItemCount + slot.itemInstance.count) - slot.itemInstance.ItemRef.MaxStackCount;
            if (overflowAmount > 0) {
                int addCount = slot.itemInstance.ItemRef.MaxStackCount - slot.itemInstance.count;
                
                slot.itemInstance.count += addCount;
                remainingItemCount = overflowAmount;
                
                result.addedCount += addCount;
                result.type = InventoryAddResult.ResultType.FailureToAddAll;

                if (!droppingItemInSpecificSlot) continue;

                return result;
            }
            
            slot.itemInstance.count += remainingItemCount;
            result.addedCount += remainingItemCount;
            result.type = InventoryAddResult.ResultType.Success;
            
            return result;
        }

        // Otherwise add to empty inventory slot
        foreach (InventorySlot slot in availableSlots) {
            if (slot.itemInstance != null || slot.ui.SlotIsInactive) continue;

            if (!slot.ui.AcceptsItem(itemInstance.ItemRef)) continue;

            int newItemCount = allowInfiniteStacking ? remainingItemCount : Mathf.Clamp(remainingItemCount, 0, itemInstance.ItemRef.MaxStackCount);
            newItemCount = slot.ui.disallowItemStacking ? 1 : newItemCount;
            result.addedCount += newItemCount;

            ItemInstance newItemInstance = itemInstance.Clone();
            newItemInstance.count = newItemCount;
            slot.itemInstance = newItemInstance;
            
            if (tweenSlots) TweenItemMove(slot.ui.itemUI);
            
            bool movedEntireStack = newItemCount == remainingItemCount;
            result.type = movedEntireStack ? InventoryAddResult.ResultType.Success : InventoryAddResult.ResultType.FailureToAddAll;
            
            return result;
        }
        
        return result;
    }

    // The stash re-sorts after adding, so the tween goes on the slot the item ends up in rather than the one it was added to
    static InventoryAddResult TryAddItemToStash(ItemInstance itemInstance, bool onlyVisibleSlots) {
        bool placingFullStack = itemInstance.IsFullStack;
        InventoryAddResult result = AddItemToInventorySlots(inventories.stash, itemInstance, -1, onlyVisibleSlots);
        if (result.addedCount == 0) {
            return result;
        }

        SortStash();

        // Stacks of the same item sit together, fullest first. A placed full stack reads as the first one,
        // otherwise the last one is the stack that was topped up
        InventorySlot tweenSlot = null;
        foreach (InventorySlot slot in inventories.stash.slots) {
            if (slot.itemInstance == null || slot.itemInstance.itemOrInstanceUuid != itemInstance.itemOrInstanceUuid) continue;
            tweenSlot = slot;
            if (placingFullStack) break;
        }
        TweenItemMove(tweenSlot.ui.itemUI);
        
        return result;
    }

    static void TweenItemMove(ItemUI itemUI, bool force = false) {
        if (!force && !itemUI.gameObject.activeInHierarchy) return;
        Tween.PunchScale(itemUI.rectTransform, Vector3.one * 0.15f, 0.135f);
        PlayAudioClip(audio.itemMoveClip);
    }

    enum MoveItemOption { FullStack, Single }

    static void MoveItemBetweenInventories(Inventory fromInventory, Inventory toInventory, int slotIndex, MoveItemOption moveOption) {
        ItemInstance itemInstance = GetInventoryItem(fromInventory, slotIndex);
        if (itemInstance == null || itemInstance.notDiscovered) return;
        
        // If we are upgrading a demon eye we don't want to 'manually' be able to add any eye upgrades, as it would get confusing 
        // if (toInventory == inventories.eyeForge && forgeMode is ForgeMode.UpgradingDemonEye) return;
        
        int specificSlotToMoveTo = -1;
        if (fromInventory == inventories.transaction && toInventory == inventories.trader) {
            specificSlotToMoveTo = itemInstance.traderSlotIndex;
        }
        
        if (moveOption == MoveItemOption.Single) {
            ItemInstance newItemInstance = itemInstance.Clone();
            newItemInstance.count = 1;

            InventoryAddResult result = TryAddItemToInventory(toInventory, newItemInstance, specificSlotToMoveTo);
            if (result.type is InventoryAddResult.ResultType.Success or InventoryAddResult.ResultType.FailureToAddAll) {
                int keepItemCount = itemInstance.count - result.addedCount;
                AdjustItemCountInInventory(fromInventory, slotIndex, keepItemCount);
            }
            return;
        }

        MoveEntireItemStack(fromInventory, toInventory, slotIndex, specificSlotToMoveTo);
    }

    static void MoveEntireItemStack(Inventory fromInventory, Inventory toInventory, int fromSlotIndex, int toSlotIndex = -1) {
        ItemInstance itemInstance = GetInventoryItem(fromInventory, fromSlotIndex);
        if (itemInstance == null) return;

        InventoryAddResult moveResult = TryAddItemToInventory(toInventory, itemInstance, toSlotIndex);
        if (moveResult.type == InventoryAddResult.ResultType.Success) {
            RemoveItemFromInventory(fromInventory, fromSlotIndex);
        }
        else if (moveResult.type == InventoryAddResult.ResultType.FailureToAddAll) {
            int keepItemCount = itemInstance.count - moveResult.addedCount;
            AdjustItemCountInInventory(fromInventory, fromSlotIndex, keepItemCount);
        }
    }

    static Sequence transferToStashSequence;

    // Moves each pocket/backpack item over to the stash one at a time, starting slow and speeding up
    static void TransferPlayerInventoryToStash(Action onComplete = null) {
        if (transferToStashSequence.isAlive) return;
        CancelItemDrag();

        int itemCount = GetInventoryItemCountInRange(inventories.player, playerStorageRange);
        if (itemCount == 0) {
            onComplete?.Invoke();
            return;
        }

        const float firstItemGap = 0.1f;
        const float lastItemGap = 0.03f;

        transferToStashSequence = Sequence.Create();
        float itemDelay = 0f;
        int itemIndex = 0;

        (int offset, int length) = playerStorageRange.GetOffsetAndLength(inventories.player.slots.Length);
        for (int i = offset; i < offset + length; i++) {
            if (inventories.player.slots[i].itemInstance == null) continue;

            int slotIndex = i;
            transferToStashSequence.Group(Tween.Delay(itemDelay, () => {
                MoveItemBetweenInventories(inventories.player, inventories.stash, slotIndex, MoveItemOption.FullStack);
            }));

            float comp = itemCount > 1 ? itemIndex / (float)(itemCount - 1) : 0f;
            itemDelay += Mathf.Lerp(firstItemGap, lastItemGap, comp * comp); // Ease-in so the gaps shrink faster towards the end
            itemIndex++;
        }
        
        transferToStashSequence.OnComplete(() => onComplete?.Invoke());
    }

    static void ClearInventory(Inventory inventory) {
        for (int i = 0; i < inventory.slots.Length; i++) {
            RemoveItemFromInventory(inventory, i);
        }
        if (inventory == inventories.player) {
            CheckForEquipmentChange();
        }
    }

    static void RemoveItemFromInventory(Inventory inventory, int slotIndex) {
        ClearInventorySlot(inventory.slots[slotIndex]);
    }

    static void ClearInventorySlot(InventorySlot slot) {
        slot.itemInstance = null;
        slot.ui.ClearItem();
    }

    static void RemoveOwnedItemsFromInventories(List<ItemWithCount> itemWithCounts) {
        foreach (ItemWithCount itemWCount in itemWithCounts) {
            int removedCount = RemoveNumberOfItemsFromInventory(inventories.stash, itemWCount.item, itemWCount.count);
            if (removedCount != itemWCount.count) {
                int additionalRemoveCount = itemWCount.count - removedCount;
                RemoveNumberOfItemsFromInventory(inventories.player, itemWCount.item, additionalRemoveCount);
            }
        }
    }

    // Returns the count of items we removed
    static int RemoveNumberOfItemsFromInventory(Inventory inventory, Item item, int count) {
        int removedCount = 0;
        
        for (int i = 0; i < inventory.slots.Length; i++) {
            InventorySlot slot = inventory.slots[i];
            if (slot.itemInstance == null || slot.itemInstance.itemOrInstanceUuid != item.uuid) continue;
            
            if (slot.itemInstance.count >= count) {
                removedCount += count;
                AdjustItemCountInInventory(inventory, i, slot.itemInstance.count - count);
                return removedCount;
            }
            
            removedCount += slot.itemInstance.count;
            count -= slot.itemInstance.count;
            RemoveItemFromInventory(inventory, i);
        }
        
        return removedCount;
    }

    static void RemoveNumberOfOwnedItems(Item item, int count) {
        int removedCount = RemoveNumberOfItemsFromInventory(inventories.stash, item, count);
        if (removedCount != count) {
            int additionalRemoveCount = count - removedCount;
            removedCount += RemoveNumberOfItemsFromInventory(inventories.player, item, additionalRemoveCount);
        }
        Assert.IsTrue(removedCount == count, "Did not remove the specified number of item, this is bad");
    }

    static ItemInstance GetInventoryItem(Inventory inventory, int slotIndex) {
        if (slotIndex < 0 || slotIndex >= inventory.slots.Length) {
            return null;
        }
        return inventory.slots[slotIndex].itemInstance;
    }

    static int FindFirstInventorySlotOfItem(Inventory inventory, Item item) {
        for (int i = 0; i < inventory.slots.Length; i++) {
            InventorySlot slot = inventory.slots[i];
            if (slot.itemInstance == null) continue;
            if (slot.itemInstance.itemOrInstanceUuid == item.uuid) {
                return i;
            }
        }
        return -1;
    }

    static InventorySlot FindFirstEmptyInventorySlot(Inventory inventory) {
        for (int i = 0; i < inventory.slots.Length; i++) {
            InventorySlot slot = inventory.slots[i];
            if (slot.itemInstance == null) {
                return slot;
            }
        }
        return null;
    }

    // Returns true if we reduced the item to nothing
    static bool ReduceItemCountInInventory(Inventory inventory, int slotIndex, int reduction = 1, bool keepOnEmpty = false) {
        var item = GetInventoryItem(inventory, slotIndex);
        item.count -= reduction;
        if (item.count <= 0 && !keepOnEmpty) {
            RemoveItemFromInventory(inventory, slotIndex);
            return true;
        }
        return false;
    }

    static void AdjustItemCountInInventory(Inventory inventory, int slotIndex, int newCount) {
        ItemInstance itemInstance = GetInventoryItem(inventory, slotIndex);
        itemInstance.count = newCount;
        if (itemInstance.count <= 0) {
            RemoveItemFromInventory(inventory, slotIndex);
        }
    }

    public static void RefreshInventoryDisplay(Inventory inventory) {
        bool notBeingShown = !inventory.parent.gameObject.activeInHierarchy;
        if (notBeingShown) return;
        
        foreach (InventorySlot slot in inventory.slots) {
            slot.ui.ClearItem();
        }

        for (int i = 0; i < inventory.slots.Length; i++) {
            ItemInstance itemInstance = inventory.slots[i].itemInstance;
            if (itemInstance == null || itemInstance.notDiscovered) continue;
            inventory.slots[i].ui.SetItem(itemInstance);
        }
    }

    static void RefreshAllInventoryDisplays() {
        foreach (Inventory inventory in inventories.all) {
            RefreshInventoryDisplay(inventory);
        }
    }

    static void UpdateGraySlots() {
        if (OnEyeForgeTab) {
            foreach (InventorySlot slot in inventories.stash.slots) {
                if (slot.itemInstance == null) continue;
                Item item = slot.itemInstance.ItemRef;
                if (item.type != itemTypes.eye && item.type != itemTypes.demonEye && item.type != itemTypes.eyeUpgrade) {
                    slot.ui.ToggleGray();
                }
            }
        }
        if (OnTradingTab) {
            foreach (InventorySlot slot in inventories.trader.slots) {
                if (slot.itemInstance == null) continue;
                if (slot.itemInstance.count <= 0) {
                    slot.ui.ToggleOutOfStock();
                }
            }
        }
    }

    public static int GetInventoryItemCount(Inventory inventory) {
        int count = 0;
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) continue;
            count++;
        }
        return count;
    }
    
    public static int GetInventoryItemCountInRange(Inventory inventory, Range range) {
        int count = 0;
        (int offset, int length) = range.GetOffsetAndLength(inventory.slots.Length);
        for (int i = offset; i < offset + length; i++) {
            if (inventory.slots[i].itemInstance == null) continue;
            count++;
        }
        return count;
    }

    public static int GetItemCountInInventory(Inventory inventory, Item item) {
        int count = 0;
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) continue;
            if (slot.itemInstance.ItemRef.uuid == item.uuid) {
                count += slot.itemInstance.count;
            }
        }
        return count;
    }
    
    public static int GetItemCountInInventory(Inventory inventory, ItemType itemType) {
        int count = 0;
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) continue;
            if (slot.itemInstance.ItemRef.type == itemType) {
                count += slot.itemInstance.count;
            }
        }
        return count;
    }
    
    public static bool EverySlotHasAnItem(Inventory inventory) {
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) {
                return false;
            }
        }
        return true;
    }
    
    public static bool ReduceOwnedCountOfItem(Item item, int reductionCount = 1) {
        int slotIndex = FindFirstInventorySlotOfItem(inventories.stash, item);
        if (slotIndex != -1) {
            ReduceItemCountInInventory(inventories.stash, slotIndex, reductionCount);
            return true;
        }
        slotIndex = FindFirstInventorySlotOfItem(inventories.player, item);
        if (slotIndex != -1) {
            ReduceItemCountInInventory(inventories.player, slotIndex, reductionCount);
            return true;
        }
        return false;
    }

    public static int GetOwnedCountOfItem(Item item, bool useLooseAugmentMatching = false) {
        int itemCount = 0;
        itemCount += GetItemCountInInventory(inventories.stash, item);
        itemCount += GetItemCountInInventory(inventories.player, item);
        
        if (useLooseAugmentMatching && item.IsAugmented) {
            itemCount += GetItemCountInInventory(inventories.stash, item.augmentCreatedFrom.derivedFrom);
            itemCount += GetItemCountInInventory(inventories.player, item.augmentCreatedFrom.derivedFrom);
        }
        
        if (IsDraggingItem) {
            if (useLooseAugmentMatching) {
                itemCount += item.SharesSameBaseItemWith(dragItemInstance.ItemRef) ? dragItemInstance.count : 0;
            }
            else {
                itemCount += dragItemInstance.ItemRef == item ? dragItemInstance.count : 0;
            }
        }
        
        return itemCount;
    }
    
    public static int GetOwnedCountOfItem(ItemType itemType) {
        int itemCount = 0;
        itemCount += GetItemCountInInventory(inventories.stash, itemType);
        itemCount += GetItemCountInInventory(inventories.player, itemType);
        if (IsDraggingItem && dragItemInstance.ItemRef.type == itemType) {
            itemCount += dragItemInstance.count;
        }
        return itemCount;
    }

    static bool OwnsAllItemsOfCounts(List<ItemWithCount> itemsWithCounts) {
        foreach (ItemWithCount itemsWithCount in itemsWithCounts) {
            if (!OwnsSingleItemWithCount(itemsWithCount)) {
                return false;
            }
        }
        return true;
    }

    static bool OwnsSingleItemWithCount(ItemWithCount itemWithCount) {
        int itemCount = 0;
        itemCount += GetItemCountInInventory(inventories.stash, itemWithCount.item);
        itemCount += GetItemCountInInventory(inventories.player, itemWithCount.item);
        if (IsDraggingItem && dragItemInstance.ItemRef == itemWithCount.item) {
            itemCount += dragItemInstance.count;
        }
        return itemCount >= itemWithCount.count; 
    }

    static void ItemListToUniqueItemsWithCount<T>(List<T> items, ref List<ItemWithCount> itemsWithCounts) where T : Item {
        var itemCountLookup = DictionaryPool<T, int>.Get();
        foreach (T item in items) {
            itemCountLookup.TryAdd(item, 0);
            itemCountLookup[item]++;
        }
                
        var uniqueItems = HashSetPool<T>.Get();
        uniqueItems.UnionWith(items);
                
        foreach (T item in uniqueItems) {
            itemsWithCounts.Add(new() {
                item = item, 
                count = itemCountLookup[item],
            });
        }
        
        DictionaryPool<T, int>.Release(itemCountLookup);
        HashSetPool<T>.Release(uniqueItems);
    }

    static int GetInventoryWeight(Inventory inventory) {
        int weight = 0;
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) continue;
            weight += slot.itemInstance.ItemRef.Weight * slot.itemInstance.count;
        }
        return weight;
    }

    enum InventoryValueType { Buy, Sell }

    static int GetInventoryValue(Inventory inventory, InventoryValueType valueType) {
        int value = 0;
        foreach (InventorySlot slot in inventory.slots) {
            if (slot.itemInstance == null) continue;
            switch (valueType) {
                case InventoryValueType.Buy:
                    value += slot.itemInstance.ItemRef.type == itemTypes.demonEye ? GetDemonEyeSellPrice(slot.itemInstance) : slot.itemInstance.ItemRef.buyPrice * slot.itemInstance.count;
                    break;
                case InventoryValueType.Sell:
                    value += slot.itemInstance.ItemRef.type == itemTypes.demonEye ? GetDemonEyeSellPrice(slot.itemInstance) : slot.itemInstance.ItemRef.GetSellPrice() * slot.itemInstance.count;
                    break;
            }
        }
        return value;
    }

    static void OpenPlayerInventory() {
        if (PlayerInventoryIsOpen) return;
        thisFrame.flags |= GameData.FrameFlags.InventoryOpened;
        IgnoreHeldNavigationInput();
        playerPanel.panel.gameObject.SetActive(true);
        QuickFadeInHideout();
        Cursor.visible = ShowCursorInMenus;
    }

    static void ClosePlayerInventory() {
        playerPanel.panel.gameObject.SetActive(false);
        Cursor.visible = false;
        EndDragAndDropItem();
    }
    
    // Set from the Gameplay Testing window. Holds the asset GUID of the testing inventory
    public const string testingInventoryEditorPrefKey = "DemonEye_TestingInventory";

    static void LoadTestingInventoryFromSettings() {
#if UNITY_EDITOR
        string guid = UnityEditor.EditorPrefs.GetString(testingInventoryEditorPrefKey);
        if (string.IsNullOrEmpty(guid)) return;

        string assetPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
        TestingInventory testingInventory = UnityEditor.AssetDatabase.LoadAssetAtPath<TestingInventory>(assetPath);
        if (testingInventory == null) return;
        if (InTutorial) {
            // Its items make the tutorial think the starter items were already given, so they never show up
            Debug.LogError($"Testing inventory {testingInventory.name} is loaded during the tutorial, clear it in the Gameplay Testing window", testingInventory);
        }
        LoadTestingInventoryOntoPlayer(testingInventory);
#endif
    }
    
    public static void LoadTestingInventoryOntoPlayer(TestingInventory testingInventory) {
        ClearInventory(inventories.player);

        if (testingInventory.HasDemonEye) {
            List<ItemInstance> eyeUpgradeItemInstances = new();
            foreach (UuidScriptableObject eyeUpgrade in testingInventory.demonEyeUpgrades) {
                if (eyeUpgrade == null) continue;
                eyeUpgradeItemInstances.Add(new(eyeUpgrade));
            }

            if (eyeUpgradeItemInstances.Count != GameData.Config.demonEyeCoreUpgradeCount) {
                Debug.LogWarning($"Testing inventory Demon Eye has {eyeUpgradeItemInstances.Count}/{GameData.Config.demonEyeCoreUpgradeCount} eye upgrades", testingInventory);
            }

            ItemInstance demonEyeItemInstance = CreateNewDemonEyeItemInstance(randomDemonEyeNames.GetRandom(), eyeUpgradeItemInstances);
            TryAddItemToInventory(inventories.player, demonEyeItemInstance, 0);
        }
        if (testingInventory.backpack != null) {
            TryAddItemToInventory(inventories.player, testingInventory.backpack, 1, 1);
        }
        if (testingInventory.trinket != null) {
            TryAddItemToInventory(inventories.player, testingInventory.trinket, 1, 2);
        }

        // Equipping the backpack resizes the player inventory, which needs to happen before adding the items so they have room
        CheckForEquipmentChange();

        foreach (TestingInventory.TestItemInstance testItem in testingInventory.items) {
            if (testItem.item == null) continue;
            InventoryAddResult result = TryAddItemToInventory(inventories.player, testItem.item, testItem.count);
            if (result.type != InventoryAddResult.ResultType.Success) {
                Debug.LogWarning($"Only added {result.addedCount}/{testItem.count} of {testItem.item.name} to the player inventory", testingInventory);
            }
        }

        RefreshInventoryDisplay(inventories.player);
    }

    
}
