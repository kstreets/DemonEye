using System.Collections.Generic;
using UnityEngine.Assertions;
using UnityEngine.Pool;

public static partial class Game {
    
    public struct EquipedUpgradeInstance {
        public int uuid;
        public int stackCount;
        
        public EyeUpgrade EyeUpgrade => res.lookup[uuid] as EyeUpgrade;
        public void ApplyToEnemy(Enemy enemy) => EyeUpgrade.AddInstanceToEnemy(enemy, stackCount);
        public void ApplyToEye(DemonEyeInstance eyeInstance) => EyeUpgrade.AddInstanceToEye(eyeInstance, stackCount);
    }

    public struct EquipedAugmentInstance {
        public int uuid;
        public int stackCount;
        
        public Augment Augment => res.lookup[uuid] as Augment;
        public void ApplyToEnemy(Enemy enemy) => Augment.AddInstanceToEnemy(enemy, stackCount);
        public void ApplyToEye(DemonEyeInstance eyeInstance) => Augment.AddInstanceToEye(eyeInstance, stackCount);
    }
    
    public class DemonEyeInstance {
        public List<EquipedUpgradeInstance> upgradeInstances = new();
        public List<EquipedAugmentInstance> augmentInstances = new();
        
        public PenetrationEyeUpgrade.InstanceData? penetration;
        public ReflectingShotEyeUpgrade.InstanceData? reflectingShot;
        public ExplosionEyeUpgrade.InstanceData? explosion;
        public OverheatBlast.InstanceData? blast;
        public CannonShot.InstanceData? cannonShot;
        public BoneShatterEyeUpgrade.InstanceData? boneShatter;
        public PoisonEyeUpgrade.InstanceData? poison;
        public OptionalRef<SoulVolleyEyeUpgrade.InstanceData> soulVolley;
        public ScatterShotEyeUpgrade.InstanceData? scatterShot;
        
        public BleedCritAugment.InstanceData? bleedCritAugment;
        public DoubleCritAugment.InstanceData? doubleCritAugment;
        public DistanceDamageAugment.InstanceData? distanceDamage;
        public PenetrationDamageAugment.InstanceData? penetrationDamageAugment;
        public DoubleTapAugment.InstanceData? doubleTapAugment;
        public MultiProjectileCritAugment.InstanceData? multiProjectileCritAugment;
        public OverheatProcAugment.InstanceData? overheatProcAugment;
        public BrittleBonesAugment.InstanceData? brittleBonesAugment;
        public PiercingShardsAugment.InstanceData? piercingShardsAugment;
        public ReflectingDamageAugment.InstanceData? reflectingDamageAugment;
        public ChainReactionAugment.InstanceData? chainReactionAugment;
        public VolatileCritsAugment.InstanceData? volatileCritsAugment;
        public PlagueAugment.InstanceData? plagueAugment;
        public ToxicBlastAugment.InstanceData? toxicBlastAugment;
        public HeavyImpactAugment.InstanceData? heavyImpactAugment;
        public BloodthirstAugment.InstanceData? bloodthirstAugment;
        public ExecutionerAugment.InstanceData? executionerAugment;
        public SoulHarvestAugment.InstanceData? soulHarvestAugment;
        public HungrySoulsAugment.InstanceData? hungrySoulsAugment;
        public OverdriveAugment.InstanceData? overdriveAugment;
        public VoidStepAugment.InstanceData? voidStepAugment;
        public SplinterAugment.InstanceData? splinterAugment;
        public SeekingBounceAugment.InstanceData? seekingBounceAugment;
        public CriticalHemorrhageAugment.InstanceData? criticalHemorrhageAugment;
        public BleedingEdgeAugment.InstanceData? bleedingEdgeAugment;
        public SerratedShardsAugment.InstanceData? serratedShardsAugment;
        public ParalyticAugment.InstanceData? paralyticAugment;
        public InfectedWoundsAugment.InstanceData? infectedWoundsAugment;
        public SoulBombAugment.InstanceData? soulBombAugment;
        public ConcussiveBlastAugment.InstanceData? concussiveBlastAugment;
        public ShrapnelCannonAugment.InstanceData? shrapnelCannonAugment;
        
        public EquipedUpgradeInstance GetUpgradeInstance<T>() where T : EyeUpgrade {
            foreach (EquipedUpgradeInstance upgradeInstance in upgradeInstances) {
                if (upgradeInstance.EyeUpgrade is T) {
                    return upgradeInstance;
                }
            }
            Assert.IsTrue(false, $"DemonEye does not contain the upgrade {nameof(T)}");
            return new();
        }
    }

    static void InitDemonEye() {
        demonEye.equiped = demonEye.empty;
        demonEye.equipedItem = null;
    }
    
    // When starting a raid we want to re-apply the upgrade instances so any upgrade instance's tracking values get reset automatically
    static void DemonEyeOnRaidEnter() {
        if (demonEye.equiped != demonEye.empty) {
            AddDemonEyeUpgradesToInstance(demonEye.equiped);
        }
    }

    static void OnEquipDemonEye(DemonEyeInstance newDemonEye, ItemInstance newEyeItemInstance) {
        demonEye.equiped = newDemonEye;
        demonEye.equipedItem = newEyeItemInstance;
        curRaid.data.damaging.Reset();
        thisFrame.flags |= GameData.FrameFlags.DemonEyeChanged;
        AddDemonEyeUpgradesToInstance(newDemonEye);
    }

    public static ItemInstance CreateNewDemonEyeItemInstance(string demonEyeName, List<ItemInstance> eyeUpgradeItemInstances) {
        ItemInstance newDemonEyeItemInstance = new() {
            nestedUuids = new(),
            isDemonEye = true,
            demonEyeName = demonEyeName,
        };
        
        foreach (ItemInstance upgradeInstance in eyeUpgradeItemInstances) {
            newDemonEyeItemInstance.nestedUuids.Add(upgradeInstance.itemOrInstanceUuid);
        }
        
        BuildAndRegisterDemonEye(newDemonEyeItemInstance);
        return newDemonEyeItemInstance;
    }

    static void UpgradeDemonEye(ItemInstance demonEyeItem, List<ItemInstance> eyeUpgradeItemInstances) {
        foreach (ItemInstance upgradeInstance in eyeUpgradeItemInstances) {
            demonEyeItem.nestedUuids.Add(upgradeInstance.itemOrInstanceUuid);
        }

        DemonEyeInstance demonEyeInstance = CreateDemonEyeInstance(demonEyeItem);
        RegisterDemonEyeInstance(demonEyeItem, demonEyeInstance);
    }

    static void BuildAndRegisterDemonEye(ItemInstance itemInstance) {
        itemInstance.itemOrInstanceUuid = GenerateNewItemUuid();
        DemonEyeInstance demonEyeInstance = CreateDemonEyeInstance(itemInstance);
        RegisterDemonEyeInstance(itemInstance, demonEyeInstance);
    }

    static DemonEyeInstance CreateDemonEyeInstance(ItemInstance demonEyeItem) {
        List<EquipedUpgradeInstance> equipedUpgrades = new();
        List<EquipedAugmentInstance> equipedAugments = new();
        EyeUpgradeSet eyeUpgradeSet = EyeUpgradeSetFromIds(demonEyeItem.nestedUuids, demonEyeItem.raidAugmentUuids);
        
        foreach (EyeUpgradeSet.Element upgradeSetElm in eyeUpgradeSet.elements) {
            equipedUpgrades.Add(new() {
                uuid = upgradeSetElm.EyeUpgrade.uuid,
                stackCount = upgradeSetElm.upgradeCount,
            });
            
            if (upgradeSetElm.HasAugments) {
                foreach ((Augment augment, int count) in upgradeSetElm.augmentsAndCount) {
                    equipedAugments.Add(new() {
                        uuid = augment.uuid,
                        stackCount = count,
                    }); 
                }
            }
        }

        DemonEyeInstance newDemonEye = new() {
            upgradeInstances = equipedUpgrades,
            augmentInstances = equipedAugments,
        };
        AddDemonEyeUpgradesToInstance(newDemonEye);
        
        return newDemonEye;
    }

    static void AddDemonEyeUpgradesToInstance(DemonEyeInstance demonEyeInstance) {
        foreach (EquipedUpgradeInstance upgradeInstance in demonEyeInstance.upgradeInstances) { 
            upgradeInstance.ApplyToEye(demonEyeInstance); 
        }
        foreach (EquipedAugmentInstance augmentInstance in demonEyeInstance.augmentInstances) { 
            augmentInstance.ApplyToEye(demonEyeInstance); 
        }
    }

    static void RegisterDemonEyeInstance(ItemInstance demonEyeItem, DemonEyeInstance demonEyeInstance) {
        bool demonEyeIsAlreadyRegistered = demonEye.instanceFromItemId.ContainsKey(demonEyeItem.itemOrInstanceUuid);
        if (demonEyeIsAlreadyRegistered) {
            demonEye.instanceFromItemId.Remove(demonEyeItem.itemOrInstanceUuid);
        }
        demonEye.instanceFromItemId.Add(demonEyeItem.itemOrInstanceUuid, demonEyeInstance);
    }
    
    public class EyeUpgradeSet {
        
        public class Element {
            public EyeUpgrade EyeUpgrade; 
            public int upgradeCount;
            public List<(Augment, int)> augmentsAndCount;
            public bool HasAugments => augmentsAndCount != null && augmentsAndCount.Count > 0;
        }
        
        public List<Element> elements = new();
    }

    static EyeUpgradeSet _eyeUpgradeSet = new();
    
    // Raid augments only add the augment, the upgrade it's derived from is already on the eye
    public static EyeUpgradeSet EyeUpgradeSetFromIds(List<int> uuids, List<int> raidAugmentUuids = null) {
        foreach (EyeUpgradeSet.Element element in _eyeUpgradeSet.elements) { 
            ListPool<(Augment, int)>.Release(element.augmentsAndCount);
            GenericPool<EyeUpgradeSet.Element>.Release(element);
        }
        _eyeUpgradeSet.elements.Clear();
        
        using var autoRelease1 = DictionaryPool<EyeUpgrade, int>.Get(out var upgradeCountFromItem);
        // Need to release manually because we need to release its value dictionaries first
        var augmentsPerUpgradeDict = DictionaryPool<EyeUpgrade, Dictionary<Augment, int>>.Get();
        
        foreach (int uuid in uuids) {
            UuidScriptableObject nestedObject = res.lookup[uuid];
            
            ExtractUpgradeAndAugment(nestedObject, out EyeUpgrade upgrade, out Augment augment);

            if (augment != null) {
                AddAugmentCount(augment);
            }

            if (upgrade != null) {
                if (!upgradeCountFromItem.TryAdd(upgrade, 1)) {
                    upgradeCountFromItem[upgrade]++;
                }
            }
        }

        if (raidAugmentUuids != null) {
            foreach (int uuid in raidAugmentUuids) {
                if (res.lookup[uuid] is not Augment augment) continue;
                if (!upgradeCountFromItem.ContainsKey(augment.derivedFrom)) continue;
                AddAugmentCount(augment);
            }
        }

        using var autoRelease2 = ListPool<(EyeUpgrade, int)>.Get(out var sortedUpgradeList);
        SortUpgradesFromDictionaryIntoList(upgradeCountFromItem, sortedUpgradeList);
        
        foreach ((EyeUpgrade upgrade, int upgradeCount) in sortedUpgradeList) {
            var element = GenericPool<EyeUpgradeSet.Element>.Get();
            element.EyeUpgrade = upgrade;
            element.upgradeCount = upgradeCount;
            element.augmentsAndCount = ListPool<(Augment, int)>.Get();
            
            if (augmentsPerUpgradeDict.TryGetValue(upgrade, out var augmentCountDictionary)) {
                foreach ((Augment augment, int augmentCount) in augmentCountDictionary) {
                    element.augmentsAndCount.Add((augment, augmentCount));
                }
            }
            _eyeUpgradeSet.elements.Add(element);
        }
        
        foreach ((EyeUpgrade _, Dictionary<Augment, int> augmentCountDict) in augmentsPerUpgradeDict) {
            DictionaryPool<Augment, int>.Release(augmentCountDict);
        }
        DictionaryPool<EyeUpgrade, Dictionary<Augment, int>>.Release(augmentsPerUpgradeDict);
        
        return _eyeUpgradeSet;

        void AddAugmentCount(Augment augment) {
            if (augmentsPerUpgradeDict.TryGetValue(augment.derivedFrom, out Dictionary<Augment, int> augmentCountDict)) {
                if (!augmentCountDict.TryAdd(augment, 1)) {
                    augmentCountDict[augment]++;
                }
            }
            else {
                augmentCountDict = DictionaryPool<Augment, int>.Get();
                augmentCountDict.Add(augment, 1);
                augmentsPerUpgradeDict.Add(augment.derivedFrom, augmentCountDict);
            }
        }
    }

    static void SortUpgradesFromDictionaryIntoList(Dictionary<EyeUpgrade, int> upgradesAndStackCount, List<(EyeUpgrade, int)> outputList) {
        foreach (KeyValuePair<EyeUpgrade, int> pair in upgradesAndStackCount) {
            outputList.Add(new(pair.Key, pair.Value));
        }
        outputList.Sort(static (x, y) => {
            int rarityCompare = x.Item1.GetRarity().CompareTo(y.Item1.GetRarity()) * -1; // Flip for sorting in descending order
            if (rarityCompare != 0) {
                return rarityCompare;
            }
            return x.Item1.displayName.CompareTo(y.Item1.displayName);
        });
    }

    static bool ExtractUpgradeAndAugment(UuidScriptableObject uuidObject, out EyeUpgrade upgrade, out Augment aug) {
        if (uuidObject is Augment augment) {
            aug = augment;
            upgrade = augment.derivedFrom;
            return true;
        }
        if (uuidObject is EyeUpgrade upgradeItem) {
            aug = null;
            upgrade = upgradeItem;
            return true;
        }
        aug = null;
        upgrade = null;
        return false;
    }

    static void GetDemonEyeCoreUpgrades(ItemInstance demonEyeItemInstance, ref List<EyeUpgrade> upgrades) {
        for (int i = 0; i < GameData.Config.demonEyeCoreUpgradeCount; i++) {
            UuidScriptableObject uuidObject = res.lookup[demonEyeItemInstance.nestedUuids[i]];
            
            if (uuidObject is Augment augment) {
                upgrades.Add(augment.augmentedEyeUpgrade);
                continue;
            }
            if (uuidObject is EyeUpgrade upgradeItem) {
                upgrades.Add(upgradeItem);
                continue;
            }
            
            Assert.IsTrue(false, "Cannot get eyeupgrade because nested id is not any type of upgrade");
        }
    }

    static EyeUpgrade GetEyeUpgradeFromItemInstance(ItemInstance itemInstance) {
        UuidScriptableObject uuidObject = res.lookup[itemInstance.itemOrInstanceUuid];
        if (uuidObject is Augment augment) {
            return augment.derivedFrom;
        }
        if (uuidObject is EyeUpgrade upgradeItem) {
            return upgradeItem;
        }
        return null;
    }
    
    // Raid level up choices are the augments of the upgrades on the equiped eye
    static void RollAugmentChoices(List<Augment> choices) {
        choices.Clear();

        DropPool pool = dropPools.raidAugments;
        pool.Reset();
        foreach (EquipedUpgradeInstance upgradeInstance in demonEye.equiped.upgradeInstances) {
            if (!upgradeInstance.EyeUpgrade.HasAugmentedVariants) continue;
            foreach (Augment augment in upgradeInstance.EyeUpgrade.augmentedVariants) {
                bool hasRequiredUpgrades = augment.requiredUpgrades.TrueForAll(required => demonEye.equiped.upgradeInstances.Exists(x => x.uuid == required.uuid));
                if (!hasRequiredUpgrades) continue;
                pool.AddItem(augment.augmentedEyeUpgrade);
            }
        }
        if (!pool.HasItems) return;

        List<Item> items = ListPool<Item>.Get();
        GetUniqueItemsFromDropPool(pool, config.gameplay.augmentChoiceCount, ref items);
        foreach (Item item in items) {
            choices.Add(item.augmentCreatedFrom);
        }
        ListPool<Item>.Release(items);
    }

    static void AddRaidAugmentToEquipedEye(Augment augment) {
        ItemInstance eyeItem = demonEye.equipedItem;
        eyeItem.raidAugmentUuids ??= new(); // Kept on the item for its description and for removing at the end of the raid
        eyeItem.raidAugmentUuids.Add(augment.uuid);

        DemonEyeInstance eye = demonEye.equiped;
        int index = eye.augmentInstances.FindIndex(x => x.uuid == augment.uuid);
        if (index == -1) {
            eye.augmentInstances.Add(new() { uuid = augment.uuid });
            index = eye.augmentInstances.Count - 1;
        }

        EquipedAugmentInstance augmentInstance = eye.augmentInstances[index];
        augmentInstance.stackCount++;
        eye.augmentInstances[index] = augmentInstance;
        augmentInstance.ApplyToEye(eye);
    }

    static int GetEquipedAugmentStackCount(Augment augment) {
        foreach (EquipedAugmentInstance augmentInstance in demonEye.equiped.augmentInstances) {
            if (augmentInstance.uuid == augment.uuid) return augmentInstance.stackCount;
        }
        return 0;
    }

    // Applying an augment only sets its data, so taking them off needs the eye rebuilt.
    // Eyes left in the raid are gone anyway, so only the ones carried out need it.
    static void RemoveRaidAugments() {
        RemoveRaidAugments(inventories.player);
        RemoveRaidAugments(inventories.stash);
    }

    static void RemoveRaidAugments(Inventory inventory) {
        foreach (InventorySlot slot in inventory.slots) {
            ItemInstance item = slot.itemInstance;
            if (item == null || item.raidAugmentUuids == null || item.raidAugmentUuids.Count == 0) continue;
            item.raidAugmentUuids.Clear();

            DemonEyeInstance eye = CreateDemonEyeInstance(item);
            RegisterDemonEyeInstance(item, eye);
            if (demonEye.equipedItem == item) {
                demonEye.equiped = eye;
            }
        }
    }

    public static int GetDemonEyeSellPrice(ItemInstance demonEyeItemInstance) {
        // We need to use the InventoryItem's ID because the Item's ID is the demon eye Scriptable Object
        DemonEyeInstance demonEyeInst = demonEye.instanceFromItemId[demonEyeItemInstance.itemOrInstanceUuid]; 
        
        int sellPrice = 0;
        foreach (EquipedUpgradeInstance upgradeInstance in demonEyeInst.upgradeInstances) {
            sellPrice += upgradeInstance.EyeUpgrade.GetSellPrice() * upgradeInstance.stackCount;
        }
        return sellPrice;
    } 
    
    public static string[] randomDemonEyeNames = new[] {
        "The Weeping Iris",
        "The Unblinking",
        "The Watchful One",
        "Dead Stare",
        "Doom Sight",
        "Hollow Sight",
        "Silk Stare",
        "Low Apature",
        "Mindful Watch",
        "The Third Lid",
        "Socket Filler",
        "Hell's Ruin",
        "Forsaken Stare",
        "Second Sleep",
        "The Money Maker",
        "Sleepless Gaze",
        "The Miner",
        "Straight Shooter",
        "Demon Smacker",
        "Hardly Know Her",
        "Cronically Dry",
        "Photon Toucher",
        "Maidenless Voyager",
        "Feller of Demons",
        "Focused Fighter",
        "Gaze of Hell",
        "Eternal Doom",
        "The Eco Round",
        "Festering Gaze",
        "Corrupted Watcher",
    };

}
