using System;
using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;
using UnityEngine.UI;
using EffectsIndicies = Game.Entity.EffectsIndicies;
using Random = UnityEngine.Random;
using static UnityEngine.Object;

public static partial class Game {
    
    public interface IEntityPooler { 
        public void ReleaseEntity(Entity entity);
    }

    public class EntityPool<T> : IEntityPooler where T : Entity {
        public Action<T> onSpawnCallback;
        public GameObject prefab;
        public readonly List<T> standbyList = new();

        public void ReleaseEntity(Entity entity) {
            Assert.IsFalse(standbyList.Contains((T)entity), "Already released this entity!");
            entity.gameObject.SetActive(false);
            standbyList.Add((T)entity);
        }
    }

    static EntityPool<T> CreateEntityPool<T>(GameObject gameObj, int initialSize, Action<T> onSpawnCallback) where T : Entity, new() {
        EntityPool<T> pool = new() {
            onSpawnCallback = onSpawnCallback,
            prefab = gameObj,
        };
        
        for (int i = 0; i < initialSize; i++) {
            GameObject obj = UnityEngine.Object.Instantiate(gameObj, Vector3.zero, Quaternion.identity, runner.transform);
            T entity = InitializeEntity<T>(obj, EntityLifetime.Level);
            entity.entityPool = pool;
            entity.gameObject.SetActive(false);
            pool.standbyList.Add(entity);
        }
        
        return pool;
    }

    public enum EntityLifetime { Level, Global }

    public class Entity {
        public Transform trans;
        public Collider2D collider;
        public Rigidbody2D rigidbody;
        public SpriteRenderer spriteRenderer;
        public Image image;
        public Animator animator;
        public TextMeshProUGUI textMesh;
        public AttackCircle attackCircle;
        public Shockwave shockwave;
        public Shadow shadow;
        public ParticleBatch particleBatch;
        public DamageShape damageShape;
        public SpawnOffset spawnOffset;
        public EntityLifetime lifetime;
        
        public IEntityPooler entityPool;
        public int health;
        
        public Vector2 gridObstaclePos;
        public int gridObstacleRadius;

        public int delayedDamage;
        public LayerMask delayedDamageLayerMask;
        public bool delayedDamageIsCrit;
        public DamageShape delayedDamageShape;
        public bool delayedDamageMirrored;
        public float delayedDamageBleedChance;
        public Action<Vector2> delayedDamageCallback;
        public Action<Entity> delayedDamageHitCallback;
        public Tween delayedShapeDamageTween;
        
        public PoisonedEffect poisonedEffect;
        public BounceEffect bounceEffect;
        public ParentToEntity parentEffect;
        public ShakeEffect shakeEffect;

        public enum EffectsIndicies { HitFlash, Poisoned, Petrify, Bounce, Parent, Shake, Dissolve, Count }
        public readonly Tween[] tweenEffects = new Tween[(int)EffectsIndicies.Count];
        
        public Vector3 position {
            get => trans.position;
            set => trans.position = value;
        }
        
        public Quaternion rotation {
            get => trans.rotation;
            set => trans.rotation = value;
        }
        
        public RectTransform rectTransform => trans as RectTransform;

        public Vector3 Center => collider.bounds.center;
        public float Radius => collider.bounds.extents.x;
        public GameObject gameObject => trans.gameObject;
        public Tween GetEffect(EffectsIndicies effectIndex) => tweenEffects[(int)effectIndex];
        public void SetEffect(EffectsIndicies effectIndex, Tween tween) => tweenEffects[(int)effectIndex] = tween;
    }

    static bool EntityIsValid(Entity entity) {
        return entity.trans && entities.lookup.ContainsKey(entity.gameObject);
    }

    static Entity SpawnItemAsEntity(Item item, int count, Vector3 position, Quaternion rotation, Transform parent = null, EntityLifetime lifetime = EntityLifetime.Level) {
        Entity entity = SpawnEntity(entityPools.itemDrop, position, rotation, parent, lifetime);
        ItemInstance itemInstance = new(item, count);
        entity.gameObject.GetComponent<ItemDrop>().Init(itemInstance);
        return entity;
    }

    static T SpawnEntityOneShot<T>(EntityPool<T> pool, Vector3 position, Quaternion rotation, Transform parent = null, EntityLifetime lifetime = EntityLifetime.Level) where T : Entity, new() {
        T entity = SpawnEntity(pool, position, rotation, parent, lifetime);
        Assert.IsNotNull(entity.animator, "Cannot spawn entity with one shot because there is no animator");
        DestroyEntity(entity, entity.animator.CurrentClipLength());
        return entity;
    }

    static T SpawnEntityOneShot<T>(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null, EntityLifetime lifetime = EntityLifetime.Level) where T : Entity, new() {
        T entity = SpawnEntity<T>(prefab, position, rotation, parent, lifetime);
        Assert.IsNotNull(entity.animator, "Cannot spawn entity with one shot because there is no animator");
        DestroyEntity(entity, entity.animator.CurrentClipLength());
        return entity;
    }

    readonly static Dictionary<GameObject, EntityPool<Entity>> _bubblePools = new();

    public static void SpawnBubble(BubbleSpawner spawner, Transform point) {
        if (!_bubblePools.TryGetValue(spawner.bubblePrefab, out EntityPool<Entity> pool)) {
            pool = CreateEntityPool<Entity>(spawner.bubblePrefab, 0, null);
            _bubblePools.Add(spawner.bubblePrefab, pool);
        }
        Entity bubble = SpawnEntityOneShot(pool, point.position, point.rotation);
        bubble.spriteRenderer.color = spawner.tint;
        if (spawner.bubbleClip) {
            PlayAudioClip(spawner.bubbleClip, point.position);
        }
    }

    static void RegisterOnSpawnCallback<T>(Action<T, object> callback) where T : Entity {
        entities.onSpawnCallbacks[typeof(T)] = (entity, data) => callback((T)entity, data);
    }

    static void RegisterOnSpawnCallback<T>(Action<T> callback) where T : Entity {
        entities.onSpawnCallbacks[typeof(T)] = (entity, _) => callback((T)entity);
    }

    static void InvokeOnSpawnCallbacks(Entity entity, Type type, object data) {
        if (type != typeof(Entity)) { // Invoke spawn callbacks starting from base and ending at subclass type
            InvokeOnSpawnCallbacks(entity, type.BaseType, data);
        }
        if (entities.onSpawnCallbacks.TryGetValue(type, out Action<Entity, object> callback)) {
            callback(entity, data);
        }
    }

    static T SpawnEntity<T>(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null, EntityLifetime lifetime = EntityLifetime.Level, object data = null) where T : Entity, new() {
        T entity = InstantiateEntity<T>(prefab, position, rotation, parent, lifetime);
        InvokeOnSpawnCallbacks(entity, typeof(T), data);
        return entity;
    }

    static T SpawnEntity<T>(EntityPool<T> pool, Vector3 position, Quaternion rotation, Transform parent = null, EntityLifetime lifetime = EntityLifetime.Level, object data = null) where T : Entity, new() {
        T entity;
        if (pool.standbyList.Count > 0) {
            entity = pool.standbyList.PopLast();
            entity.lifetime = lifetime;
            entity.trans.SetPositionAndRotation(position, rotation);
            entity.trans.SetParent(parent, true);
            ApplySpawnOffset(entity, position, rotation);
            ResetEntity(entity);
            RegisterEntity(entity);
        }
        else {
            entity = InstantiateEntity<T>(pool.prefab, position, rotation, parent, lifetime);
            entity.entityPool = pool;
        }

        entity.gameObject.SetActive(true);
        InvokeOnSpawnCallbacks(entity, typeof(T), data);
        pool.onSpawnCallback?.Invoke(entity);
        return entity;
    }

    static T InstantiateEntity<T>(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent, EntityLifetime lifetime) where T : Entity, new() {
        GameObject obj = Instantiate(prefab, position, rotation, parent);
        T entity = InitializeEntity<T>(obj, lifetime);
        ApplySpawnOffset(entity, position, rotation);
        ResetEntity(entity);
        RegisterEntity(entity);
        return entity;
    }

    static void ApplySpawnOffset(Entity entity, Vector3 position, Quaternion rotation) {
        if (!entity.spawnOffset) return;
        entity.position = entity.spawnOffset.Apply(position, rotation);
    }

    static T InitializeEntity<T>(GameObject objInstance, EntityLifetime lifetime) where T : Entity, new() {
        T newEntity = new() {
            trans = objInstance.transform,
            collider = objInstance.TryGetComponent(out Collider2D col) ? col : null,
            rigidbody = objInstance.TryGetComponent(out Rigidbody2D rbody) ? rbody : null,
            spriteRenderer = objInstance.TryGetComponent(out SpriteRenderer spriteRenderer) ? spriteRenderer : null,
            image = objInstance.TryGetComponent(out Image image) ? image : null,
            animator = objInstance.TryGetComponent(out Animator anim) ? anim : null,
            textMesh = objInstance.TryGetComponent(out TextMeshProUGUI text) ? text : null,
            attackCircle = objInstance.TryGetComponent(out AttackCircle attackCircle) ? attackCircle : null,
            shockwave = objInstance.TryGetComponent(out Shockwave shockwave) ? shockwave : null,
            shadow = objInstance.TryGetComponent(out Shadow shadow) ? shadow : null,
            particleBatch = objInstance.TryGetComponent(out ParticleBatch particleBatch) ? particleBatch : null,
            damageShape = objInstance.TryGetComponent(out DamageShape damageShape) ? damageShape : null,
            spawnOffset = objInstance.TryGetComponent(out SpawnOffset spawnOffset) ? spawnOffset : null,
            lifetime = lifetime,
        };
        return newEntity;
    }

    static void ResetEntity<T>(T entity) where T : Entity {
        entity.health = 100;
        entity.trans.localScale = Vector3.one;
        if (entity.animator) {
            entity.animator.enabled = true;
            entity.animator.Rebind();
        }
        if (entity.gameObject.activeInHierarchy) {
            entity.animator?.Update(0);
        }
    }

    static void RegisterEntity<T>(T entity) where T : Entity {
        entities.all.Add(entity);
        entities.lookup.Add(entity.gameObject, entity);
    }

    static void DestroyEntities(EntityLifetime lifetime) {
        for (int i = entities.all.Count - 1; i >= 0; i--) {
            if (entities.all[i].lifetime == lifetime) {
                DestroyEntity(entities.all[i]);
            }
        }
    }

    static void DestroyEntity(Entity rootEntity) {
        using var autoRelease = ListPool<Entity>.Get(out List<Entity> entityHierarchy); 
        GetEntityHierarchy(rootEntity.trans, entityHierarchy);

        foreach (Entity entity in entityHierarchy) {
            for (int i = 0; i < entity.tweenEffects.Length; i++) {
                entity.tweenEffects[i].Complete();
            }
            
            bool enemyWasInLookup = entities.lookup.Remove(entity.gameObject, out _);
            if (enemyWasInLookup) {
                entities.all.Remove(entity);
                DestroyOrReleaseEntitysGameObject(entity);
            }
        }
    }

    static void GetEntityHierarchy(Transform root, List<Entity> entityHierarchy) {
        if (entities.lookup.TryGetValue(root.gameObject, out Entity associatedEntity)) {
            entityHierarchy.Add(associatedEntity);
        }
        foreach (Transform trans in root) {
            GetEntityHierarchy(trans, entityHierarchy);
        }
    }

    static void DestroyOrReleaseEntitysGameObject(Entity entity) {
        if (entity.entityPool == null) {
            Destroy(entity.gameObject);
            return;
        }
        entity.gameObject.transform.SetParent(runner.transform, true);
        entity.entityPool.ReleaseEntity(entity);
    }

    static void DestroyEntity(Entity entity, float delay) {
        if (delay == 0f) {
            DestroyEntity(entity);
            return;
        }
        Delay(entity, delay, static entity => DestroyEntity(entity));
    }

    // Sprite effects are stored in the sprite's vertex color instead of a property block, so sprites with different
    // effects still batch into one draw call. MainSpriteShader reads them as R: hit flash, G: dissolve, B: tint, A: alpha.
    // Each channel stores 1 - value, so a white sprite has no effects.
    // Unity converts sprite colors from gamma to linear before the shader reads them, so channels are written pre-converted.
    public enum SpriteTint { None, Poison, Petrify }

    static void SetSpriteFlash(Entity entity, float amount) {
        Color color = entity.spriteRenderer.color;
        color.r = Mathf.LinearToGammaSpace(1f - amount);
        entity.spriteRenderer.color = color;
    }

    static void SetSpriteDissolve(Entity entity, float amount) {
        Color color = entity.spriteRenderer.color;
        color.g = Mathf.LinearToGammaSpace(1f - amount);
        entity.spriteRenderer.color = color;
    }

    static void SetSpriteTint(Entity entity, SpriteTint tint) {
        Color color = entity.spriteRenderer.color;
        // The shader rounds this back to the tint's index, which picks its HSV shift from the shader globals
        color.b = Mathf.LinearToGammaSpace(1f - (int)tint / 255f);
        entity.spriteRenderer.color = color;
    }

    static void AddFlashHitEffect(Entity entity) {
        float duration = curves.hitFlash.keys[^1].time;
        
        entity.GetEffect(EffectsIndicies.HitFlash).Stop();
        
        Tween tween = Tween.Custom(entity, 0f, 1f, duration, ease: Ease.Linear, onValueChange: static (entity, val) => {
            SetSpriteFlash(entity, curves.hitFlash.Evaluate(val));
        })
        .OnComplete(entity, static entity => SetSpriteFlash(entity, 0f));

        entity.SetEffect(EffectsIndicies.HitFlash, tween);
    }

    public struct PoisonedEffect {
        public Entity poisonDebuffEntity;
    }
    
    public static void AddPoisonedEffect(Entity entity) {
        if (!entity.GetEffect(EffectsIndicies.Poisoned).isAlive) {
            Entity poisonDebuff = SpawnEntity(entityPools.poisonDebuff, OffsetY(entity.position, -0.025f), Quaternion.identity, entity.trans);
            entity.poisonedEffect = new() {
                poisonDebuffEntity = poisonDebuff,
            };
        }
        
        entity.GetEffect(EffectsIndicies.Poisoned).Stop();
        
        SetSpriteTint(entity, SpriteTint.Poison);
        Tween tween = Delay(entity, int.MaxValue, static entity => {
            SetSpriteTint(entity, SpriteTint.None);
            DestroyEntity(entity.poisonedEffect.poisonDebuffEntity);
        });
        
        entity.SetEffect(EffectsIndicies.Poisoned, tween);
    }

    // Cleans up directly instead of completing the tween, since the tween can already be stopped (e.g. Tween.StopAll on death)
    public static void RemovePoisonedEffect(Entity entity) {
        Entity poisonDebuff = entity.poisonedEffect.poisonDebuffEntity;
        if (poisonDebuff == null) return;

        entity.GetEffect(EffectsIndicies.Poisoned).Stop();
        SetSpriteTint(entity, SpriteTint.None);
        if (EntityIsValid(poisonDebuff)) {
            DestroyEntity(poisonDebuff);
        }
        entity.poisonedEffect = default;
    }
    
    public static void AddPetrifyEffect(Entity entity, float duration) {
        SetSpriteTint(entity, SpriteTint.Petrify);
        Tween tween = Delay(entity, duration, static entity => SetSpriteTint(entity, SpriteTint.None));
        entity.SetEffect(EffectsIndicies.Petrify, tween);
    }
    
    public struct BounceEffect {
        public Vector2 targetPos;
        public Vector2 initialPos;
    }

    static void AddBounceEffect(Entity entity, Vector3 pos, float duration) {
        if (InRaid) {
            pos = GetWalkableBouncePos(entity.position, pos);
        }
        entity.bounceEffect = new() {
            targetPos = pos,
            initialPos = entity.position,
        };
        
        Tween.Custom(entity, 0f, 1f, duration, ease: Ease.Linear, onValueChange: static (entity, val) => {
            float yPos = curves.bounce.Evaluate(val);
            Vector2 newPos = Vector2.Lerp(entity.bounceEffect.initialPos, entity.bounceEffect.targetPos, val);
            entity.position = new(newPos.x, newPos.y + yPos, entity.position.z);
        });
    }

    // Pulls the landing spot back toward the start until it's off walls, map edges and resources
    static Vector3 GetWalkableBouncePos(Vector3 start, Vector3 end) {
        CoolerGrid grid = curRaid.mapInstance.grid;
        const int steps = 8;
        for (int i = 0; i < steps; i++) {
            Vector3 pos = Vector3.Lerp(end, start, i / (float)steps);
            if (grid.IsWalkable(pos)) {
                return pos;
            }
        }
        return start;
    }

    public struct ParentToEntity {
        public Entity parentEntity;
        public Vector2 localOffset;
    }

    static void AddParentEffect(Entity entity, Entity parent, float duration) {
        entity.parentEffect = new() {
            parentEntity = parent,
            localOffset = entity.position - parent.position,
        };

        Tween tween = Tween.Custom(entity, 0f, 0f, duration, static (entity, _) => {
            if (!EntityIsValid(entity.parentEffect.parentEntity)) { 
                entity.GetEffect(EffectsIndicies.Parent).Stop();
                return;
            }
            entity.position = entity.parentEffect.parentEntity.position + (Vector3)entity.parentEffect.localOffset;
        });
        
        entity.SetEffect(EffectsIndicies.Parent, tween);
    }

    public struct ShakeEffect {
        public float jitter;
        public float magnitude;
        public AnimationCurve animCurve;
        public Vector2 randomSeed;
        public Vector3 entityStartPos;
        public float noisePos;
    }

    static void AddShakeEffect(Entity entity, float jitter, float magnitude, float time, AnimationCurve animCurve) {
        entity.shakeEffect = new() {
            jitter = jitter,
            magnitude = magnitude,
            animCurve = animCurve,
            randomSeed = new(Random.Range(int.MinValue, int.MaxValue), Random.Range(int.MinValue, int.MaxValue)),
            noisePos = 0f,
            entityStartPos = entity.position,
        }; 
        
        entity.GetEffect(EffectsIndicies.Shake).Stop();
        
        Tween tween = Tween.Custom(entity, 0f, 1f, time, ease: Ease.Linear, onValueChange: static (entity, val) => {
            ShakeEffect shakeEffect = entity.shakeEffect;
            float magnitude = shakeEffect.animCurve.Evaluate(val) * shakeEffect.magnitude;
            shakeEffect.noisePos = (shakeEffect.noisePos + shakeEffect.jitter * Time.deltaTime) % 1f;
            float x = (Mathf.PerlinNoise(shakeEffect.randomSeed.x, shakeEffect.noisePos) - 0.5f) * 2f;
            float y = (Mathf.PerlinNoise(shakeEffect.randomSeed.y, shakeEffect.noisePos + 100f) - 0.5f) * 2f;
            Vector3 targetVector = new Vector3(x, y, entity.position.z) * magnitude;
            entity.position = shakeEffect.entityStartPos + targetVector;
            entity.shakeEffect = shakeEffect;
        });
        
        entity.SetEffect(EffectsIndicies.Shake, tween);
    }

    static void DissolveAndDestroy(Entity entity, float duration) {
        if (entity.GetEffect(EffectsIndicies.Dissolve).isAlive) return;
        
        Tween tween = Tween.Custom(entity, 0f, 1f, duration, static (entity, val) => SetSpriteDissolve(entity, val))
        .OnComplete(entity, static entity => {
            SetSpriteDissolve(entity, 0f);
            DestroyEntity(entity);
        });
        entity.SetEffect(EffectsIndicies.Dissolve, tween);
    }

    static Tween Delay<T>(T entity, float delay, Action<T> callback) where T: Entity {
        if (delay <= 0f) {
            callback?.Invoke(entity);
            return default;
        }
        return Tween.Delay(entity, delay, onComplete: callback, onValidate: EntityIsValid);
    }
    
}
