using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

public static partial class Game {
    
    public struct InteractionData {
        public Sequence discoverSlotsSequence;
        public Tween searchCirclePopInTween;
        public Timer discoverItemTimer;
        public int discoverItemIndex;
        public LootInventoryOrigin curLootOrigin;
        public AudioClipHandle activeSearchingLoopClip;
        public int soulCollectPitchStep;
        public float lastSoulCollectSoundTime;
    }

    static void CheckForInteractions() { 
        HideInteractionPopup();
        
        Vector2 checkCenter = player.position + new Vector3(0f, 0.05f, 0f);
        List<Collider2D> cols = Physics.OverlapCircle(checkCenter, 0.1f, Masks.ItemMask);
        
        // Only the closest thing gets interacted with. Otherwise one press would pick up every overlapping item,
        // or loot a body while the prompt was showing an item.
        Collider2D col = ClosestInteractable(cols, checkCenter);
        if (col == null) return;
        
        if (col.CompareTag(Tags.Pickup)) {
            CheckForItemDropInteraction(col.GetComponent<ItemDrop>());
        }

        if (col.CompareTag(Tags.DeadBody)) {
            EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.1f), "Search");
            if (inputs.interact.WasPressedThisFrame()) {
                thisFrame.flags |= GameData.FrameFlags.SearchingBody;
                inventories.lootPtr.slots = curRaid.deadBodySlotsLookup[col.gameObject];
                OpenPlayerInventory();
                OpenLootInventory(LootInventoryOrigin.Body);
            }
        }
        
        if (col.CompareTag(Tags.Bush)) {
            EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.1f), "Search");
            if (inputs.interact.WasPressedThisFrame()) {
                thisFrame.flags |= GameData.FrameFlags.SearchingBush;
                inventories.lootPtr.slots = curRaid.bushSlotsLookup[col.gameObject];
                OpenPlayerInventory();
                OpenLootInventory(LootInventoryOrigin.Bush);
            }
        }

        if (col.CompareTag(Tags.Altar)) {
            Altar altar = col.GetComponent<Altar>();
            if (altar.used) {
                // Only chosen when its summoned item is out of reach, so the altar stands in for it
                CheckForItemDropInteraction(altar.summonedItemDrop);
                return;
            }
            
            int soulsPrice = curRaid.map.altarSoulPrice;
            EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.1f), "Summon", soulsPrice);
            if (inputs.interact.WasPressedThisFrame() && curRaid.data.souls < soulsPrice) {
                ShakeScreenNo();
            }
            else if (inputs.interact.WasPressedThisFrame()) {
                thisFrame.flags |= GameData.FrameFlags.SummonedUpgrade;
                SummonEyeUpgradeFromAltar(col);
                curRaid.data.souls -= soulsPrice;
                altar.used = true;
            }
        }
        
        if (col.CompareTag(Tags.Chest)) {
            EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.1f), "Search");
            if (inputs.interact.WasPressedThisFrame()) {
                inventories.lootPtr.slots = curRaid.chestSlotsLookup[col.gameObject];
                OpenPlayerInventory();
                OpenLootInventory(LootInventoryOrigin.Chest);
            }
        }

        if (col.CompareTag(Tags.ExitPortal)) {
            Portal portal = GetExitPortalFromTransform(col.transform);
            
            if (portal.state == Portal.State.Inactive) {
                int portalSoulsPrice = curRaid.map.exitPortalSoulPrice;
                EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.15f), "Summon Portal", portalSoulsPrice);
                if (inputs.interact.WasPressedThisFrame() && curRaid.data.souls < portalSoulsPrice) {
                    ShakeScreenNo();
                }
                if (inputs.interact.IsPressed() && curRaid.data.souls >= portalSoulsPrice) {
                    // The intro portal can't be summoned again, so it stays open or the tutorial would be stuck
                    float activeDuration = OnTutorialIntroMap ? 10000f : config.gameplay.portalActiveDuration;
                    portal.StartOpenCloseSequence(config.gameplay.portalPostSummonDelay, activeDuration, player.position);
                    SpawnEntityOneShot(entityPools.altarSoulSwirl, portal.crystalSpriteRenderer.bounds.center, Quaternion.identity);
                    PlayAudioClip(audio.altarSoulsClip, portal.crystalTrans.position);
                    curRaid.data.souls -= portalSoulsPrice;
                    if (OnTutorialIntroMap) {
                        SpawnTutorialIntroPortalEnemies();
                    }
                }
            }
            
            if (portal.state == Portal.State.Open) {
                EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.15f), "Use Portal");
                if (inputs.interact.WasPressedThisFrame()) {
                    portal.OnPlayerTook();
                    if (OnTutorialIntroMap) {
                        if (!sequences.mapTeleportSequence.isAlive) { 
                            AnimateTutorialSlaughterMapTeleportSequence();
                        }
                        return;
                    }
                    sequences.mapTeleportSequence.Stop();
                    bool winExit = curRaid.state == RaidState.PostFinalWave && !BossFightPending;
                    states.gameStateMachine.SetStateIfNotCurrent(winExit ? states.winExit : states.earlyExit);
                    thisFrame.flags |= winExit ? GameData.FrameFlags.ExitTaken : GameData.FrameFlags.EarlyExitTaken;
                }
            }
        }
        
        if (col.CompareTag(Tags.ExpressExitPortal)) {
            EnableInteractionPrompt(GetInteractionPromptPosition(col.transform, 0.15f), "Use Portal");
            if (inputs.interact.WasPressedThisFrame()) {
                col.transform.GetComponent<SummonedPortal>().Close(activeStateOnComplete: false);
                const float shadowShrinkTime = 1f; // Matches the portal's close fill
                Shadow shadow = col.GetComponentInChildren<Shadow>();
                Tween.StopAll(onTarget: shadow); // It can still be growing if the portal is taken right after it opens
                Tween.Custom(shadow, shadow.currentRadius, 0f, shadowShrinkTime, static (shadow, radius) => shadow.SetRadius(radius));
                sequences.mapTeleportSequence.Stop();
                bool winExit = curRaid.state == RaidState.PostFinalWave && !BossFightPending;
                states.gameStateMachine.SetStateIfNotCurrent(winExit ? states.winExit : states.earlyExit);
                thisFrame.flags |= winExit ? GameData.FrameFlags.ExitTaken : GameData.FrameFlags.EarlyExitTaken;
            }
        }
    }

    static Collider2D ClosestInteractable(List<Collider2D> cols, Vector2 checkCenter) {
        Collider2D closest = null;
        float closestSqrDist = float.MaxValue;
        foreach (Collider2D col in cols) {
            if (!IsInteractable(col, cols)) continue;
            float sqrDist = ((Vector2)col.bounds.center - checkCenter).sqrMagnitude;
            if (sqrDist >= closestSqrDist) continue;
            closestSqrDist = sqrDist;
            closest = col;
        }
        return closest;
    }
    
    // Things in reach that have nothing to do right now shouldn't block whatever is behind them
    static bool IsInteractable(Collider2D col, List<Collider2D> cols) {
        if (col.CompareTag(Tags.Pickup) || col.CompareTag(Tags.DeadBody) || col.CompareTag(Tags.Bush) || 
            col.CompareTag(Tags.Chest) || col.CompareTag(Tags.ExpressExitPortal)) {
            return true;
        }
        if (col.CompareTag(Tags.Altar)) {
            Altar altar = col.GetComponent<Altar>();
            if (!altar.used) return true;
            ItemDrop summonedItemDrop = altar.summonedItemDrop;
            return summonedItemDrop != null && !cols.Contains(summonedItemDrop.circleCollider);
        }
        if (col.CompareTag(Tags.ExitPortal)) {
            Portal portal = GetExitPortalFromTransform(col.transform);
            return portal.state is Portal.State.Inactive or Portal.State.Open;
        }
        return false;
    }

    // An anchor shows the prompt on the side away from the player, so it isn't covered. Otherwise just above the thing.
    static Vector3 GetInteractionPromptPosition(Transform trans, float offsetY) {
        InteractPromptAnchor anchor = trans.GetComponentInParent<InteractPromptAnchor>();
        if (anchor == null) return OffsetY(trans.position, offsetY);
        if (anchor.low == null) return anchor.high.position;
        if (anchor.high == null) return anchor.low.position;
        return player.position.y > anchor.transform.position.y ? anchor.low.position : anchor.high.position;
    }

    static void CheckForItemDropInteraction(ItemDrop itemDrop) {
        ui.itemDescPopupPickup.Show(itemDrop.ItemInstance);
        
        Item dropItemRef = itemDrop.ItemInstance.ItemRef;
        Color itemColor = config.styles.GetTextColorForRarity(itemDrop.ItemInstance.GetRarity());
        string interactionText = ColorText($"{dropItemRef.displayName} x{itemDrop.ItemInstance.count}", itemColor);
        EnableInteractionPrompt(GetInteractionPromptPosition(itemDrop.transform, 0.1f), interactionText);
        
        if (!inputs.interact.WasPressedThisFrame()) return;
        
        InventoryAddResult result = TryAddItemToInventory(inventories.player, itemDrop.ItemInstance);
        if (result.type != InventoryAddResult.ResultType.Failure) {
            thisFrame.flags |= GameData.FrameFlags.PickedUpLoot;
            // The slot's tween plays this when the inventory is showing, but it skips hidden slots, so pickups would be silent
            if (!PlayerInventoryIsOpen) {
                PlayAudioClip(audio.itemMoveClip);
            }
        }
        
        if (result.type == InventoryAddResult.ResultType.Success) {
            Entity droppedEntity = entities.lookup[itemDrop.gameObject];
            PickupDroppedItem(droppedEntity); 
            itemDrop.circleCollider.enabled = false;
            
            if (itemDrop.summoningAltar != null) {
                itemDrop.summoningAltar.summonedItemDrop = null;
                itemDrop.summoningAltar.GetComponent<Collider2D>().enabled = false;
                itemDrop.summoningAltar = null;
            }
        }
        else if (result.type == InventoryAddResult.ResultType.FailureToAddAll) {
            itemDrop.ItemInstance.count -= result.addedCount;
        }
        
        if (result.type != InventoryAddResult.ResultType.Success) {
            ShakeScreenNo();
        }
    }

    static void HideInteractionPopup() {
        ui.itemDescPopupPickup.Hide();
        DisableInteractionPrompt();
    }

    static void PickupDroppedItem(Entity droppedEntity) {
        Vector3 playerPickupTarget = new(0f, 0.07f, 0f);
        
        droppedEntity.GetEffect(Entity.EffectsIndicies.Bounce).Stop();
        droppedEntity.trans.SetParent(player.trans, true);
        
        TweenSettings itemScaleSettings = new() {
            startDelay = 0.03f,
            duration = 0.15f,
            ease = Ease.InCubic,
        };
        
        ShakeSettings playerScaleSettings = new() {
            startDelay = 0.1f,
            duration = 0.08f,
            strength = Vector2.one * 0.15f,
            frequency = 5f,
        };
        
        // Moves straight towards the player with a small hop on top. Tweening x and y separately only looked right
        // for items beside or below the player, items above would drop straight down and then slide across.
        const float hopHeight = 0.05f;
        Vector3 startLocalPos = droppedEntity.trans.localPosition;
        Tween.Custom(droppedEntity.trans, 0f, 1f, 0.15f, ease: Ease.InQuad, onValueChange: (trans, t) => {
            Vector3 pos = Vector3.Lerp(startLocalPos, playerPickupTarget, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * hopHeight;
            trans.localPosition = pos;
        })
        .Group(Tween.Scale(droppedEntity.trans, 0f, itemScaleSettings))
        .Group(Tween.PunchScale(player.trans, playerScaleSettings))
        .OnComplete(() => DestroyEntity(droppedEntity));
    }

    public class SoulDrop : Entity {
        public const float soulDropBounceDuration = 1f;
        public const int maxSoulDropsPerDeath = 20;
        public int souls;
        public float spawnTime;
        public bool vacuuming;
        public float vacuumSpeed;
    }

    static void DropSouls(Vector3 position, int souls) {
        if (souls <= 0) return;
        
        int dropCount = Mathf.Clamp(Mathf.CeilToInt(souls / (float)Mathf.Max(config.gameplay.maxSoulsPerDrop, 1)), 1, SoulDrop.maxSoulDropsPerDeath);
        for (int i = 0; i < dropCount; i++) {
            SoulDrop drop = SpawnEntity(entityPools.soulDrop, position, Quaternion.identity);
            drop.souls = souls / dropCount + (i < souls % dropCount ? 1 : 0);
            float worth = Mathf.InverseLerp(1, config.gameplay.maxSoulsPerDrop, drop.souls);
            drop.spriteRenderer.color = Color.Lerp(config.gameplayColors.lowWorthSoulColor, config.gameplayColors.highWorthSoulColor, worth);
            drop.spawnTime = Time.time;
            drop.vacuuming = false;
            drop.vacuumSpeed = config.gameplay.soulVacuumStartSpeed;
            AddBounceEffect(drop, position + RotationVector360(0.1f, 0.25f), SoulDrop.soulDropBounceDuration);
            entities.soulDrops.Add(drop);
        }
    }

    static void UpdateSoulDrops() {
        if (player.health <= 0) return;

        Vector2 target = player.hurtCollider.bounds.center;
        for (int i = entities.soulDrops.Count - 1; i >= 0; i--) {
            SoulDrop drop = entities.soulDrops[i];
            if (Time.time - drop.spawnTime < SoulDrop.soulDropBounceDuration) continue;

            Vector2 toPlayer = target - (Vector2)drop.position;
            if (!drop.vacuuming) {
                bool closeEnoughToVacuum = toPlayer.magnitude <= config.gameplay.soulPickupRadius;
                drop.vacuuming = closeEnoughToVacuum;
            }
            
            if (!drop.vacuuming) continue;

            drop.vacuumSpeed += config.gameplay.soulVacuumAcceleration * Time.deltaTime;
            float step = drop.vacuumSpeed * Time.deltaTime;
            
            bool collectedSoul = step >= toPlayer.magnitude;
            if (!collectedSoul) {
                drop.position += (Vector3)(toPlayer.normalized * step);
                continue;
            }
            
            int souls = drop.souls;
            if (trinkets.equiped is SoulSuckerTrinket soulSucker) {
                souls = Mathf.RoundToInt(souls * soulSucker.soulsPerKillMultiplier);
            }
            curRaid.data.souls += souls;
            PlaySoulCollectSound();
            AddSoulsTowardsSoulVolley(souls);
            DestroyEntity(drop);
            entities.soulDrops.RemoveAt(i);
        }
    }

    static void PlaySoulCollectSound() {
        ref InteractionData interactions = ref curRaid.data.interactions;
        if (Time.time - interactions.lastSoulCollectSoundTime > config.gameplay.soulCollectComboResetTime) {
            interactions.soulCollectPitchStep = 0;
        }

        float semitones = interactions.soulCollectPitchStep * config.gameplay.soulCollectPitchStepSemitones;
        float pitch = Mathf.Pow(2f, semitones / 12f);
        AudioClipHandle handle = PlayAudioClip(audio.soulPickupClip, player.position, pitch);

        // Only climbs on sounds that actually played, so the clip's per frame limit doesn't skip steps
        if (handle.audioSource) {
            interactions.soulCollectPitchStep = Mathf.Min(interactions.soulCollectPitchStep + 1, config.gameplay.soulCollectMaxPitchSteps);
            interactions.lastSoulCollectSoundTime = Time.time;
        }
    }

    // Looting speed goes up as it improves, so it divides the time instead of multiplying it
    static float DiscoverSlotTime => config.gameplay.discoverSlotTime / GetAbsoluteStat(PlayerStat.LootingSpeed);
    static float DiscoverItemTime => config.gameplay.discoverItemTime / GetAbsoluteStat(PlayerStat.LootingSpeed);
    
    public enum LootInventoryOrigin { Nothing, Body, Bush, Chest }

    static void OpenLootInventory(LootInventoryOrigin origin) {
        if (LootInventoryIsOpen) return;
        
        thisFrame.flags |= GameData.FrameFlags.InventoryOpened;
        IgnoreHeldNavigationInput();
        curRaid.data.interactions.curLootOrigin = origin;
        
        if (origin is LootInventoryOrigin.Body or LootInventoryOrigin.Chest) {
            PlayAudioClip(audio.lootingBodyClip, player.position);
        }
        else if (origin == LootInventoryOrigin.Bush) {
            PlayAudioClip(audio.lootingBushClip, player.position);
        }
        
        ui.lootInventoryPanel.gameObject.SetActive(true);
        QuickFadeInHideout();
        
        ref int discoverItemIndex = ref curRaid.data.interactions.discoverItemIndex;
        ref Sequence discoverSlotsSequence = ref curRaid.data.interactions.discoverSlotsSequence;
        ref Timer discoverItemTimer = ref curRaid.data.interactions.discoverItemTimer;
        discoverItemIndex = -1;
        
        foreach (InventorySlot slot in inventories.lootPtr.slots) {
            slot.ui.ClearItem();
            slot.ui.MakeSlotActive();
        }

        for (int i = 0; i < inventories.lootPtr.slots.Length; i++) {
            if (inventories.lootPtr.slots[i].itemInstance == null) continue;
            
            InventorySlotUI slotUI = inventories.lootPtr.slots[i].ui;
            
            if (inventories.lootPtr.slots[i].itemInstance.notDiscovered) {
                discoverItemIndex = discoverItemIndex == -1 ? i : discoverItemIndex;
            }
            else {
                ItemInstance itemInstance = inventories.lootPtr.slots[i].itemInstance;
                slotUI.SetItem(itemInstance);
            }
        }

        bool alreadyDiscoveredAll = discoverItemIndex == -1;
        if (alreadyDiscoveredAll) return;
        
        StartSearchingSoundLoop();
        ui.lootSearchingText.SetActive(true);

        discoverSlotsSequence = Sequence.Create();
        // Add a small delay before revealing slots 
        discoverSlotsSequence.ChainDelay(0.05f);
        
        int lootCount = GetInventoryItemCount(inventories.lootPtr);
        for (int i = 0; i < inventories.lootPtr.slots.Length; i++) {
            if (inventories.lootPtr.slots[i].itemInstance == null) continue;
            
            InventorySlotUI slotUI = inventories.lootPtr.slots[i].ui;
            
            if (inventories.lootPtr.slots[i].itemInstance.notDiscovered) {
                float curveComp = (i + 1) / (float)lootCount;
                float delay = curves.discoverSlotTimingCurve.Evaluate(curveComp) * DiscoverSlotTime;
                discoverSlotsSequence.Chain(Tween.PunchScale(slotUI.rectTransform, Vector3.one * 2f, 0.1f, 2f, startDelay: delay));
                discoverSlotsSequence.ChainCallback(slotUI, static (target) => {
                    target.MakeSlotInactive();
                    PlayAudioClip(audio.slotRevealClip, player.position);
                });
            }
        }

        // Add a small delay before revealing items
        discoverSlotsSequence.ChainDelay(0.05f);

        discoverSlotsSequence.ChainCallback(static () => {
            ref int discoverItemIndex = ref curRaid.data.interactions.discoverItemIndex;
            ref Timer discoverItemTimer = ref curRaid.data.interactions.discoverItemTimer;

            InventorySlot slot = inventories.lootPtr.slots[discoverItemIndex];
            if (slot.itemInstance != null) {
                AnimateSlotSearch(slot.ui);
                discoverItemTimer.SetTime(DiscoverItemTime);
            }
        });
        
        discoverItemTimer.EndAction ??= static () => {
            Inventory lootInventoryPtr = inventories.lootPtr;
            ref Timer discoverItemTimer = ref curRaid.data.interactions.discoverItemTimer;
            ref int discoverItemIndex = ref curRaid.data.interactions.discoverItemIndex;

            ItemInstance itemInstance = lootInventoryPtr.slots[discoverItemIndex].itemInstance;
            itemInstance.notDiscovered = false;
            
            thisFrame.data.foundSearchItem = itemInstance;
            
            InventorySlotUI slotUI = lootInventoryPtr.slots[discoverItemIndex].ui;
            slotUI.MakeSlotActive();
            slotUI.StopSlotSearching();
            slotUI.SetItem(itemInstance);
            PlayItemReveal(slotUI, itemInstance, player.position);

            discoverItemIndex++;
            
            if (discoverItemIndex < lootInventoryPtr.slots.Length && lootInventoryPtr.slots[discoverItemIndex].itemInstance != null) {
                slotUI = lootInventoryPtr.slots[discoverItemIndex].ui;
                AnimateSlotSearch(slotUI);
                discoverItemTimer.SetTime(DiscoverItemTime);
            }
            else {
                ui.lootSearchingText.SetActive(false);
                StopSearchingSoundLoop();
            }
        };
    }

    // The pop, rarity colored flash and sounds for an item being revealed in a slot
    static void PlayItemReveal(InventorySlotUI slotUI, ItemInstance itemInstance, Vector2 soundPosition) {
        Tween.Scale(slotUI.itemUI.image.rectTransform, Vector3.one * 3.5f, Vector3.one, new TweenSettings(0.2f, Ease.OutBack));

        Item.Rarity itemRarity = itemInstance.GetRarity();
        Entity reveal = SpawnEntityOneShot(entityPools.lootReveal, Vector3.zero, Quaternion.identity, slotUI.rectTransform);
        reveal.trans.localPosition = Vector3.zero;
        reveal.image.color = config.styles.GetColorForRarity(itemRarity);

        GetRarityVolumeAndPitch(itemRarity, out float rarityVolume, out float rarityPitch);
        PlayAudioClip(audio.rarityRevealClip, soundPosition, rarityVolume, rarityPitch);
        PlayAudioClip(audio.lootRevealClip, soundPosition);
    }

    static void AnimateSlotSearch(InventorySlotUI slotUI) {
        slotUI.MakeSlotSearching();
        curRaid.data.interactions.searchCirclePopInTween = Tween.Scale(slotUI.searchingCircle.transform, Vector3.one * 0.2f, Vector3.one * 1f, 0.25f, Ease.OutElastic); 
    }

    static void CloseLootInventory() {
        ui.lootSearchingText.SetActive(false);
        ui.lootInventoryPanel.gameObject.SetActive(false);
        curRaid.data.interactions.discoverItemTimer.Stop();
        curRaid.data.interactions.discoverSlotsSequence.Stop();
        curRaid.data.interactions.searchCirclePopInTween.Stop();
        
        // Reset all tweening properties because the animations might have stopped while playing 
        foreach (InventorySlot slot in inventories.lootPtr.slots) {
            slot.ui.rectTransform.localScale = Vector3.one;
            slot.ui.StopSlotSearching();
        }
        
        StopSearchingSoundLoop();
    }

    static void StartSearchingSoundLoop() {
        LootInventoryOrigin origin = curRaid.data.interactions.curLootOrigin;
        DynamicClip searchingLoop = origin switch {
            LootInventoryOrigin.Nothing => null,
            LootInventoryOrigin.Body => audio.lootingBodyLoop,
            LootInventoryOrigin.Bush => audio.lootingBushLoop,
            LootInventoryOrigin.Chest => audio.lootingBodyLoop, // We don't have a looting chest
            _ => throw new ArgumentOutOfRangeException(),
        };
        if (searchingLoop != null) {
            curRaid.data.interactions.activeSearchingLoopClip = PlayAudioClip(searchingLoop, player.position, loop: true);
        }
    }

    static void StopSearchingSoundLoop() {
        StopAudioClip(curRaid.data.interactions.activeSearchingLoopClip);
    }

    static void SummonEyeUpgradeFromAltar(Collider2D altarCol) {
        Altar altar = altarCol.GetComponent<Altar>();
        
        SpawnEntityOneShot(entityPools.altarSoulSwirl, altar.soulSwirlSpawnPoint.position, Quaternion.identity);
        PlayAudioClip(audio.altarSoulsClip, altar.soulSwirlSpawnPoint.position);
        
        float curBubbleSpawnTime = altar.bloodBubbles.Play();

        Tween.Delay(altar, curBubbleSpawnTime * 0.97f, static (altar) => {
            altar.bloodPoolAnimator.Play(Altar.bloodDrainAnimHash);
        });
        
        Tween.Delay(altar, curBubbleSpawnTime, static (altar) => {
            altar.bloodExplosionParticles.Play();
            PlayAudioClip(audio.altarBloodExplosionClip, altar.bloodExplosionParticles.transform.position);
            ShakeCamera(15f, 0.1f, 0.5f, altar.transform.position, falloffStartRange: 0.5f, falloffDistance: 1.5f, CameraShake.Falloff.Linear);
            
            altar.summoningItem = GetItemFromDropPool(dropPools.eyeUpgrades);
            Entity item = SpawnItemAsEntity(altar.summoningItem, 1, altar.transform.position, Quaternion.identity);
            item.spriteRenderer.sortingOrder = 1;
            
            ItemDrop itemDrop = item.gameObject.GetComponent<ItemDrop>();
            itemDrop.summoningAltar = altar;
            altar.summonedItemDrop = itemDrop;
            
            Vector3 endPos = altar.transform.position.Offset(y: 0.25f);
            Tween.Position(item.trans, endPos, 0.12f, Ease.OutBack);
            Tween.Scale(item.trans, 0f, 1f, 0.16f, Ease.OutBack);
            
            Tween.Delay(altar, 0.12f, static (altar) => {
                Entity reveal = SpawnEntityOneShot(entityPools.eyeUpgradeReveal, altar.transform.position.Offset(y: 0.25f), Quaternion.identity);
                reveal.spriteRenderer.color = config.styles.GetColorForRarity(altar.summoningItem.GetRarity());
                GetRarityVolumeAndPitch(altar.summoningItem.GetRarity(), out float rarityVolume, out float rarityPitch);
                PlayAudioClip(audio.rarityRevealClip, player.position, rarityVolume, rarityPitch);
            });
        });
        
    }

    static void CheckForHotBarInteractions() {
        int quickUseIndex = -1;
        for (int i = 0; i < hotBar.quickUseActions.Count; i++) {
            if (hotBar.quickUseActions[i].WasPressedThisFrame()) {
                quickUseIndex = i;
                break;
            }
        }

        if (inputs.quickUsePrevious.WasPressedThisFrame()) {
            MoveHotBarSelection(-1);
        }
        if (inputs.quickUseNext.WasPressedThisFrame()) {
            MoveHotBarSelection(1);
        }
        if (inputs.quickUseSelected.WasPressedThisFrame()) {
            quickUseIndex = hotBar.selectedIndex;
        }

        if (quickUseIndex == -1) return;

        int playerInventorySlotIndex = playerEquipmentSize + quickUseIndex;
        if (inventories.player.slots[playerInventorySlotIndex].itemInstance == null) return;
        HavePlayerConsumeItem(inventories.player, playerInventorySlotIndex);
    }

    // Wraps around, so going left from the first slot goes to the last
    static void MoveHotBarSelection(int direction) {
        int slotCount = hotBar.quickUseActions.Count;
        hotBar.selectedIndex = (hotBar.selectedIndex + direction + slotCount) % slotCount;
    }

    // Keyboard and mouse work like the controller once using the selected slot and moving the selection are bound
    static bool HotBarUsesSelection {
        get {
            if (UsingController) return true;
            const GameAction.BindingSource kbm = GameAction.BindingSource.KeyboardMouse;
            return inputs.quickUseSelected.HasBindings(kbm) && (inputs.quickUsePrevious.HasBindings(kbm) || inputs.quickUseNext.HasBindings(kbm));
        }
    }
    
}
