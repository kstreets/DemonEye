using System.Collections;
using System.Collections.Generic;
using JetBrains.Annotations;
using PrimeTween;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;
using static GameData;

public static partial class Game {
    
    static void InitMaps(GameState gameState) {
        List<MapData> maps = config.maps;
        
        config.tutorialSlaughterMap.state = new() {
            isUnlocked = false, 
            bloodMushroomSpawns = new(),
        };
        
        for (int i = 0; i < maps.Count; i++) {
            MapData map = maps[i];
            // Maps missing from the save are new, so they start like they would in a new game
            map.state = FindSavedMapState(gameState, map) ?? new() {
                isUnlocked = i == 0,
                bloodMushroomSpawns = new(),
            };
            map.state.mapUuid = map.uuid;
            if (map.comingSoon) { // Saves from before the map was pulled could have it unlocked
                map.state.isUnlocked = false;
                map.state.unlockRevealPending = false;
            }
        }
    }

    static MapData.State FindSavedMapState(GameState gameState, MapData map) {
        if (gameState == null) return null;
        foreach (MapData.State state in gameState.mapStates) {
            if (state != null && state.mapUuid == map.uuid) return state;
        }
        return null;
    }
    
    public enum MapLoadingState { Unloaded, Loaded, Loading, Unloading }
    
    public static void LoadMapAsync(MapData mapData) {
        bool alreadyLoading = curRaid.mapLoadingState == MapLoadingState.Loading;
        if (alreadyLoading) return;

        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(mapData.sceneReference, LoadSceneMode.Additive);
        if (loadOperation == null) return;

        // Loaded with the raid map so teleporting to the boss doesn't hitch
        BossFight bossFight = mapData.bossFight;
        AsyncOperation bossLoadOperation = bossFight ? SceneManager.LoadSceneAsync(bossFight.sceneReference, LoadSceneMode.Additive) : null;
        
        bool withIntroMap = mapData == config.tutorialSlaughterMap;
        AsyncOperation introLoadOperation = withIntroMap ? SceneManager.LoadSceneAsync(config.tutorialIntroScene, LoadSceneMode.Additive) : null;

        curRaid.mapLoadingState = MapLoadingState.Loading;
        runner.StartCoroutine(WaitForSceneToLoad());

        IEnumerator WaitForSceneToLoad() {
            while (!loadOperation.isDone || (bossLoadOperation != null && !bossLoadOperation.isDone) || (introLoadOperation != null && !introLoadOperation.isDone)) {
                yield return null;
            }
            
            curRaid.mapLoadingState = MapLoadingState.Loaded;
            curRaid.map = mapData;
            MapInstance mapInstance = FindMapInstance(mapData.sceneReference);
            curRaid.tutorialSlaughterMapInstance = withIntroMap ? mapInstance : null;
            curRaid.mapInstance = withIntroMap ? FindMapInstance(config.tutorialIntroScene) : mapInstance;
            curRaid.bossMapInstance = bossFight ? FindMapInstance(bossFight.sceneReference) : null;
            
            WaterFeature.waterSettings = curRaid.map.waterSettings;
            RenderManager.SetFullscreenEnvironmentMaterial(mapData.environmentMaterial);
            
            states.gameStateMachine.SetStateIfNotCurrent(states.raid);
        }
    }

#if UNITY_EDITOR
    // Used by AutoLoadLevelForTesting when play starts in a boss scene
    public static void LoadBossFightForTesting(MapData mapData) {
        curRaid.skipToBossFight = true;
        LoadMapAsync(mapData);
    }
#endif

    // Deactivated until the raid (or the boss fight) starts on it
    static MapInstance FindMapInstance(string sceneName) {
        using var _ = ListPool<GameObject>.Get(out var roots);
        SceneManager.GetSceneByName(sceneName).GetRootGameObjects(roots);
        MapInstance map = null;
        foreach (GameObject root in roots) {
            if (root.TryGetComponent(out map)) break;
        }
        // The rest of the scene goes under the map instance, so toggling it shows or hides the whole map
        foreach (GameObject root in roots) {
            if (root != map.gameObject) root.transform.SetParent(map.transform, worldPositionStays: true);
        }
        map.gameObject.SetActive(false);
        return map;
    }
    
    // Every frame so the tint can be tuned on the map asset during play
    static void UpdateCharacterTint() {
        RenderManager.SetCharacterTint(curRaid.map ? curRaid.map.characterTint : Color.clear);
    }
    
    public static void UnloadCurrentMapAsync() {
        bool alreadyUnloading = curRaid.mapLoadingState == MapLoadingState.Unloading;
        if (alreadyUnloading) return;
            
        curRaid.mapInstance.gameObject.SetActive(false); 
        
        Scene loadedMap = SceneManager.GetSceneByName(curRaid.map.sceneReference);
        AsyncOperation unloadOperation = SceneManager.UnloadSceneAsync(loadedMap);

        if (unloadOperation == null) return;
        
        BossFight bossFight = curRaid.map.bossFight;
        AsyncOperation bossUnloadOperation = bossFight ? SceneManager.UnloadSceneAsync(bossFight.sceneReference) : null;
        AsyncOperation introUnloadOperation = curRaid.tutorialSlaughterMapInstance ? SceneManager.UnloadSceneAsync(config.tutorialIntroScene) : null;

        curRaid.mapLoadingState = MapLoadingState.Unloading;
        curRaid.map = null;
        curRaid.bossMapInstance = null;
        curRaid.tutorialSlaughterMapInstance = null;
        
        runner.StartCoroutine(WaitForSceneToLoad());

        IEnumerator WaitForSceneToLoad() {
            while (!unloadOperation.isDone || (bossUnloadOperation != null && !bossUnloadOperation.isDone) || (introUnloadOperation != null && !introUnloadOperation.isDone)) {
                yield return null;
            }
            curRaid.mapLoadingState = MapLoadingState.Unloaded;
            
            WaterFeature.waterSettings = null;
            RenderManager.SetFullscreenEnvironmentMaterial(null);
        }
    }

    static void SpawnMapResources(Transform resourceSpawnParent) {
        curRaid.deadBodySlotsLookup.Clear();
        curRaid.bushSlotsLookup.Clear();
        curRaid.chestSlotsLookup.Clear();

        if (curRaid.mapInstance.isBossMap) return;

        foreach (ResourceSpawnGroup group in resourceSpawnParent.GetComponentsInChildren<ResourceSpawnGroup>()) {
            group.RollChildren();
        }

        ResourceSpawn[] resourceSpawns = resourceSpawnParent.GetComponentsInChildren<ResourceSpawn>();
        foreach (ResourceSpawn resourceSpawn in resourceSpawns) {
            if (resourceSpawn.IsBlockedByExitPortal) continue;

            GameObject prefab = resourceSpawn.GetPrefabToSpawn();
            if (!prefab) continue;
            
            prefab.TryGetComponent(out GridObstacle gridObstacle);
            Entity resourceEntity = SpawnResource<Entity>(prefab, resourceSpawn.transform, gridObstacle);

            switch (resourceEntity.gameObject.tag) {
                case Tags.SmallRock:
                    resourceEntity.health = 50;
                    break;
                case Tags.LargeRock:
                    resourceEntity.health = 150;
                    break;
                case Tags.DeadBody:
                    InitDeadBody(resourceEntity);
                    break;
                case Tags.Bush:
                    InitBush(resourceEntity); 
                    break;
                case Tags.Chest:
                    InitChest(resourceEntity); 
                    break;
            }
        } 
        
        foreach (ResourceSpawn resourceSpawn in resourceSpawns) {
            Object.Destroy(resourceSpawn.gameObject);
        }
        
        // Spawn blood mushrooms from previous raid
        {
            foreach (Vector2 bloodMushroomSpawn in curRaid.map.state.bloodMushroomSpawns) {
                SpawnItemAsEntity(itemRefs.bloodMushroom, 1, bloodMushroomSpawn, Quaternion.identity);
            }
            curRaid.map.state.bloodMushroomSpawns.Clear();
        }
    }

    static T SpawnResource<T>(GameObject resourcePrefab, Transform spawnPoint, [CanBeNull] GridObstacle obstacle) where T : Entity, new() {
        T resource = SpawnEntity<T>(resourcePrefab, spawnPoint.position, spawnPoint.rotation);
        if (obstacle != null) {
            Vector2 obstaclePos = obstacle.Center(spawnPoint.position);
            int obstacleRadius = obstacle.Radius(curRaid.mapInstance.grid.cellSize);
            curRaid.mapInstance.grid.AddObstacle(obstaclePos, obstacleRadius);
            resource.gridObstaclePos = obstaclePos;
            resource.gridObstacleRadius = obstacleRadius;
        }
        return resource;
    }

    static void InitDeadBody(Entity entity) {
        using var _ = ListPool<Item>.Get(out var items);
            
        int maxDeadBodyItemCount = Random.Range(2, 6);
        GetUniqueItemsFromDropPool(dropPools.body, maxDeadBodyItemCount, ref items);
        InventorySlot[] lootInventory = CreateLootInventoryFromItems(items, dropPools.body);
        
        float eyeUpgradeOnBodyChance = curRaid.map.eyeUpgradeOnBodyChance;
        while (RollProbability(eyeUpgradeOnBodyChance)) {
            eyeUpgradeOnBodyChance -= curRaid.map.consecutiveEyeUpgradeChanceReductionOnBody;
            bool success = AppendToLootInventory(lootInventory, GetItemFromDropPool(dropPools.eyeUpgrades), 1);
            if (!success) break;
        }
        
        curRaid.deadBodySlotsLookup.Add(entity.gameObject, lootInventory);
    }

    static void InitBush(Entity entity) {
        using var _ = ListPool<Item>.Get(out var items);
        int maxBushItemCount = Random.Range(1, 3);
        GetUniqueItemsFromDropPool(dropPools.bushes, maxBushItemCount, ref items);
        curRaid.bushSlotsLookup.Add(entity.gameObject, CreateLootInventoryFromItems(items, dropPools.bushes)); 
    }

    static void InitChest(Entity entity) {
        using var _ = ListPool<Item>.Get(out var items);
        int maxChestItemCount = Random.Range(1, 2);
        GetUniqueItemsFromDropPool(dropPools.chests, maxChestItemCount, ref items);
        curRaid.chestSlotsLookup.Add(entity.gameObject, CreateLootInventoryFromItems(items, dropPools.chests));
    }

    static void InitMapGrid() {
        curRaid.mapInstance.grid.Init(player.position);
        curRaid.lastPlayerGridPos = new(float.MaxValue, float.MaxValue);
    }

    static void DeinitMapGrid() {
        curRaid.mapInstance.grid.Deinit();
    }

    static void UpdateMapGrid() {
        CoolerGrid grid = curRaid.mapInstance.grid;
        grid.FeedPlayerVelocity(player.position, player.velocity);
        grid.UpdateFlowFieldFromPreviousJob();

        const float fixedUpdateRate = 1f / 6f;
        const float slowFixedUpdateRate = 1f / 2f; // Spawning enemies relies on updated flow field distances so we can't just not update them
        float curUpdateRate = entities.enemies.Count > 0 ? fixedUpdateRate : slowFixedUpdateRate;
        if (!curRaid.flowFieldLimiter.TimeHasPassed(curUpdateRate)) return;
            
        Vector2 curPlayerGridPos = grid.GetCellPosition(player.position);
        bool playerMovedCells = curPlayerGridPos != curRaid.lastPlayerGridPos;
        if (playerMovedCells) {
            Vector2 predictedPlayerPos = ClampPositionToMap(player.position, PredictedPlayerPosition(1f), player.Radius);
            grid.ScheduleFlowFieldCalculation(predictedPlayerPos);
            curRaid.lastPlayerGridPos = curPlayerGridPos;
        }
    }

    static Portal GetExitPortalFromTransform(Transform trans) {
        if (OnTutorialIntroMap) return trans.GetComponent<Portal>(); // The intro map's only portal
        foreach (Portal portal in curRaid.activeExitPortals) {
            if (portal.transform == trans) {
                return portal;
            }
        }
        Assert.IsTrue(false, "We should not be requesting a portal from a non-valid transform");
        return null;
    }

    static void SpawnInitialExitPortals(Transform exitPortalParent, int exitPortalsCount) {
        if (curRaid.mapInstance.isBossMap) return;
        Assert.IsTrue(exitPortalsCount > 0, $"{nameof(exitPortalsCount)} needs to be 1 or more");
        
        curRaid.activeExitPortals.Clear();
        using var _ = ListPool<Portal>.Get(out List<Portal> possibleExitPortals);
        
        foreach (Transform portalTrans in exitPortalParent) {
            portalTrans.gameObject.SetActive(false);
            if (Vector2.Distance(player.position, portalTrans.position) > curRaid.map.minExtractionDist) {
                possibleExitPortals.Add(portalTrans.GetComponent<Portal>());
            }
        }
        
        Assert.IsTrue(possibleExitPortals.Count >= exitPortalsCount, 
            $"Not enough portals on map, and or spaced too close together. Expected {exitPortalsCount} got {possibleExitPortals.Count}");
        
        possibleExitPortals.Shuffle();
        
        for (int i = 0; i < exitPortalsCount; i++) {
            Portal portal = possibleExitPortals[i];
            portal.Init();
            portal.gameObject.SetActive(true);
            curRaid.activeExitPortals.Add(portal);
        }
        
        // No extraction from the tutorial map!
        if (InTutorialSlaughterMap) {
            foreach (Portal portal in curRaid.activeExitPortals) {
                portal.gameObject.SetActive(false);
            }
            curRaid.activeExitPortals.Clear();
        }
    }

    static bool SpawnFinalExitPortal() {
        for (int i = 0; i < 100; i++) {
            Vector2 randomPos = (Vector2)player.position + Random.insideUnitCircle * Random.Range(0.5f, 1.5f);
            if (Physics.OverlapCircle(randomPos, 0.2f, Masks.StaticLevelMask).Count > 0) continue;
            SpawnExpressExitPortal(randomPos);
            return true;
        }
        return false;
    }

    static void SpawnExpressExitPortal(Vector2 pos) {
        const float shadowOffset = 0.025f;
        const float shadowRadius = 0.16f;
        const float shadowGrowTime = 0.6f;

        Entity portal = SpawnEntity(entityPools.expressExitPortal, pos, Quaternion.identity);
        portal.gameObject.GetComponent<SummonedPortal>().Open();
        Entity shadow = SpawnEntity(entityPools.shadow, pos.Offset(y: -shadowOffset), Quaternion.identity, parent: portal.trans);
        Tween.Custom(shadow.shadow, 0f, shadowRadius, shadowGrowTime, static (shadow, radius) => shadow.SetRadius(radius));
        PlayAudioClip(audio.portalSpawnClip, pos);
    }

    static void PlantBloodMushroom(Vector2 pos) {
        if (curRaid.mapInstance.isBossMap) return;
        if (!persistentFlags.HasFlag(PersistentFlags.BloodMushroomsUnlocked)) return;
        
        const int maxPerMap = 8;
        List<Vector2> spawns = curRaid.map.state.bloodMushroomSpawns;
        if (spawns.Count >= maxPerMap) return;
        
        // Blood near an existing mushroom plants more readily, so they grow in clumps
        const float minSpacing = 0.08f;
        const float clumpRadius = 0.6f;
        bool nearMushroom = false;
        foreach (Vector2 spawn in spawns) {
            float dist = Vector2.Distance(spawn, pos);
            if (dist < minSpacing) return;
            nearMushroom |= dist < clumpRadius;
        }
        
        const float chanceToPlant = 0.03f;
        const float chanceToPlantInClump = 0.2f;
        if (!RollProbability(nearMushroom ? chanceToPlantInClump : chanceToPlant)) return;
        spawns.Add(pos + (Vector2)RotationVector360(0f, 0.1f));
    }

    static Vector2 ClampPositionToMap(Vector2 origin, Vector2 target, float bufferRadius) {
        const float wallSkin = 0.01f; // Keeps a stopped position just off the wall instead of on it
        Vector2 velocity = target - origin;
        Vector2 dir = velocity.normalized;
        float dist = velocity.magnitude;
        
        Vector2 targetPos = target;
        RaycastHit2D hit = Physics2D.Raycast(origin, dir, dist, Masks.StaticLevelMask);
        if (hit) {
            Vector2 insideWall = hit.point + hit.normal * wallSkin;
            targetPos = MoveWithoutCrossingWalls(insideWall, hit.point + hit.normal * bufferRadius);
        }

        // We could still be overlapping, pushed off a few times so a corner pushes it off both walls
        for (int i = 0; i < 4; i++) {
            Collider2D edge = Physics2D.OverlapCircle(targetPos, bufferRadius, Masks.StaticLevelMask);
            if (edge == null) break;
            Vector2 closestPoint = edge.ClosestPoint(targetPos);
            Vector2 awayFromEdge = targetPos - closestPoint;
            float distFromEdge = awayFromEdge.magnitude;
            if (distFromEdge <= Mathf.Epsilon) break;
            targetPos = MoveWithoutCrossingWalls(targetPos, closestPoint + (awayFromEdge / distFromEdge) * bufferRadius);
        }

        return targetPos;

        // A push that would cross a wall stops short of it, so the position never leaves the map
        static Vector2 MoveWithoutCrossingWalls(Vector2 from, Vector2 to) {
            RaycastHit2D wallHit = Physics2D.Linecast(from, to, Masks.StaticLevelMask);
            return wallHit ? wallHit.point + wallHit.normal * wallSkin : to;
        }
    }

}
