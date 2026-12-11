using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using static GameData;
using Random = UnityEngine.Random;

public static partial class Game {
    
    public class Player : Entity {
        public CapsuleCollider2D hurtCollider;
        public Vector3 velocity;
        public Vector3 predictedVelocity;
        public bool paused;
        
        public int nextIdleAnimHash;
        public int nextIdleDir;
        
        public bool bleeding;
        public Limiter bleedLimiter;

        // Poison makes the player take increased damage while above a health percent, like the enemy poison upgrade
        public bool isPoisoned;
        public float poisonDamageMulti;
        public float poisonEndTime;

        public Limiter attackLimiter;
        public Limiter enemyCollisionDamageLimiter;
        
        public float lastShotTime;
        public int consecutiveShotCount;
        public float curStepDistance;

        public EscalatingCooldown teleportCooldown;
        public bool isTeleporting;
        public float teleportEndTime;
        public Vector2 teleportDestination;
        public Vector2 teleportDir;
        public float invulnerableUntil;

        public bool isSliding;
        public float slideStartTime;
        public bool voidStepReady; // The next main shot gets the Void Step damage

        public ItemConsumption consumption;
        public bool isConsumingItem => consumption.tween.isAlive;
        
        public HealingOverTime healing;
        public bool isHealingOverTime => health > 0 && healing.tween.isAlive;

        public Sprite defaultPlayerPreviewSprite;
        public PlayerState state;
    }
    
    public class PlayerState {
        public int initHealth;
        public int coinCurrency;
        public int hasteSkillLevel;
        public int intellectSkillLevel;
        public int lifeBloodSkillLevel;
        public int strengthSkillLevel;
        // Xp into the current level
        public int hasteSkillXp;
        public int intellectSkillXp;
        public int lifeBloodSkillXp;
        public int strengthSkillXp;
    }

    // Skill xp earned in the raid, only counts when the player extracts
    public struct RaidSkillXp {
        public float earned;
        // Filled in on extraction for the xp bar animation
        public int startLevel, startXp, endLevel, endXp;
    }

    public struct SkillXpData {
        public RaidSkillXp haste;
        public RaidSkillXp intellect;
        public RaidSkillXp lifeBlood;
        public RaidSkillXp strength;
    }

    public enum PlayerStat {
        BleedResist, CarryCapacity, CritChance, CritMulti, DamageMulti, FireratePercentage, Health, 
        HealingSpeed, ItemHealing, LootingSpeed, MovementSpeedPercentage, ProjectileCount, RangePercentage,
    }

    static class PlayerAnimations {
        public static int runSide = Animator.StringToHash("PlayerRunSide");
        public static int runUp = Animator.StringToHash("PlayerRunUp");
        public static int runDown = Animator.StringToHash("PlayerRunDown");
        public static int idleSide = Animator.StringToHash("PlayerIdleSide");
        public static int idleUp = Animator.StringToHash("PlayerIdleUp");
        public static int idleDown = Animator.StringToHash("PlayerIdleDown");
        public static int death = Animator.StringToHash("PlayerDeath");
        public static int drink = Animator.StringToHash("PlayerDrink");
        public static int eat = Animator.StringToHash("PlayerEat");
        public static int bandage = Animator.StringToHash("PlayerBandage");
        public static int slideSide = Animator.StringToHash("PlayerSlideSide");
        public static int slideDown = Animator.StringToHash("PlayerSlideDown");
        public static int slideUp = Animator.StringToHash("PlayerSlideUp");
    }

    const int startingSoulCurrency = 100;

    public static Player player => entities.player;

    static Player MakePlayer() {
        Player newPlayer = SpawnEntity<Player>(prefabs.player, Vector3.zero, Quaternion.identity, null, EntityLifetime.Global);
        newPlayer.hurtCollider = newPlayer.gameObject.GetComponentInChildren<CapsuleCollider2D>();
        newPlayer.defaultPlayerPreviewSprite = playerPanel.previewImage.sprite;
        newPlayer.teleportCooldown = new(
            config.gameplay.teleportBaseCooldown,
            config.gameplay.teleportMaxCooldown,
            config.gameplay.teleportCooldownIncreasePerRapidUse,
            config.gameplay.teleportRapidUseWindow
        );
        return newPlayer;
    }

    static void InitPlayerState(Player instancedPlayer, GameState gameState) {
        instancedPlayer.state = gameState?.playerState ?? new();
        // We want to make sure that the player health is never <= zero
        int startingHealth = instancedPlayer.state.initHealth;
        instancedPlayer.health = startingHealth <= 0f ? FullPlayerHealth() : startingHealth;
    }

    static void InitPlayer() {
        player.animator.Play(PlayerAnimations.idleDown);
        player.nextIdleAnimHash = PlayerAnimations.idleDown;
    }

    static void DeinitPlayer() {
        player.bleeding = false;
        player.isPoisoned = false;
        // When dead, the poison visuals stay through the death animation and are removed in OnGameOverExit
        if (player.health > 0) {
            RemovePoisonedEffect(player);
        }
        player.velocity = Vector3.zero;
        // The raid can end mid teleport, so the player needs to be made visible and hittable again
        SetPlayerTeleportHidden(false);
        player.isTeleporting = false;
        player.isSliding = false;
        player.voidStepReady = false;
        player.invulnerableUntil = 0f;
        player.teleportCooldown.Reset();
        playerPanel.previewImage.sprite = player.defaultPlayerPreviewSprite;
        if (player.health > 0) { // Extracting heals to full, a dead player stays dead
            player.health = FullPlayerHealth();
        }
    }
    
    public static void PlayerOnExitPortalSummoned(Portal portal) {
        if (trinkets.equiped is not PortalBlastTrinket portalBlast) return;

        Vector2 portalPos = portal.transform.position;
        foreach (Enemy enemy in entities.enemies) {
            if (enemy.health <= 0) continue; // Already dying, death gets handled in UpdateEnemies
            if (Vector2.Distance(portalPos, enemy.Center) > portalBlast.killRadius) continue;
            DamageEnemy(enemy, enemy.health, isCriticalStrike: false, useEnemyDamageMultiplier: false);
        }

        if (!string.IsNullOrEmpty(portalBlast.activationPopUpText)) {
            SpawnTrinketActivationText(portalBlast.activationPopUpText);
        }
    }
    
    static void PausePlayer() {
        CancelTeleport();
        player.paused = true;
    }
    
    static void ResumePlayer() {
        player.paused = false;
    }
    
    static void PlayerOnBossMapEnter() {
        player.bleeding = false;
        player.health = FullPlayerHealth();
    }

    static void PlayerOnEnemyDeath(Enemy enemy) {
        if (trinkets.equiped is SpeedBoostTrinket speedBoost) {
            if (++trinkets.data.trackingCount >= speedBoost.killsPerBoost) {
                trinkets.data.trackingCount = 0;
                trinkets.data.activeDuration.Add(speedBoost.duration);
            }
        }
        
        AddRaidSkillXp(ref curRaid.data.skillXp.strength, config.gameplay.strengthXpPerKill);

        DemonEyeInstance eye = demonEye.equiped;
        const float explosionKillWindow = 0.3f; // Explosion damage lands 0.1s after the blast and deaths are picked up a little later
        bool killedByExplosion = enemy.explosionHitTime > 0f && Time.time - enemy.explosionHitTime < explosionKillWindow;
        if (killedByExplosion && eye.explosion.HasValue && eye.chainReactionAugment.TryGetValue(out var chainReaction) && RollProbability(chainReaction.probability)) {
            Explode(eye, enemy.position);
        }
        if (enemy.poison.HasValue && eye.plagueAugment.TryGetValue(out var plague)) {
            int plagueDamage = Mathf.RoundToInt(GetBaseDamage() * plague.damageMulti);
            SpawnHazard(entityPools.poisonPool, enemy.position, plagueDamage, Masks.EnemyMask, plague.duration, plague.tickInterval);
        }
    }

    static void UpdatePlayer() {
        if (player.paused) return;
        
        if (player.bleeding && player.bleedLimiter.TimeHasPassed(5f)) {
            // Bleeding never takes the player below the auto stop threshold, so it can't kill them
            const int maxBleedDamage = 5;
            int bleedDamage = Mathf.Min(maxBleedDamage, player.health - AutoBleedStopHealth());
            if (bleedDamage > 0) {
                player.health -= bleedDamage;
                PlayPlayerDamageFeedback(bleedDamage);

                Entity bloodDrop = SpawnEntity(entityPools.bloodDrop, OffsetY(player.position, 0.11f), Quaternion.identity);
                AddParentEffect(bloodDrop, player, 0.4f);
                DestroyEntity(bloodDrop, 0.8f);

                Tween.PunchScale(playerInfo.bleedDebuffIcon.transform, Vector3.one * 0.8f, 0.25f, 5f);
            }

            if (PlayerHealthIsAtAutoBleedStop()) {
                player.bleeding = false;
            }
        }

        if (player.isPoisoned && Time.time >= player.poisonEndTime) {
            player.isPoisoned = false;
            RemovePoisonedEffect(player);
        }

        // The player can't move or shoot while hidden mid teleport
        if (player.isTeleporting) {
            if (Time.time < player.teleportEndTime) return;
            FinishTeleport();
        }

        if (player.isConsumingItem) {
            player.nextIdleAnimHash = PlayerAnimations.idleDown;
            return;
        }

        if (PlayerInventoryIsOpen) {
            player.velocity = Vector3.zero;
            return;
        }
        
        Vector2 moveInput = inputs.move.ReadVector2();
        Vector2 prevPos = player.position;

        if (inputs.dash.WasPressedThisFrame() && player.teleportCooldown.TryUse()) {
            StartTeleport(moveInput);
            return;
        }

        float speed = GetPlayerSpeed();
        Vector3 frameVelocity = new Vector3(moveInput.x, moveInput.y, 0f) * speed;
        
        const float minMagnitudeNeededToMove = 0.25f;
        if (moveInput.magnitude <= minMagnitudeNeededToMove) {
            frameVelocity = Vector3.zero;
        }

        bool sliding = UpdateSlide(moveInput);
        if (sliding) {
            float slideComp = (Time.time - player.slideStartTime) / config.gameplay.teleportSlideDuration;
            float slideSpeed = speed * Mathf.Lerp(config.gameplay.teleportSlideStartSpeedMulti, 1f, slideComp);
            player.velocity = player.teleportDir * slideSpeed;
        }
        else {
            const float acceleration = 18f;
            player.velocity = Vector3.Lerp(player.velocity, frameVelocity, acceleration * Time.deltaTime);
        }
        
        player.position += player.velocity * Time.deltaTime;
        float distanceMoved = Vector2.Distance(prevPos, player.position);
        player.curStepDistance += distanceMoved;
        if (distanceMoved > 0f) {
            AddRaidSkillXp(ref curRaid.data.skillXp.strength, distanceMoved * GetOverweightCompletion() * config.gameplay.strengthXpPerOverweightDistance);
        }

        // Update player's smooth velocity for velocity prediction
        {
            const float predictionSmoothingTime = 0.25f; // Controls how fast we react to velocity changes (0.05 is fast, 0.3 is slow)
            float smoothingComp = 1f - Mathf.Exp(-Time.deltaTime / predictionSmoothingTime); // Makes lerp completion stable at low framerates
            Vector2 actualFrameVelocity = ((Vector2)player.position - prevPos) / Time.deltaTime;
            player.predictedVelocity = Vector2.Lerp(player.predictedVelocity, actualFrameVelocity, smoothingComp);
        }
        
        bool hasVelocity = player.velocity.magnitude > 0.001f;
        bool hasFrameVelocity = frameVelocity.magnitude > Mathf.Epsilon;

        if (hasFrameVelocity) {
            Vector2 moveDir = moveInput.normalized;
            bool movingPredominatelyVertical = Mathf.Abs(moveDir.y) > 0.93f;
            
            if (!movingPredominatelyVertical) {
                player.nextIdleDir = moveDir.x < 0 ? -1 : 1;
                player.nextIdleAnimHash = PlayerAnimations.idleSide;
            }
            else if (moveDir.y > 0) {
                player.nextIdleAnimHash = PlayerAnimations.idleUp;
            }
            else {
                player.nextIdleAnimHash = PlayerAnimations.idleDown;
            }
        }
        player.spriteRenderer.flipX = player.nextIdleDir < 0;

        if (sliding) {
            if (Mathf.Abs(player.teleportDir.x) > 0.1f) {
                player.spriteRenderer.flipX = player.teleportDir.x < 0;
                player.animator.Play(PlayerAnimations.slideSide);
            }
            else if (player.teleportDir.y > 0) {
                player.animator.Play(PlayerAnimations.slideUp);
            }
            else {
                player.animator.Play(PlayerAnimations.slideDown);
            }
        }
        else if (!hasFrameVelocity) {
            player.animator.Play(player.nextIdleAnimHash);
        }
        else if (player.nextIdleAnimHash == PlayerAnimations.idleUp) {
            player.animator.Play(PlayerAnimations.runUp);
        }
        else if (player.nextIdleAnimHash == PlayerAnimations.idleDown) {
            player.animator.Play(PlayerAnimations.runDown);
        }
        else {
            player.animator.Play(PlayerAnimations.runSide);
        }
        
        bool playerStepped = !sliding && moveInput != Vector2.zero && player.curStepDistance > 0.18f;
        bool playerSlidStepped = sliding && player.curStepDistance > 0.12f;
        if (playerStepped || playerSlidStepped) {
            SpawnEntityOneShot(entityPools.runSmoke, OffsetY(player.position, 0.043f), Quaternion.identity);
            PlayAudioClip(audio.footStepClip, player.position);
            player.curStepDistance = 0f;
            
            if (trinkets.equiped is HealingStepsTrinket healingSteps) {
                if (++trinkets.data.trackingCount >= healingSteps.stepsPerHeal) {
                    HealPlayer(healingSteps.healing);
                    SpawnTrinketActivationText($"+{healingSteps.healing:N0}", config.styles.increaseDescColor);
                    trinkets.data.trackingCount = 0;
                }
            }
        }
        
        bool hasAimDir = TryGetAimDirection(GetPlayerEyePos(), out Vector2 aimDir);
        bool wantsToShoot = UsingController ? hasAimDir : hasAimDir && (inputs.attack.IsPressed() || ShouldAutoShoot(aimDir));

        bool setNextIdleToFaceAimingDirection = !hasVelocity;
        if (setNextIdleToFaceAimingDirection) {
            // From the center, because the eye moves with the facing and would flip it back and forth on a boundary
            TryGetAimDirection(player.Center, out Vector2 facingDir);
            switch (CardinalDirFromVector(facingDir)) {
                case CardinalDir.Right:
                case CardinalDir.Left:
                    player.nextIdleAnimHash = PlayerAnimations.idleSide;
                    player.nextIdleDir = facingDir.x < 0f ? -1 : 1;
                    break;
                case CardinalDir.Up:
                    player.nextIdleAnimHash = PlayerAnimations.idleUp;
                    break;
                case CardinalDir.Down:
                    player.nextIdleAnimHash = PlayerAnimations.idleDown;
                    break;
            }
        }
        
        if (!wantsToShoot) return;
        
        // This needs to be after the wantsToShoot check and not OR'd with it because it will reset the delay when we're not even shooting
        bool canShoot = player.attackLimiter.TimeHasPassed(GetFirerateDelay());
        if (!canShoot) return;
        
        aimDir = AddInaccuracy(aimDir);
        PlayAudioClip(audio.shootClip, player.position);
        float mainShotDamageMulti = 1f;
        if (player.voidStepReady && demonEye.equiped.voidStepAugment.TryGetValue(out var voidStep)) {
            mainShotDamageMulti = voidStep.damageMulti;
        }
        player.voidStepReady = false;
        ShootProjectile(aimDir, isMainProjectile: true, damageMulti: mainShotDamageMulti);
        SpawnEntityOneShot(entityPools.muzzleFlash, GetPlayerEyePos(), LookRotation(aimDir), player.trans);
        EmitBarrelSmoke(GetPlayerEyePos(), aimDir);
        float firerateSlowness = Mathf.InverseLerp(config.gameplay.cappedMinAttackDelay, config.gameplay.shootShakeMaxDelay, GetFirerateDelay());
        float shootShakeMagnitude = Mathf.Lerp(config.gameplay.shootShakeMinMagnitude, config.gameplay.shootShakeMaxMagnitude, firerateSlowness);
        ShakeCameraDirectional(aimDir, frequency: 6f, magnitude: shootShakeMagnitude, duration: 0.15f);
        AnimateCrosshairShot();

        if (demonEye.equiped.cannonShot.TryGetValue(out var cannonShot)) {
            TriggerCannonShockwave(GetPlayerEyePos(), cannonShot);
        }

        if (trinkets.equiped is CauterizingWoundsTrinket cauterizingWounds) {
            if (player.bleeding && RollProbability(cauterizingWounds.chancePerShotToStopBleeding)) {
                player.bleeding = false;
                SpawnTrinketActivationText(cauterizingWounds.activationText);
            }
        }

        if (demonEye.equiped.scatterShot.TryGetValue(out var scatterShot) && RollProbability(scatterShot.probability)) {
            ShootScatterProjectiles(aimDir, scatterShot);
        }

        if (demonEye.equiped.doubleTapAugment.TryGetValue(out var doubleTap) && RollProbability(doubleTap.probability)) {
            ShootProjectile(aimDir, isMainProjectile: false, spawnDelay: doubleTap.delayBetweenShots);
        }

        float consecutiveShotDelay = GetFirerateDelay() * 1.5f;
        if (Time.time - player.lastShotTime <= consecutiveShotDelay) {
            player.consecutiveShotCount++;
        }
        else {
            player.consecutiveShotCount = 0;
            if (demonEye.equiped.overdriveAugment.HasValue) {
                demonEye.equiped.overdriveAugment.GetValue().curConsecutiveHitCount = 0;
            }
        }
        
        if (demonEye.equiped.blast.TryGetValue(out var blast) && player.consecutiveShotCount > 0 && player.consecutiveShotCount % blast.numshotsUntilOverheat == 0) {
            TriggerOverheatBlast(blast);
        }
            
        player.lastShotTime = Time.time;
    }

    static void StartTeleport(Vector2 moveInput) {
        Vector2 dir;
        if (moveInput.magnitude > 0.25f) {
            dir = moveInput.normalized;
        }
        else if (player.nextIdleAnimHash == PlayerAnimations.idleUp) {
            dir = Vector2.up;
        }
        else if (player.nextIdleAnimHash == PlayerAnimations.idleDown) {
            dir = Vector2.down;
        }
        else {
            dir = new(player.nextIdleDir < 0 ? -1f : 1f, 0f);
        }

        player.teleportDir = dir;
        player.teleportDestination = GetTeleportDestination(dir);
        player.isTeleporting = true;
        player.isSliding = false;
        player.teleportEndTime = Time.time + config.gameplay.teleportHiddenDuration;
        player.invulnerableUntil = player.teleportEndTime + config.gameplay.teleportInvulnerabilityDuration;
        player.velocity = Vector3.zero;
        SetPlayerTeleportHidden(true);
        
        Entity outTeleportFxEntity = SpawnEntityOneShot(entityPools.teleportOut, player.position, Quaternion.identity);
        PlayAudioClip(audio.teleportOutClip, outTeleportFxEntity.position);
        
        ShakeCamera(8f, 0.04f, 0.4f);
        CameraPunchZoom(3f, 0.05f, 0.15f);
    }
    
    static void CancelTeleport() {
        player.isTeleporting = false;
        SetPlayerTeleportHidden(false);
    }

    static void FinishTeleport() {
        player.position = new(player.teleportDestination.x, player.teleportDestination.y, player.position.z);
        player.isTeleporting = false;
        player.voidStepReady = true;
        SetPlayerTeleportHidden(false);

        Entity outTeleportFxEntity = SpawnEntityOneShot(entityPools.teleportOut, player.position, Quaternion.identity);
        PlayAudioClip(audio.teleportOutClip, outTeleportFxEntity.position);

        // Still holding towards where they teleported carries the teleport's momentum into a slide, letting go means no slide
        if (MoveInputInTeleportDirection(inputs.move.ReadVector2())) {
            player.isSliding = true;
            player.slideStartTime = Time.time;
            AddRaidSkillXp(ref curRaid.data.skillXp.haste, config.gameplay.hasteXpPerSlide);
        }
    }

    static bool UpdateSlide(Vector2 moveInput) {
        if (!player.isSliding) return false;

        bool slideFinished = Time.time - player.slideStartTime >= config.gameplay.teleportSlideDuration;
        if (slideFinished || !MoveInputInTeleportDirection(moveInput)) {
            player.isSliding = false;
        }
        return player.isSliding;
    }

    // Analog input is never exactly the teleport direction, so anything within the max angle counts as the same general direction
    static bool MoveInputInTeleportDirection(Vector2 moveInput) {
        if (moveInput.magnitude <= 0.25f) return false;
        return Vector2.Angle(moveInput, player.teleportDir) <= config.gameplay.teleportSlideMaxAngle;
    }

    static void SetPlayerTeleportHidden(bool hidden) {
        player.spriteRenderer.enabled = !hidden;
        player.hurtCollider.enabled = !hidden;
    }

    static Vector2 GetTeleportDestination(Vector2 dir) {
        ContactFilter2D filter = new() {
            useTriggers = false, 
            layerMask = Physics2D.GetLayerCollisionMask(player.gameObject.layer),
            useLayerMask = true,
        };
        
        float distance = config.gameplay.teleportDistance;
        
        Vector2 unobstructedEndPos = (Vector2)player.position + dir * distance;
        if (!Physics.ColliderCheck(player.collider, unobstructedEndPos, filter)) {
            return unobstructedEndPos;
        }

        // Check if we are trying to teleport across colliders and give some grace for it
        {
            Vector2 perp = new(-dir.y, dir.x);
            Span<Vector2> testingOffsets = stackalloc Vector2[] {
                dir, perp, -perp, -dir,
                (-dir + perp).normalized, (-dir - perp).normalized,
                (dir + perp).normalized, (dir - perp).normalized,
            };

            int steps = Mathf.Max(1, config.gameplay.teleportGraceSteps);
            for (int step = 1; step <= steps; step++) {
                float offsetDist = (config.gameplay.teleportGraceRadius * step) / steps;
                foreach (Vector2 offset in testingOffsets) {
                    Vector2 candidate = unobstructedEndPos + (offset * offsetDist);
                    if (!Physics.ColliderCheck(player.collider, candidate, filter)) {
                        return candidate;
                    }
                }
            }
        }
        
        using var _ = ListPool<RaycastHit2D>.Get(out var hits);
        player.collider.Cast(dir, filter, hits, distance);
        foreach (RaycastHit2D hit in hits) {
            distance = Mathf.Min(distance, hit.distance);
        }

        return (Vector2)player.position + dir * distance;
    }

    // Mouse and keyboard only, when an enemy or rock is along the aim within projectile range
    static bool ShouldAutoShoot(Vector2 aimDir) {
        if (settings.autoShoot.curIndex == 0) {
            return false;
        }
        float range = config.gameplay.projectileSpeed * GetProjectileRangeInSeconds();
        const float autoShootRadius = defaultProjectileRadius * 1.4f;
        return Physics2D.CircleCast(GetPlayerEyePos(), autoShootRadius , aimDir, range, Masks.TargetableMask);
    }

    // The mouse aim is measured from origin. The controller aim is the stick, so origin doesn't matter.
    static bool TryGetAimDirection(Vector2 origin, out Vector2 aim) {
        bool hasAim = TryGetAimVector(origin, out aim);
        aim = aim.normalized;
        return hasAim;
    }

    static bool TryGetAimVector(Vector2 origin, out Vector2 aim) {
        aim = Vector2.zero;

        if (UsingController) {
            Vector2 stick = inputs.aim.ReadVector2();
            if (stick.magnitude <= ControllerNavigation.stickDeadzone) {
                return false;
            }

            aim = stick;
            return true;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null) {
            return false;
        }

        Vector2 mouseWorldPos = camera.main.ScreenToWorldPoint(mouse.position.ReadValue());
        Vector2 toMouse = mouseWorldPos - origin;
        if (toMouse.sqrMagnitude <= Mathf.Epsilon) {
            return false;
        }

        aim = toMouse;
        return true;
    }

    // One shared world space system so puffs stay put as the player moves
    static BarrelSmoke barrelSmoke;

    static void EmitBarrelSmoke(Vector2 position, Vector2 aimDir) {
        if (!prefabs.barrelSmoke) return;
        if (!barrelSmoke) {
            barrelSmoke = UnityEngine.Object.Instantiate(prefabs.barrelSmoke, runner.transform);
        }
        barrelSmoke.Emit(position, aimDir, player.velocity);
    }

    static Vector3 GetPlayerEyePos() {
        bool isMoving = player.velocity.magnitude > 0.1f;
        Vector2 eyeOffset = Vector2.zero;
        
        bool goingOrFacingUp = player.nextIdleAnimHash == PlayerAnimations.idleUp;
        if (goingOrFacingUp) {
            eyeOffset = isMoving ? new(0.0065f, 0.186f) : new(0.0065f, 0.1938f);
        }
        
        bool goingOrFacingDown = player.nextIdleAnimHash == PlayerAnimations.idleDown;
        if (goingOrFacingDown) {
            eyeOffset = isMoving ? new(0.0065f, 0.1718f) : new(0.0065f, 0.1819f);
        }
        
        bool goingOrFacingSideways = player.nextIdleAnimHash == PlayerAnimations.idleSide;
        if (goingOrFacingSideways) {
            eyeOffset = isMoving ? new(0.0264f, 0.172f) : new(0.0062f, 0.1818f);
            eyeOffset.x *= player.nextIdleDir < 0 ? -1f : 1f;
        }
        
        if (player.isSliding) {
            if (goingOrFacingSideways) {
                eyeOffset = new(0.0163f, 0.1218f);
                eyeOffset.x *= player.nextIdleDir < 0 ? -1f : 1f;
            }
            else if (goingOrFacingUp) {
                eyeOffset = new(0.0064f, 0.1324f);
            }
            else {
                eyeOffset = new(0.0064f, 0.112f);
            }
        }
        
        return player.position + (Vector3)eyeOffset;
    }

    static Vector2 AddInaccuracy(Vector2 shootDir) {
        const float maxInaccuracyAngle = 18f;
        float maxAccuracyAngle = maxInaccuracyAngle * (1f - config.gameplay.accuracy);
        float accuracyAngle = Random.Range(-maxAccuracyAngle, maxAccuracyAngle);
        return Quaternion.AngleAxis(accuracyAngle, Vector3.forward) * shootDir;
    }

    static void ShootProjectile(Vector2 shootDir, bool isMainProjectile, float damageMulti = 1f, float? spawnDelay = default) {
        float projectileSpeed = config.gameplay.projectileSpeed;
        Vector2 velocity = shootDir.normalized * projectileSpeed; 
        
        float? flatCritChance = default;
        if (!isMainProjectile) {
            if (demonEye.equiped.multiProjectileCritAugment.TryGetValue(out var multiProjCrit)) {
                flatCritChance = multiProjCrit.probability;
            }
            if (demonEye.equiped.overheatProcAugment.TryGetValue(out var overheatProc) && demonEye.equiped.blast.TryGetValue(out var blast)) {
                if (RollProbability(overheatProc.probability)) {
                    TriggerOverheatBlast(blast);
                }
            }
        }
        
        ProjectileTypeFlags flags = ProjectileTypeFlags.None;
        if (demonEye.equiped.overdriveAugment.HasValue) {
            flags |= ProjectileTypeFlags.Overdrive;
        }

        EntityPool<Projectile> pool = demonEye.equiped.cannonShot.HasValue ? entityPools.cannonProjectile : entityPools.projectile;
        if (demonEye.equiped.reflectingShot.TryGetValue(out var reflecting) && RollProbability(reflecting.probability)) {
            _SpawnProjectile(GetPlayerEyePos(), velocity, pool, flags | ProjectileTypeFlags.ReflectedShot);
        }
        else {
            _SpawnProjectile(GetPlayerEyePos(), velocity, pool, flags);
        }

        // Helper method just to forward the passed in parameters
        void _SpawnProjectile(Vector2 pos, Vector2 vel, EntityPool<Projectile> pool, ProjectileTypeFlags flgs) {
            float lifeTime = GetProjectileRangeInSeconds();
            SpawnProjectile(pool, pos, vel, lifeTime, player, typeFlags: flgs, damageMulti: damageMulti, spawnDelay: spawnDelay, flatCritChance: flatCritChance);
        }
    }

    static void ShootScatterProjectiles(Vector2 aimDir, ScatterShotEyeUpgrade.InstanceData scatterShot) {
        int pairCount = (scatterShot.extraProjectileCount + 1) / 2;
        float angleStep = scatterShot.spreadAngle * 0.5f / Mathf.Max(pairCount, 1);
        for (int i = 0; i < scatterShot.extraProjectileCount; i++) {
            float side = i % 2 == 0 ? 1f : -1f;
            float angle = side * (i / 2f + 1) * angleStep;
            Vector2 dir = Quaternion.AngleAxis(angle, Vector3.forward) * aimDir;
            ShootProjectile(dir, isMainProjectile: false, damageMulti: scatterShot.splitDamageMultiplier);
        }
    }
    
    static void AddSoulsTowardsSoulVolley(int souls) {
        if (!demonEye.equiped.soulVolley.HasValue) return;
        
        ref var soulVolley = ref demonEye.equiped.soulVolley.GetValue();
        soulVolley.curSoulsTowardsVolley += souls;
            
        int soulsNeeded = soulVolley.soulsNeededPerVolley;
        if (demonEye.equiped.hungrySoulsAugment.TryGetValue(out var hungrySouls)) {
            soulsNeeded = Mathf.Max(soulsNeeded - hungrySouls.soulsNeededReduction, 1);
        }
        if (soulVolley.curSoulsTowardsVolley >= soulsNeeded) {
            soulVolley.curSoulsTowardsVolley %= soulsNeeded; // Keep any overflow
                
            List<Collider2D> targetEnemies = Physics.OverlapCircle(player.position, GetProjectileRangeDistance(), Masks.EnemyMask);

            targetEnemies.Sort((a, b) => {
                float distA = (a.transform.position - player.position).sqrMagnitude;
                float distB = (b.transform.position - player.position).sqrMagnitude;
                return distA.CompareTo(distB);
            });

            if (targetEnemies.Count > 0) {
                for (int i = 0; i < soulVolley.volleyCount; i++) {
                    Enemy targetedEnemy = entities.lookup[targetEnemies[i % targetEnemies.Count].gameObject] as Enemy;
                    int damage = Mathf.RoundToInt(GetBaseDamage() * soulVolley.damageMultiplier);
                    SpawnSoulTrackingProjectile(targetedEnemy, damage, i * 0.06f);
                }
            }
        }
    }

    static void TriggerOverheatBlast(OverheatBlast.InstanceData blast) {
        Vector2 spawnPos = OffsetY(player.position, 0.35f);
        PlayAudioClip(audio.overheatBlastClip, spawnPos);
        
        SpawnEntityOneShot(entityPools.blast, spawnPos, Quaternion.identity); 
        List<Collider2D> cols = Physics.OverlapCircle(player.position, blast.radius, Masks.EnemyMask);
        foreach (Collider2D col in cols) {
            Enemy enemy = entities.lookup[col.gameObject] as Enemy;
            int damage = Mathf.RoundToInt(GetBaseDamage() * blast.damageMulti);
            DamageEnemyAfterDelay(enemy, damage, false, 0.15f);
        }
    }
    
    static void TriggerCannonShockwave(Vector2 pos, CannonShot.InstanceData cannonShot) {
        const float shockwaveDuration = 0.45f;
        Entity shockwave = SpawnEntity(entityPools.shockwave, pos, Quaternion.identity, player.trans);
        shockwave.shockwave.Animate(cannonShot.blastRadius, shockwaveDuration);
        DestroyEntity(shockwave, shockwaveDuration);

        List<Collider2D> cols = Physics.OverlapCircle(pos, cannonShot.blastRadius, Masks.EnemyMask);
        foreach (Collider2D col in cols) {
            if (entities.lookup[col.gameObject] is not Enemy enemy) continue;
            int damage = Mathf.RoundToInt(GetBaseDamage() * cannonShot.blastDamageMulti);
            DamageEnemy(enemy, damage, isCriticalStrike: false); // DamageEnemy applies the enemy damage multiplier

            DemonEyeInstance eye = demonEye.equiped;
            if (eye.heavyImpactAugment.TryGetValue(out var heavyImpact)) {
                enemy.knockBack = new KnockBackAugment.InstanceData {
                    knockBackDist = heavyImpact.knockBackDist,
                    knockBackSpeed = heavyImpact.knockBackSpeed,
                    dir = ((Vector2)enemy.position - pos).normalized,
                };
            }
        }
    }
    
    public struct ItemConsumption {
        public Tween tween;
        public Inventory inventory;
        public int slotIndex;
    }

    static void HavePlayerConsumeItem(Inventory fromInventory, int slotIndex) {
        if (player.isHealingOverTime || player.isConsumingItem) return;
        
        ConsumableItem item = fromInventory.slots[slotIndex].itemInstance.ItemRef as ConsumableItem;
        if (!item) return;
        
        bool itemHeals = item.healingAmount > 0;
        bool itemStopsBleeds = item.bandageAmount > 0;

        if (itemHeals && itemStopsBleeds) {
            if (player.health == FullPlayerHealth() && !player.bleeding) return;
        }
        else if (itemHeals) {
            if (player.health == FullPlayerHealth()) return;
        }
        else if (itemStopsBleeds) {
            if (!player.bleeding) return;
        }
        
        thisFrame.flags |= FrameFlags.TookConsumable;
        
        const float additionalConsumeDelay = 0.15f;
        const float performActionAtAnimationCompletion = 0.9f;
        
        int animationHash = item.animationType switch {
            ConsumableItem.AnimationType.Drink   => PlayerAnimations.drink,
            ConsumableItem.AnimationType.Eat     => PlayerAnimations.eat,
            ConsumableItem.AnimationType.Bandage => PlayerAnimations.bandage,
            _                                    => throw new ArgumentOutOfRangeException(),
        };

        player.animator.Play(animationHash);
        player.animator.Update(0);

        DynamicClip consumeClip = item.animationType switch {
            ConsumableItem.AnimationType.Drink   => audio.drinkClip,
            ConsumableItem.AnimationType.Bandage => audio.bandageClip,
            _                                    => null,
        };
        if (consumeClip) {
            PlayAudioClip(consumeClip, player.position);
        }

        float animationLength = player.animator.CurrentClipLength(); 
        float actionDelay = animationLength * performActionAtAnimationCompletion;
        float postActionDelay = animationLength * (1f - performActionAtAnimationCompletion);

        // So we don't allocate any memory for the closure
        player.consumption.slotIndex = slotIndex;
        player.consumption.inventory = fromInventory;
        
        player.consumption.tween = Tween.Delay(item, actionDelay, static (item) => {
            if (item.healingAmount > 0) {
                float healingDuration = InRaid ? item.healingDuration : 0f; // Instant healing while not in raid
                HealPlayer(ItemHealingAmount(item), healingDuration);
            }
            // Healing bandages can be used while not bleeding, and a bleed can also end on its own during the animation
            if (item.bandageAmount > 0 && player.bleeding) {
                player.bleeding = false;
                thisFrame.flags |= FrameFlags.BleedStopped;
            }
            ReduceItemCountInInventory(player.consumption.inventory, player.consumption.slotIndex);
        });
        
        player.consumption.tween.OnUpdate(runner, static (_, _) => {
            if (playerPanel.previewImage.sprite != player.spriteRenderer.sprite) {
                playerPanel.previewImage.sprite = player.spriteRenderer.sprite;     
            }
        });
        
        player.consumption.tween.Chain(Tween.Delay(postActionDelay, static () => {
            player.animator.Play(PlayerAnimations.idleDown);
            player.animator.Update(0f);
            if (playerPanel.previewImage.sprite != player.spriteRenderer.sprite) {
                playerPanel.previewImage.sprite = player.spriteRenderer.sprite;     
            }
        }))
        .Chain(Tween.Delay(additionalConsumeDelay));
    }
    
    public struct HealingOverTime {
        public Tween tween;
        public int healingGiven;
        public int targetHealing;
        public float healingPerSecond;
    }

    // How much a healing item heals, boosted by the Item Healing stat
    public static int ItemHealingAmount(ConsumableItem item) {
        return Mathf.RoundToInt(item.healingAmount * GetAbsoluteStat(PlayerStat.ItemHealing));
    }

    // How long healing over time takes, shortened by the Healing Speed stat
    public static float HealingDuration(float duration) {
        float durationSkillReduction = (duration * GetAbsoluteStat(PlayerStat.HealingSpeed)) - duration;
        return duration - durationSkillReduction;
    }

    static void HealPlayer(int healing, float duration = 0f) {
        if (duration <= 0f) {
            int healthBefore = player.health;
            player.health = Mathf.Clamp(player.health + healing, 0, FullPlayerHealth());
            int healthRestored = player.health - healthBefore; // Healing past full doesn't count
            thisFrame.data.healing += healthRestored;
            AddRaidSkillXp(ref curRaid.data.skillXp.lifeBlood, healthRestored * config.gameplay.lifeBloodXpPerHealing);
            return;
        }
        
        Assert.IsFalse(player.isHealingOverTime, "Player is already healing over time, only 1 healing over time can be active");
        
        duration = HealingDuration(duration);
        
        player.healing.healingGiven = 0;
        player.healing.targetHealing = healing;
        player.healing.healingPerSecond = healing / duration;
        
        player.healing.tween = Tween.Delay(duration)
        .OnUpdate(runner, static (_, tween) => {
            int fullPlayerHealth = FullPlayerHealth();
            float healingPerSecond = player.healing.healingPerSecond;
            float elapsedTime = tween.elapsedTime;
            
            int curTotalHealing = Mathf.FloorToInt(healingPerSecond * elapsedTime);
            int healthToAdd = Mathf.Clamp(curTotalHealing - player.healing.healingGiven, 0, int.MaxValue);
            HealPlayer(healthToAdd);
            player.healing.healingGiven += healthToAdd;
            
            if (player.health == fullPlayerHealth) {
                tween.Complete();
            }
        })
        .OnComplete(static () => {
            int remainingHealthToGiveFromFloatingPointError = Mathf.Clamp(player.healing.targetHealing - player.healing.healingGiven, 0, int.MaxValue);
            HealPlayer(remainingHealthToGiveFromFloatingPointError);
        });
    }
    
    public enum PlayerDamageType { Normal, Collision }

    public static void DamagePlayer(int damage, PlayerDamageType damageType, Entity sourceEntity, float chanceToBleed = 0f) {
        // Teleporting gives a short window of invulnerability. Enemy collisions use their own overlap check rather than the hurt collider, so this also covers them
        if (Time.time < player.invulnerableUntil) return;

        bool ignoreCollisionDamage = !player.enemyCollisionDamageLimiter.TimeHasPassed(config.gameplay.repeatCollisionDamageDelay);
        if (damageType == PlayerDamageType.Collision && ignoreCollisionDamage) return;
        
        // Thorns makes it so collision damage is ignored and imposed on the enemy
        if (trinkets.equiped is Thorns thorns && trinkets.data.cooldownDuration.HasPassed() && damageType == PlayerDamageType.Collision) {
            Entity damageEntity = sourceEntity switch {
                Projectile proj => proj.sourceEntity,
                _               => sourceEntity,
            };
            if (damageEntity is Enemy enemy) {
                DamageEnemy(enemy, damage, isCriticalStrike: false);
                SpawnTrinketActivationText(thorns.activationPopUpText);
                trinkets.data.cooldownDuration.Reset(thorns.cooldownTime);
            }
            return;
        }

        if (player.isPoisoned) {
            const float poisonHealthPercentage = 0.3f;
            int minHealthForExtraPoisonDamage = Mathf.RoundToInt(FullPlayerHealth() * poisonHealthPercentage);
            if (player.health >= minHealthForExtraPoisonDamage) {
                damage = Mathf.RoundToInt(damage * player.poisonDamageMulti);
            }
        }
        
        PlayPlayerDamageFeedback(damage);

        int healthBefore = player.health;
        player.health = Mathf.Clamp(player.health - damage, 0, int.MaxValue);
        AddRaidSkillXp(ref curRaid.data.skillXp.lifeBlood, (healthBefore - player.health) * config.gameplay.lifeBloodXpPerDamageTaken);
        
        // Bleed checked after the damage is applied so a hit that takes the player under the auto stop threshold can't start a bleed
        bool cannotBleedRightNow = curRaid.map.playerCantBleed || curRaid.state == RaidState.BossFight || PlayerHealthIsAtAutoBleedStop() || player.bleeding;
        if (cannotBleedRightNow) return;
        
        chanceToBleed -= GetAbsoluteStat(PlayerStat.BleedResist); 
        if (RollProbability(chanceToBleed)) {
            player.bleeding = true;
        }
    }

    static void PlayPlayerDamageFeedback(int damage) {
        AddFlashHitEffect(player);
        SpawnPlayerDamageNumber(damage);

        float damageImpactScale = Mathf.Clamp01(damage / 30f);
        float damageShakeFreq = Mathf.Lerp(5f, 12f, damageImpactScale);
        float damageShakeMag = Mathf.Lerp(0.05f, 0.15f, damageImpactScale);
        ShakeCamera(damageShakeFreq, damageShakeMag, 0.6f);
        AnimateDamageVignette(Mathf.Lerp(0.5f, 1f, damageImpactScale));
    }

    static void PoisonPlayer(float damageMulti, float duration) {
        if (Time.time < player.invulnerableUntil) return;

        if (!player.isPoisoned) {
            player.isPoisoned = true;
            AddPoisonedEffect(player);
        }
        player.poisonDamageMulti = damageMulti;
        player.poisonEndTime = Time.time + duration;
    }

    static bool PlayerHealthIsAtAutoBleedStop() {
        return player.health <= AutoBleedStopHealth();
    }

    static int AutoBleedStopHealth() {
        const float percentageOfHealthBleedingStops = 0.10f;
        return Mathf.CeilToInt(FullPlayerHealth() * percentageOfHealthBleedingStops);
    }

    static int GetPlayerStatLevel(PlayerStat stat) {
        return stat switch {
            PlayerStat.FireratePercentage      => player.state.hasteSkillLevel,
            PlayerStat.MovementSpeedPercentage => player.state.hasteSkillLevel,
            PlayerStat.LootingSpeed            => player.state.hasteSkillLevel,
        
            PlayerStat.CritChance      => player.state.intellectSkillLevel,
            PlayerStat.CritMulti       => player.state.intellectSkillLevel,
            PlayerStat.ProjectileCount => player.state.intellectSkillLevel,
            
            PlayerStat.Health            => player.state.lifeBloodSkillLevel,
            PlayerStat.ItemHealing       => player.state.lifeBloodSkillLevel,
            PlayerStat.HealingSpeed      => player.state.lifeBloodSkillLevel,
            
            PlayerStat.BleedResist   => player.state.strengthSkillLevel,
            PlayerStat.DamageMulti   => player.state.strengthSkillLevel,
            PlayerStat.CarryCapacity => player.state.strengthSkillLevel,

            _ => 0,
        };
    }

    static void AddRaidSkillXp(ref RaidSkillXp skillXp, float xp) {
        if (!InRaid) return;
        skillXp.earned += xp;
    }

    // Raid xp only counts when the player makes it out
    static void ApplyRaidSkillXp() {
        PlayerState state = player.state;
        ref SkillXpData skillXp = ref curRaid.data.skillXp;
        int prevFullPlayerHealth = FullPlayerHealth();

        ApplySkillXp(ref skillXp.haste, skillUpgradePaths.haste, ref state.hasteSkillLevel, ref state.hasteSkillXp);
        ApplySkillXp(ref skillXp.intellect, skillUpgradePaths.intellect, ref state.intellectSkillLevel, ref state.intellectSkillXp);
        ApplySkillXp(ref skillXp.lifeBlood, skillUpgradePaths.lifeBlood, ref state.lifeBloodSkillLevel, ref state.lifeBloodSkillXp);
        ApplySkillXp(ref skillXp.strength, skillUpgradePaths.strength, ref state.strengthSkillLevel, ref state.strengthSkillXp);

        player.health += FullPlayerHealth() - prevFullPlayerHealth;
    }

    static void ApplySkillXp(ref RaidSkillXp raidXp, SkillUpgradePath path, ref int level, ref int xp) {
        raidXp.startLevel = level;
        raidXp.startXp = xp;

        xp += Mathf.RoundToInt(raidXp.earned);
        while (path.xpNeededPerLevel.IndexInRange(level) && xp >= path.xpNeededPerLevel[level]) {
            xp -= path.xpNeededPerLevel[level];
            level++;
        }
        if (level >= path.MaxLevel) {
            xp = 0;
        }

        raidXp.endLevel = level;
        raidXp.endXp = xp;
        if (level > raidXp.startLevel) {
            thisFrame.flags |= FrameFlags.SkillUpgraded;
        }
    }

    static float GetAbsoluteStat(PlayerStat stat) {
        float absoluteStat = GetPlayerStat(stat) + GetEquipmentStatAdjustment(stat);
        return Mathf.Max(absoluteStat, GetMinimumStat(stat));
    }

    static float GetMinimumStat(PlayerStat stat) {
        return stat switch {
            PlayerStat.CritChance         => config.gameplay.minCritChance,
            PlayerStat.CritMulti          => config.gameplay.minCritMulti,
            PlayerStat.DamageMulti        => config.gameplay.minDamageMulti,
            PlayerStat.FireratePercentage => config.gameplay.minFireratePercentage,
            PlayerStat.ProjectileCount    => config.gameplay.minProjectileCount,
            PlayerStat.RangePercentage    => config.gameplay.minRangePercentage,
            _                             => float.MinValue,
        };
    }

    static float GetPlayerStat(PlayerStat stat) {
        float startingValue = stat switch {
            PlayerStat.CarryCapacity           => config.gameplay.defaultStartingEncumberingWeight,
            PlayerStat.CritChance              => config.gameplay.defaultCritChance,
            PlayerStat.CritMulti               => config.gameplay.defaultCritMulti,
            PlayerStat.DamageMulti             => 1f,
            PlayerStat.FireratePercentage      => 1f,
            PlayerStat.Health                  => 100f,
            PlayerStat.LootingSpeed            => 1f,
            PlayerStat.MovementSpeedPercentage => 1f,
            PlayerStat.ProjectileCount         => 1f,
            PlayerStat.RangePercentage         => 1f,
            PlayerStat.HealingSpeed            => 1f,
            PlayerStat.ItemHealing             => 1f,
            _                                  => 0f, 
        };
        return startingValue + GetPlayerStatAdjustment(stat);
    }

    static float GetPlayerStatAdjustment(PlayerStat stat) {
        return stat switch {
            PlayerStat.CarryCapacity           => GetPlayerStatLevel(PlayerStat.CarryCapacity) * config.gameplay.carryCapacityIncPerLevel,
            PlayerStat.CritChance              => GetPlayerStatLevel(PlayerStat.CritChance) * config.gameplay.critChanceIncPerLevel,
            PlayerStat.CritMulti               => GetPlayerStatLevel(PlayerStat.CritMulti) * config.gameplay.critMultiplierIncPerLevel,
            PlayerStat.DamageMulti             => GetPlayerStatLevel(PlayerStat.DamageMulti) * config.gameplay.damageMultiplierIncPerLevel,
            PlayerStat.FireratePercentage      => GetPlayerStatLevel(PlayerStat.FireratePercentage) * config.gameplay.firerateIncPerLevel,
            PlayerStat.Health                  => GetPlayerStatLevel(PlayerStat.Health) * config.gameplay.healthIncPerLevel,
            PlayerStat.HealingSpeed            => GetPlayerStatLevel(PlayerStat.HealingSpeed) * config.gameplay.healingSpeedIncPerLevel,
            PlayerStat.ItemHealing             => GetPlayerStatLevel(PlayerStat.ItemHealing) * config.gameplay.itemHealingIncPerLevel,
            PlayerStat.LootingSpeed            => GetPlayerStatLevel(PlayerStat.LootingSpeed) * config.gameplay.lootingSpeedIncPerLevel,
            PlayerStat.MovementSpeedPercentage => GetPlayerStatLevel(PlayerStat.MovementSpeedPercentage) * config.gameplay.movementSpeedIncPerLevel,
            PlayerStat.ProjectileCount         => GetPlayerStatLevel(PlayerStat.ProjectileCount) * config.gameplay.projectileCountIncPerLevel,
            _                                   => 0f,
        };
    }

    // Note: Dont use EyeUpgrade.modifiesStats as a filter in this method because upgrades like cannonshot modify the damage multi but override
    // the virtual GetDamageMultiplier method because it applies its own taper values to the damage multi, which is not yet supported on the base item
    static float GetEquipmentStatAdjustment(PlayerStat stat) {
        float statSum = 0f;
        foreach (EquipedUpgradeInstance mod in demonEye.equiped.upgradeInstances) {
            EyeUpgrade eyeUpgrade = mod.EyeUpgrade;
            int stackCount = mod.stackCount;
            switch (stat) {
                case PlayerStat.CritChance:
                    statSum += eyeUpgrade.GetCritChance(stackCount); 
                    break;
                case PlayerStat.CritMulti:
                    statSum += eyeUpgrade.GetCritMultiplier(stackCount); 
                    break;
                case PlayerStat.DamageMulti:
                    statSum += eyeUpgrade.GetDamageMultiplier(stackCount); 
                    break;
                case PlayerStat.FireratePercentage:
                    statSum += eyeUpgrade.GetFireratePercentage(stackCount); 
                    break;
                case PlayerStat.ProjectileCount:
                    statSum += eyeUpgrade.GetProjectileCount(stackCount); 
                    break;
                case PlayerStat.RangePercentage:
                    statSum += eyeUpgrade.GetRangePercentage(stackCount);
                    break;
            }
        }
        return statSum;
    }

    static int FullPlayerHealth() => 100 + (int)GetPlayerStatAdjustment(PlayerStat.Health);
    static float CurPlayerHealthPercentage() => player.health / (float)FullPlayerHealth();
    static float HealingToHealthPercentage() => (player.health + (player.healing.targetHealing - player.healing.healingGiven)) / (float)FullPlayerHealth();

    static float GetPlayerSpeed() {
        float playerSpeed = config.gameplay.baseSpeed * GetAbsoluteStat(PlayerStat.MovementSpeedPercentage);
        
        float speedReductionFromWeight = Mathf.Lerp(0f, config.gameplay.maxEncumberedSpeedReduction, GetOverweightCompletion());
        speedReductionFromWeight = Mathf.Clamp(speedReductionFromWeight, 0f, config.gameplay.maxEncumberedSpeedReduction);

        playerSpeed -= speedReductionFromWeight;
        
        if (trinkets.equiped is SpeedBoostTrinket speedBoost) {
            if (trinkets.data.activeDuration.IsAlive()) {
                playerSpeed += playerSpeed * speedBoost.percentSpeedIncrease;
            }
        }
        
        return playerSpeed;
    }

    static float GetFirerateDelay() {
        if (demonEye.equiped == demonEye.empty) {
            return config.gameplay.attackDelay;
        }

        float firerate = GetAbsoluteStat(PlayerStat.FireratePercentage);
        if (demonEye.equiped.overdriveAugment.HasValue) {
            var overdrive = demonEye.equiped.overdriveAugment.GetValue();
            firerate *= 1f + Mathf.Min(overdrive.curConsecutiveHitCount, overdrive.maxShots) * overdrive.firerateIncreasePerShot;
        }
        float attackDelay = config.gameplay.attackDelay / firerate;
        return Mathf.Max(attackDelay, config.gameplay.cappedMinAttackDelay);
    }

    static float GetProjectileRangeInSeconds() {
        return config.gameplay.rangeInSeconds * GetAbsoluteStat(PlayerStat.RangePercentage);
    }

    static float GetProjectileRangeDistance() {
        return config.gameplay.projectileSpeed * GetProjectileRangeInSeconds();
    }

    static void GetEncumberingWeightRange(out int startingWeight, out int endingWeight) {
        startingWeight = (int)GetPlayerStat(PlayerStat.CarryCapacity);
        int encumberingIncreaseFromStrength = (int)GetPlayerStatAdjustment(PlayerStat.CarryCapacity);
        endingWeight = config.gameplay.maxEncumberedWeight + encumberingIncreaseFromStrength;
    }

    static float GetOverweightCompletion() {
        GetEncumberingWeightRange(out int startingEncumberingWeight, out int endingEncumberingWeight);
        int inventoryWeight = GetInventoryWeight(inventories.player);
        int curOverweightAmount = Mathf.Clamp(inventoryWeight - startingEncumberingWeight, 0, int.MaxValue);
        float maxOverweightAmount = (float)endingEncumberingWeight - startingEncumberingWeight;
        float overweightComp = curOverweightAmount / maxOverweightAmount;
        return Mathf.Clamp01(overweightComp);
    }
    
    public static Vector2 PredictedPlayerPosition(float leadTimeInSeconds) {
        Vector2 targetPos = player.hurtCollider.bounds.center;
        Vector2 velocity = player.predictedVelocity * leadTimeInSeconds;
        return targetPos + velocity;
    }
    
    public static bool TryGetPlayerInterceptPoint(Vector2 shooterPos, float projectileSpeed, out Vector2 aimPoint, float leadFactor = 1f) {
        Vector2 targetPos = player.hurtCollider.bounds.center;
        Vector2 velocity = player.predictedVelocity * leadFactor;
        Vector2 delta = targetPos - shooterPos;

        float a = Vector2.Dot(velocity, velocity) - projectileSpeed * projectileSpeed;
        float b = 2f * Vector2.Dot(delta, velocity);
        float c = Vector2.Dot(delta, delta);

        float time;
        if (Mathf.Abs(a) < 0.0001f) {
            time = -c / b; // Player and projectile have the same speed, so the equation is linear
        }
        else {
            float disc = b * b - 4f * a * c;
            if (disc < 0f) {
                aimPoint = targetPos; 
                return false;
            }
            float sqrt = Mathf.Sqrt(disc);
            float t1 = (-b - sqrt) / (2f * a);
            float t2 = (-b + sqrt) / (2f * a);
            time = Mathf.Min(t1, t2) > 0f ? Mathf.Min(t1, t2) : Mathf.Max(t1, t2);
        }

        if (time <= 0f) {
            aimPoint = targetPos; 
            return false;
        }
        
        aimPoint = targetPos + velocity * time; // This is a simple fallback
        return true;
    }
    
}
