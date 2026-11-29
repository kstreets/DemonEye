using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;
using Random = UnityEngine.Random;

public static partial class Game {
    
    public struct DamagingData {
        public int consecutiveCriticalHits;
        public float lastDoubleCritActivationTime;
    }

    static void DamageEnemyAfterDelay(Enemy enemy, int damage, bool isCriticalStrike, float delay) {
        enemy.delayedDamage = damage;
        enemy.delayedDamageIsCrit = isCriticalStrike;
        Delay(enemy, delay, static enemy => {
            DamageEnemy(enemy, enemy.delayedDamage, enemy.delayedDamageIsCrit);
        });
    }
    
    public struct DamageBloodParams {
        public Vector2 position;
        public Vector2 velocity;
    }

    static void DamageEnemy(Enemy enemy, int damage, bool isCriticalStrike, bool useEnemyDamageMultiplier = true, DamageBloodParams? damageBlood = default) {
        if (useEnemyDamageMultiplier) {
            damage = Mathf.RoundToInt(damage * GetDamageMultiplierOnEnemy(enemy));
        }
        int damageDealt = Mathf.Clamp(damage, 0, Mathf.Max(enemy.health, 0)); // Overkill doesn't count
        enemy.health -= damage;
        AddRaidSkillXp(ref curRaid.data.skillXp.strength, damageDealt * config.gameplay.strengthXpPerDamageDealt);
        if (isCriticalStrike && damageDealt > 0) {
            AddRaidSkillXp(ref curRaid.data.skillXp.intellect, config.gameplay.intellectXpPerCrit);
        }
        HitStopEnemy(enemy);
        AddFlashHitEffect(enemy);
        SpawnDamageNumber(EnemyDamageNumberSpawnPos(enemy), damage, isCriticalStrike ? DamageColor.Crit : DamageColor.Normal);
        Tween.PunchScale(enemy.trans, Vector3.one * 0.15f, 0.1f, 15f);
        
        Vector2 bloodPos = damageBlood?.position ?? enemy.Center;
        Quaternion bloodRot = damageBlood.HasValue ? LookRotation(-damageBlood.Value.velocity, entityForward: Vector2.up) : Quaternion.identity;
        SpawnEntityOneShot(entityPools.bloodSplatter, bloodPos, bloodRot);
        
        Vector2 bloodGroundPos = new(bloodPos.x, enemy.position.y - 0.01f); 
        Vector2 randomGroundBloodDir = damageBlood.HasValue ? RandomizeVectorAngle(-damageBlood.Value.velocity.normalized, 15f) : Vector2.zero;
        bloodGroundPos += randomGroundBloodDir * Random.Range(0f, 0.15f);
        StampBlood(bloodGroundPos, BloodSize.Small, delay: 0.08f);
    }

    static void DealShapeDamage(Entity damageShapeEntity, int damage, LayerMask mask, Action<Vector2> onDamageFrame = null, Action<Entity> onHit = null) {
        DealShapeDamage(damageShapeEntity, damageShapeEntity.damageShape, damage, mask, mirrored: false, chanceToBleed: 0f, onDamageFrame: onDamageFrame, onHit: onHit);
    }

    static void DealShapeDamage(Entity sourceEntity, DamageShape damageShape, int damage, LayerMask mask, bool mirrored, float chanceToBleed, 
        Action<Vector2> onDamageFrame, Action<Entity> onHit) 
    {
        Assert.IsNotNull(damageShape, "Cannot deal shape damage because there is no DamageShape");

        // The pending damage data lives on the entity, so a new attack replaces any that hasn't landed yet
        sourceEntity.delayedShapeDamageTween.Stop();

        sourceEntity.delayedDamage = damage;
        sourceEntity.delayedDamageLayerMask = mask;
        sourceEntity.delayedDamageShape = damageShape;
        sourceEntity.delayedDamageMirrored = mirrored;
        sourceEntity.delayedDamageBleedChance = chanceToBleed;
        sourceEntity.delayedDamageCallback = onDamageFrame;
        sourceEntity.delayedDamageHitCallback = onHit;

        // Applies any Play from this frame so the delay is measured on the clip that's about to play
        if (sourceEntity.animator && sourceEntity.animator.isActiveAndEnabled) {
            sourceEntity.animator.Update(0f);
        }

        sourceEntity.delayedShapeDamageTween = Delay(sourceEntity, DamageFrameDelay(sourceEntity.animator, damageShape.damageFrame), static (entity) => {
            DamageShape damageShape = entity.delayedDamageShape;
            int damage = entity.delayedDamage;
            LayerMask mask = entity.delayedDamageLayerMask;
            bool mirrored = entity.delayedDamageMirrored;
            float chanceToBleed = entity.delayedDamageBleedChance;
            Action<Vector2> onDamageFrame = entity.delayedDamageCallback;
            Action<Entity> onHit = entity.delayedDamageHitCallback;

            entity.delayedDamage = 0;
            entity.delayedDamageLayerMask = 0;
            entity.delayedDamageShape = null;
            entity.delayedDamageMirrored = false;
            entity.delayedDamageBleedChance = 0f;
            entity.delayedDamageCallback = null;
            entity.delayedDamageHitCallback = null;

            // Its possible an enemy died while waiting to apply the damage
            if (entity is Enemy && entity.health <= 0) return;

            onDamageFrame?.Invoke(damageShape.GetCenter(mirrored));
            DamageEntitiesInShape(entity, damageShape, damage, mask, mirrored, chanceToBleed, onHit);
        });
    }

    static float DamageFrameDelay(Animator animator, int frame) {
        if (frame <= 0 || !animator) {
            return 0f;
        }
        
        using var _ = ListPool<AnimatorClipInfo>.Get(out List<AnimatorClipInfo> clipInfos);
        animator.GetCurrentAnimatorClipInfo(0, clipInfos);
        
        // Pooled entities are rebound while inactive so the animator may not have evaluated its first state yet
        if (clipInfos.Count == 0) {
            animator.Update(0f);
            animator.GetCurrentAnimatorClipInfo(0, clipInfos);
        }
        
        Assert.IsTrue(clipInfos.Count > 0, "Cannot wait for a damage frame because the animator has no clip playing");
        if (clipInfos.Count == 0) return 0f;
        
        // A hit stopped animator has speed 0, which would make the delay infinite
        float speed = animator.speed > 0f ? animator.speed : 1f;
        return frame / (clipInfos[0].clip.frameRate * speed);
    }

    static void DamageEntitiesInShape(Entity sourceEntity, DamageShape damageShape, int damage, LayerMask mask, 
        bool mirrored = false, float chanceToBleed = 0f, Action<Entity> onHit = null) 
    {
        List<Collider2D> cols = damageShape.Overlap(mask, mirrored);

        bool damagedPlayer = false;
        foreach (Collider2D col in cols) {
            int colliderLayerMask = 1 << col.gameObject.layer;

            if ((Masks.PlayerMeleeHurtMask & colliderLayerMask) != 0) {
                if (damagedPlayer) continue;
                DamagePlayer(damage, PlayerDamageType.Normal, sourceEntity, chanceToBleed);
                onHit?.Invoke(player);
                damagedPlayer = true;
                continue;
            }

            if (!entities.lookup.TryGetValue(col.gameObject, out Entity hitEntity)) continue;

            if (hitEntity is Enemy enemy) {
                DamageEnemy(enemy, damage, isCriticalStrike: false);
                onHit?.Invoke(hitEntity);
            }
            else if ((Masks.MineableMask & colliderLayerMask) != 0) {
                HandleDamageRock(hitEntity);
                onHit?.Invoke(hitEntity);
            }
        }
    }

    static void HandleDamage(Projectile projectile, Entity entity) {
        if (entity == null) return;
        if (entity.gameObject.CompareTag(Tags.Enemy)) {
            HandleDamageEnemy(projectile, entity);
        }
        else {
            HandleDamageRock(entity, projectile.damageMultiplier ?? 1f);
            thisFrame.flags |= GameData.FrameFlags.ShotRock;
        }
    }

    static void HandleDamageEnemy(Projectile projectile, Entity entity) {
        var entityLookup = entities.lookup;
        if (entityLookup[entity.gameObject] is not Enemy enemy) return;
        
        DamageBloodParams damageBloodParams = new() {
            position = projectile.position,
            velocity = projectile.velocity,
        };
        
        /*
        ============== Simple projectile land ===================
        Any projectile with flat damage is deemed to be a simple projectile
        and will return out of the method before anything a default projectile can trigger
        */
        
        if (projectile.flatDamage.HasValue) {
            DamageEnemy(enemy, projectile.flatDamage.Value, isCriticalStrike: false, damageBlood: damageBloodParams);
            DemonEyeInstance shardEye = projectile.eyeInstanceSpawnedFrom;
            bool isBoneShard = projectile.typeFlags.HasFlag(ProjectileTypeFlags.BoneShard);
            if (isBoneShard && shardEye.serratedShardsAugment.TryGetValue(out var serratedShards) && RollProbability(serratedShards.probability)) {
                shardEye.GetUpgradeInstance<BleedEyeUpgrade>().ApplyToEnemy(enemy);
            }
            return;
        }
        
        /*
        ============== Default projectile land ===================
        */
        
        bool isCriticalStrike = RollProbability(GetCriticalStrikeProbability(projectile, enemy));
        ref int consecutiveCriticalHits = ref curRaid.data.damaging.consecutiveCriticalHits;
        if (isCriticalStrike) {
            consecutiveCriticalHits++;
        }
        else {
            consecutiveCriticalHits = 0;
        }

        int damage = GetProjectileDamage(projectile, enemy, isCriticalStrike);
        DamageEnemy(enemy, damage, isCriticalStrike, damageBlood: damageBloodParams, useEnemyDamageMultiplier: false); // GetProjectileDamage already includes enemy multiplier

        DemonEyeInstance eyeInstance = projectile.eyeInstanceSpawnedFrom;
        foreach (EquipedUpgradeInstance modInstance in eyeInstance.upgradeInstances) {
            modInstance.ApplyToEnemy(enemy);
        }
        foreach (EquipedAugmentInstance augmentInstance in eyeInstance.augmentInstances) {
            augmentInstance.ApplyToEnemy(enemy);
        }

        if (isCriticalStrike && enemy.bleed.HasValue && eyeInstance.criticalHemorrhageAugment.TryGetValue(out var criticalHemorrhage) && RollProbability(criticalHemorrhage.probability)) {
            ref var bleed = ref enemy.bleed.GetValue();
            bleed.stacks = bleed.maxStacks;
        }

        if (eyeInstance.explosion.TryGetValue(out var explosion)) {
            bool explodes = RollProbability(explosion.probability);
            float explosionDamageMulti = 1f;
            if (isCriticalStrike && eyeInstance.volatileCritsAugment.TryGetValue(out var volatileCrits)) {
                explodes = true;
                explosionDamageMulti = volatileCrits.damageMulti;
            }
            if (explodes) {
                Explode(eyeInstance, GetExplosionPosition(projectile, enemy), explosionDamageMulti);
            }
        }
        
        if (demonEye.equiped.poison.TryGetValue(out var poison) && RollProbability(poison.probability)) {
            Vector2 poisonGasCloudPos = GetExplosionPosition(projectile, enemy);
            List<Collider2D> cols = Physics.OverlapCircle(poisonGasCloudPos, poison.radius, Masks.EnemyMask);
            foreach (Collider2D col in cols) {
                if (entityLookup[col.gameObject] is Enemy poisonEnemy) {
                    PoisonEnemy(poisonEnemy, poison, eyeInstance);
                }
            }
        }

        if (demonEye.equiped.boneShatter.TryGetValue(out var boneShatter)) {
            float boneShatterProb = boneShatter.probability;
            if (demonEye.equiped.brittleBonesAugment.TryGetValue(out var brittleBones) && enemy.poison.HasValue) {
                boneShatterProb += brittleBones.probability;
            }

            if (RollProbability(boneShatterProb)) {
                ShatterBones(enemy, projectile.velocity, boneShatter);
            }
        }
    }

    static void PoisonEnemy(Enemy enemy, PoisonEyeUpgrade.InstanceData poison, DemonEyeInstance eye) {
        enemy.poison = poison;
        AddPoisonedEffect(enemy);
        if (eye.paralyticAugment.TryGetValue(out var paralytic) && RollProbability(paralytic.probability)) {
            eye.GetUpgradeInstance<SlowEyeUpgrade>().ApplyToEnemy(enemy);
        }
    }

    // Shards fly off in roughly the direction of the hit
    static void ShatterBones(Enemy enemy, Vector2 hitVelocity, BoneShatterEyeUpgrade.InstanceData boneShatter) {
        PlayAudioClip(audio.boneShatterClip, enemy.position);
        for (int i = 0; i < boneShatter.shardsCount; i++) {
            float randomDelay = Random.Range(0f, 0.06f);
            float randomSpeedScaler = Random.Range(0.4f, 0.6f);
            Vector2 boneShatterVelocity = RandomizeVectorAngle(hitVelocity * randomSpeedScaler, 65f);
            int boneDamage = Mathf.RoundToInt(GetBaseDamage() * boneShatter.perShardDamageMulti);
            Projectile boneShatterProj = SpawnProjectile(
                entityPools.boneShatterProjectile, enemy.position, boneShatterVelocity, boneShatter.lifeTime, player,
                rotation: RandomRotation(), spawnDelay: randomDelay, flatDamage: boneDamage,
                typeFlags: ProjectileTypeFlags.BoneShard
            );
            ProjectileMarkEntityToIgnore(boneShatterProj, enemy);
        }
    }

    static void Explode(DemonEyeInstance eye, Vector2 position, float damageMulti = 1f) {
        ExplosionEyeUpgrade.InstanceData explosion = eye.explosion.Value;
        SpawnEntityOneShot(entityPools.explosion, position, Quaternion.identity);
        PlayAudioClip(audio.explosionClip, position);

        int explosionDamage = Mathf.RoundToInt(GetBaseDamage() * explosion.damageMulti * damageMulti);
        List<Collider2D> cols = Physics.OverlapCircle(position, explosion.radius, Masks.EnemyMask);
        foreach (Collider2D col in cols) {
            if (entities.lookup[col.gameObject] is not Enemy explosionEnemy) continue;
            explosionEnemy.explosionHitTime = Time.time;
            DamageEnemyAfterDelay(explosionEnemy, explosionDamage, false, 0.1f);

            if (eye.toxicBlastAugment.TryGetValue(out var toxicBlast) && eye.poison.TryGetValue(out var poison) && RollProbability(toxicBlast.probability)) {
                PoisonEnemy(explosionEnemy, poison, eye);
            }
            if (eye.concussiveBlastAugment.TryGetValue(out var concussiveBlast) && RollProbability(concussiveBlast.probability)) {
                eye.GetUpgradeInstance<SlowEyeUpgrade>().ApplyToEnemy(explosionEnemy);
            }
        }
    }

    static void HandleDamageRock(Entity entity, float damageMulti = 1f) {
        int damage = Mathf.RoundToInt(config.gameplay.damage * damageMulti);
        entity.health -= damage;

        PlayAudioClip(audio.stoneHitClip, entity.position);
        
        if (entity.health > 0) {
            AddFlashHitEffect(entity);
            AddShakeEffect(entity, 8f, 0.038f, 0.35f, curves.shake);
            Tween.PunchScale(entity.trans, Vector3.one * 0.12f, 0.1f, 15f);
            ShakeCamera(5f, 0.015f, 0.3f, entity.position, 0.1f, 0.8f, CameraShake.Falloff.Sine);
            return;
        }
                
        if (entity.gridObstacleRadius > 0) {
            curRaid.mapInstance.grid.ClearObstacle(entity.gridObstaclePos, entity.gridObstacleRadius);
        }

        entity.particleBatch.Play();
        SpawnEntityOneShot<Entity>(prefabs.rockSmokePrefab, entity.position, Quaternion.identity);
        PlayAudioClip(audio.stoneBreakClip, entity.position);
        ShakeCamera(5f, 0.04f, 0.3f, entity.position, 0.1f, 0.8f, CameraShake.Falloff.Sine);
        DestroyEntity(entity);
            
        int dropCount = entity.gameObject.CompareTag(Tags.SmallRock) ? 1 : 2;
        if (trinkets.equiped is RockLootTrinket rockLoot) {
            if (RollProbability(rockLoot.chanceForSecondDrop)) {
                dropCount++;
            }    
        }
            
        for (int i = 0; i < dropCount; i++) {
            Item dropItem = GetItemFromDropPool(dropPools.rockStones);
            Entity rockDropEntity = SpawnItemAsEntity(dropItem, 1, entity.position, Quaternion.identity);

            Vector3 endPos = entity.position + RotationVector(Random.Range(0f, 360f), 0.18f, 0.25f);
            AddBounceEffect(rockDropEntity, endPos, 0.8f);
        }
    }

    static float GetCriticalStrikeProbability(Projectile proj, Enemy enemy) {
        if (proj.flatCritChance.TryGetValue(out float flatCrit)) {
            return flatCrit;
        }
        
        float criticalStrikeProb = GetAbsoluteStat(PlayerStat.CritChance);
        if (demonEye.equiped.bleedCritAugment.HasValue && enemy.bleed.HasValue) {
            criticalStrikeProb += demonEye.equiped.bleedCritAugment.Value.probability;
        }
        return criticalStrikeProb;
    }

    static int GetProjectileDamage(Projectile proj, Enemy enemy, bool isCriticalHit) {
        float damageMultiplier = GetDamageMultiplierOnEnemy(enemy);
        
        // Phase 1 - Multiplications to damage multiplier (Anything with a description of '1.5x Damage' or '0.65x Damage')
        {
            damageMultiplier *= proj.damageMultiplier ?? 1f;
            
            if (isCriticalHit) {
                damageMultiplier *= GetAbsoluteStat(PlayerStat.CritMulti);
            }
            
            ref int consecutiveCriticalHits = ref curRaid.data.damaging.consecutiveCriticalHits;
            ref float lastDoubleCritActivationTime = ref curRaid.data.damaging.lastDoubleCritActivationTime;
            
            if (demonEye.equiped.doubleCritAugment.TryGetValue(out var doubleCrit)) {
                if (consecutiveCriticalHits > 0 && consecutiveCriticalHits % 2 == 0) {
                    lastDoubleCritActivationTime = Time.time;
                }
                if (Time.time - lastDoubleCritActivationTime <= doubleCrit.multiplierDuration) {
                    damageMultiplier *= doubleCrit.damageMulti;
                }
            }
        }
        
        // Phase 2 - Additions to damage multiplier (Anything with a description of '+1.2x Damage' or '+0.25x Damage')
        {
            if (demonEye.equiped.executionerAugment.TryGetValue(out var executioner) && enemy.health / (float)enemy.data.health < executioner.healthThreshold) {
                damageMultiplier += executioner.damageMultiIncrease;
            }

            if (demonEye.equiped.distanceDamage.TryGetValue(out var distDamage)) {
                float convertedUnits = proj.distTraveled / config.gameplay.distancePerUnit;
                int increasedDamageMultiFromDist = Mathf.FloorToInt(convertedUnits * distDamage.damageMultiIncreasePerUnitTraveled);
                damageMultiplier += increasedDamageMultiFromDist;
            }
            
            if (demonEye.equiped.penetrationDamageAugment.TryGetValue(out var penetrationDamage)) {
                int penetrationCountBeforeDamagingThisEnemy = proj.ignoreEntities == null ? 0 : proj.ignoreEntities.Count;
                if (penetrationCountBeforeDamagingThisEnemy > 0) {
                    damageMultiplier += penetrationCountBeforeDamagingThisEnemy * penetrationDamage.damageMultiplierPerPenetration;
                }
            }

            if (demonEye.equiped.reflectingDamageAugment.TryGetValue(out var reflectingDamage)) {
                damageMultiplier += proj.reflectCount * reflectingDamage.damageMultiplierPerReflection;
            }
        }

        return Mathf.RoundToInt(GetBaseDamage() * damageMultiplier);
    }

    static int GetBaseDamage() {
        int damage = Mathf.RoundToInt(config.gameplay.damage * GetAbsoluteStat(PlayerStat.DamageMulti));
        int damageRange = Mathf.RoundToInt(damage * 0.05f);
        damage += Random.Range(-damageRange, damageRange);
        return Mathf.Clamp(damage, 1, int.MaxValue);
    }

    static float GetDamageMultiplierOnEnemy(Enemy enemy) {
        float damageMultiplier = 1f;
        
        if (enemy.poison.HasValue) {
            var poison = enemy.poison.GetValue();
            if (enemy.health >= enemy.data.health * poison.minHealthPercentForMulti) {
                damageMultiplier *= poison.damageMulti;
            }
        }

        return damageMultiplier;
    }

    static Vector2 GetExplosionPosition(Projectile projectile, Enemy enemy) {
        return projectile.position + (enemy.position - projectile.position) / 2f;
    }
    
}
