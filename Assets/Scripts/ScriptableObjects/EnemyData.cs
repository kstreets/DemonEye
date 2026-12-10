using UnityEditor;
using UnityEngine;
using VInspector;

[CreateAssetMenu(fileName = "EnemyData", menuName = "Scriptable Objects/EnemyData")]
public class EnemyData : ScriptableObject {

    public enum EnemyType { Normal, Doughmon, Boomon, Meatbalon, FireBoss, FireBender, SulfurBoss }

    public string displayName;
    public EnemyType type;
    public bool isBoss;
    public GameObject enemyPrefab;
    public AnimatorOverrideController animatorOverride;
    
    [Header("Drops")]
    public DropPool dropPool;
    public float chanceToDropItem;

    [Header("Movement")]
    public bool usesFlowField;
    public float separationRadius;
    public int separationLayer;
    public LayerMask excludeCollisionLayers;
    
    [Header("Attack")]
    public EnemyAttack attack;

    [Header("Stats")]
    public float speed;
    public int health;
    public int collisionDamage;
    public int soulWorthPerKill;
    public int xpWorthPerKill;

    [ShowIf("isBoss")]
    [Header("Boss")]
    public DynamicClip bossCallClip; // Plays when the camera starts shaking in the boss map teleport sequence
    public DynamicClip bossSpawnGruntClip;
    public DynamicClip bossDeathClip;
    [EndIf]
    
    [Header("Info")]
    [ReadOnly] public float defaultMass;
    
#if UNITY_EDITOR

    void OnValidate() {
        string[] assetGuids = AssetDatabase.FindAssets($"t:{nameof(EnemyData)}");
        
        float slowestEnemySpeed = speed;
        float fastestEnemySpeed = speed;
        foreach (string guidString in assetGuids) {
            if (GUID.TryParse(guidString, out GUID guid)) {
                EnemyData enemy = AssetDatabase.LoadAssetByGUID<EnemyData>(guid);
                slowestEnemySpeed = Mathf.Min(slowestEnemySpeed, enemy.speed);
                fastestEnemySpeed = Mathf.Max(fastestEnemySpeed, enemy.speed);
            }
        }
        
        const float minMass = 1;
        const float maxMass = 100f;
        float t = Mathf.Clamp01((speed - slowestEnemySpeed) / (fastestEnemySpeed - slowestEnemySpeed));
        defaultMass = Mathf.Lerp(maxMass, minMass, 1f - (1f - t) * (1f - t));
    }
    
#endif
    
}
