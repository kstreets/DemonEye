using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Assertions;

public static partial class Game {

    public class Hazard : Entity {
        public int damage;
        public LayerMask layerMask;
        public float tickInterval;
        public float nextTickTime;
        public float endTime;
    }

    static void OnSpawnHazard(Hazard hazard) {
        hazard.damage = default;
        hazard.layerMask = default;
        hazard.tickInterval = default;
        hazard.nextTickTime = default;
        hazard.endTime = default;
        hazard.spriteRenderer.color = Color.white; // Undo the despawn fade
    }

    static Hazard SpawnHazard(EntityPool<Hazard> pool, Vector2 spawnPos, int damage, LayerMask layerMask, float duration, float tickInterval, float spawnDelay = 0f) {
        Hazard hazard = SpawnEntity(pool, spawnPos, Quaternion.identity);
        Assert.IsNotNull(hazard.damageShape, "Hazards need a DamageShape to know what they're damaging");

        hazard.damage = damage;
        hazard.layerMask = layerMask;
        hazard.tickInterval = tickInterval;
        hazard.nextTickTime = Time.time + spawnDelay;
        hazard.endTime = Time.time + duration + spawnDelay;
        // Listed before it lands so clearing hazards also catches ones still on the way
        entities.hazards.Add(hazard);
        
        if (spawnDelay > 0f) {
            hazard.gameObject.SetActive(false);
            Delay(hazard, spawnDelay, FinalizeHazardSpawn);
        }
        else {
            FinalizeHazardSpawn(hazard);
        }

        return hazard;
    }

    static void FinalizeHazardSpawn(Hazard hazard) {
        hazard.gameObject.SetActive(true);
    }

    static void UpdateHazards() {
        List<Hazard> hazards = entities.hazards;

        for (int i = hazards.Count - 1; i >= 0; i--) {
            Hazard hazard = hazards[i];
            if (!hazard.gameObject.activeSelf) continue;

            if (Time.time >= hazard.endTime) {
                DestroyHazard(hazard);
                hazards.RemoveAt(i);
                continue;
            }

            if (Time.time >= hazard.nextTickTime) {
                hazard.nextTickTime += hazard.tickInterval;
                DamageEntitiesInShape(hazard, hazard.damageShape, hazard.damage, hazard.layerMask);
            }
        }
    }

    static void DestroyAllHazards() {
        List<Hazard> hazards = entities.hazards;
        for (int i = hazards.Count - 1; i >= 0; i--) {
            DestroyHazard(hazards[i]);
            hazards.RemoveAt(i);
        }
    }

    static void DestroyHazard(Hazard hazard) {
        Tween.StopAll(onTarget: hazard); // Cancels the landing of one that hasn't landed yet
        if (!hazard.gameObject.activeSelf) {
            DestroyEntity(hazard);
            return;
        }
        
        const float despawnTime = 0.25f;
        Tween.Alpha(hazard.spriteRenderer, 0f, despawnTime);
        DestroyEntity(hazard, despawnTime);
    }

}
