using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CreateAssetMenu(fileName = "MapReference", menuName = "Scriptable Objects/MapReference")]
public class MapData : UuidScriptableObject {

    public string displayName;
    public string sceneReference;
    public RaidSpawnPattern spawning;
    [Tooltip("Played on its own map after the last wave is cleared. Empty means the raid ends with an exit portal")]
    public BossFight bossFight;
    public MapWaterSettings waterSettings;
    public Texture2D minimapTexture;
    public Material environmentMaterial;
    [Tooltip("Pulls characters toward the map's light. Alpha is the strength")]
    public Color characterTint = Color.clear;
    
    [Header("Additional Info")]
    public Sprite icon;
    public Texture2D previewImage;
    public string difficultyText;
    public string unlockRequirement;
    [Tooltip("Not in this build yet: can't be unlocked and shows as coming soon")]
    public bool comingSoon;

    [Header("Variables")]
    public int altarSoulPrice;
    public int exitPortalSoulPrice;
    public int exitPortalsCount;
    public float minExtractionDist;
    public bool playerCantBleed;
    
    [Header("Eye Upgrade Drop Chances")]
    public float eyeUpgradeOnBodyChance;
    public float consecutiveEyeUpgradeChanceReductionOnBody;

    [Header("Loot Increase")]
    public float commonLootRarityIncrease;
    public float uncommonLootRarityIncrease;
    public float rareLootRarityIncrease;
    public float epicLootRarityIncrease;
    public float legendaryLootRarityIncrease;

    public class State {
        public int mapUuid; // Saves find their map by this, so maps can be added or reordered
        public bool isUnlocked;
        public bool unlockRevealPending; // Unlocked, but the map selection screen hasn't played the unlock burn yet
        public List<Vector2> bloodMushroomSpawns;
    }
    
    [NonSerialized] public State state;
    
    // -------------------------------------------------------------
    // Interface to inject different raid spawn patterns for testing
    // -------------------------------------------------------------

#if UNITY_EDITOR
    static Func<RaidSpawnPattern> GetInjectedRaidSpawnPattern;
    
    public void SetRaidSpawnPatternInjection(Func<RaidSpawnPattern> injectedFunc) {
        GetInjectedRaidSpawnPattern = injectedFunc;
    }

    void OnEnable() {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    void OnDisable() {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
    }

    RaidSpawnPattern originalRaidSpawnPattern;

    void OnPlayModeStateChanged(PlayModeStateChange stateChange) {
        switch (stateChange) {
            case PlayModeStateChange.EnteredPlayMode:
                if (GetInjectedRaidSpawnPattern != null) {
                    originalRaidSpawnPattern = spawning;
                    spawning = GetInjectedRaidSpawnPattern != null ? GetInjectedRaidSpawnPattern() : spawning;
                }
                break;
            case PlayModeStateChange.ExitingPlayMode:
                if (originalRaidSpawnPattern != null) {
                    spawning = originalRaidSpawnPattern;
                }
                break;
        }
    }
    
#endif

}
