using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "GameplayConfig", menuName = "Scriptable Objects/GameplayConfig")]
public class GameplayConfig : ScriptableObject {

    [Header("Attack")]
    public float attackDelay;
    public float cappedMinAttackDelay;
    public int damage;
    public float rangeInSeconds;
    public float accuracy;
    public float projectileSpeed;
    // 0 shoots straight in the cardinal direction, 1 shoots exactly where the mouse/stick is pointing
    [Range(0f, 1f)] public float aimAssistBias = 0.3f;
    // Each shot shakes more the slower the firerate, from min at cappedMinAttackDelay up to max at shootShakeMaxDelay
    public float shootShakeMinMagnitude = 0.01f;
    public float shootShakeMaxMagnitude = 0.03f;
    public float shootShakeMaxDelay = 0.6f;

    [Header("Crit")]
    public float defaultCritChance;
    public float defaultCritMulti;

    [Header("Player")]
    public float baseSpeed;
    public float repeatCollisionDamageDelay;

    [Header("Teleport")]
    public float teleportDistance = 0.4f;
    // When the teleport's end position is blocked, free spots up to this far from it are tried before cutting the teleport short
    public float teleportGraceRadius = 0.12f;
    public int teleportGraceSteps = 4;
    public float teleportHiddenDuration = 0.08f;
    public float teleportInvulnerabilityDuration = 0.3f;
    public float teleportBaseCooldown = 0.8f;
    public float teleportMaxCooldown = 1.5f;
    public float teleportCooldownIncreasePerRapidUse = 0.25f;
    public float teleportRapidUseWindow = 0.3f;
    // After teleporting, holding roughly the same direction slides the player, tapering from the start speed down to normal run speed
    public float teleportSlideDuration = 0.42f;
    public float teleportSlideStartSpeedMulti = 1.5f;
    // How far the move input can be from the teleport direction (in degrees) and still count as the same general direction
    public float teleportSlideMaxAngle = 45f;

    [Header("Enemy Separation")]
    // Scales the spacer collider radii, values above 1 keep a small gap between enemies
    public float separationRadiusScale = 1.15f;
    public float separationStrength = 3f;
    public float maxSeparationSpeed = 0.6f;
    // How fast the separation velocity catches up to its target, lower is smoother but lets enemies overlap longer
    public float separationSmoothing = 12f;

    [Header("Enemy Lanes")]
    // Each enemy bends its flow field direction by up to this many degrees to one side, so groups spread out instead of following one line
    public float laneMaxAngle = 25f;
    // The bend fades out as enemies get closer than this to the player, so they still reach them
    public float laneFullStrengthDistance = 2f;
    // How far ahead the bent direction is checked for walls, if it's blocked the enemy goes back to the flow field direction
    public float laneWallCheckDistance = 0.3f;
    // Debug: tints enemies by ring, red chase, yellow mid, cyan for the rest
    public bool showEnemyRingTint;

    [Header("Portal")]
    public float portalSummonTime;
    public float portalPostSummonDelay;
    public float portalActiveDuration;

    [Header("Misc")]
    public float distancePerUnit;
    public int raidsPerTraderRestock;
    public float projectileGravity;

    [Header("Encumberment")]
    public int defaultStartingEncumberingWeight;
    public int maxEncumberedWeight;
    public float maxEncumberedSpeedReduction;

    [Header("Stat Upgrades")]
    public float bleedResistIncPerLevel;
    public int carryCapacityIncPerLevel;
    public float critChanceIncPerLevel;
    public float critMultiplierIncPerLevel;
    public float damageMultiplierIncPerLevel;
    public float firerateIncPerLevel;
    public int healthIncPerLevel;
    public int healingIncOnRaidExitPerLevel;
    public float healingSpeedIncPerLevel;
    public float lootingSpeedIncPerLevel;
    public float movementSpeedIncPerLevel;
    public float projectileCountIncPerLevel;

    [Header("Skill Xp")]
    public float hasteXpPerItemDiscovered = 5f;
    public float hasteXpPerSlide = 1f;
    public float intellectXpPerCrit = 3f;
    public float lifeBloodXpPerDamageTaken = 0.5f;
    public float lifeBloodXpPerHealing = 0.5f;
    public float strengthXpPerDamageDealt = 0.1f;
    public float strengthXpPerKill = 2f;
    public float strengthXpPerOverweightDistance = 3f; // At fully overweight, scaled down by how overweight

    [Header("Soul Drops")]
    public int maxSoulsPerDrop = 5;
    public float soulPickupRadius = 0.6f;
    public float soulVacuumStartSpeed = 1f;
    public float soulVacuumAcceleration = 12f;
    // Each soul collected in quick succession plays its sound a step higher, resetting after a gap
    public float soulCollectPitchStepSemitones = 1f;
    public int soulCollectMaxPitchSteps = 12;
    public float soulCollectComboResetTime = 0.4f;

    [Header("Stat Minimums")]
    // The lowest a stat can go after every item's adjustment is added up
    public float minCritChance = 0f;
    public float minCritMulti = 1f;
    public float minDamageMulti = 0.1f;
    public float minFireratePercentage = 0.2f;
    public float minProjectileCount = 1f;
    public float minRangePercentage = 0.2f;

    [Header("Searching")]
    public float discoverSlotTime;
    public float discoverItemTime;

    // Added to every wave's max time and early delay on the first two raids of the first map, so new players aren't rushed
    [Header("New Player Waves")]
    public float firstRaidExtraMaxTime = 10f;
    public float firstRaidExtraEarlyDelay = 5f;
    public float secondRaidExtraMaxTime = 5f;
    public float secondRaidExtraEarlyDelay = 2.5f;

}
