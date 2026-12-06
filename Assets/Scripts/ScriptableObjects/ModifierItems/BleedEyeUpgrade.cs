using UnityEngine;
using static Game;

[CreateAssetMenu(fileName = "BleedModifier", menuName = "Scriptable Objects/Modifiers/BleedModifier")]
public class BleedEyeUpgrade : EyeUpgrade {

    public struct InstanceData {
        public float damageMultiplier;
        public float bleedInterval;
        public float lastBleedTime;
        public float timeAddedToEnemy;
        public int stacks;
        public int maxStacks;
    }

    public float probability;
    public float damageMulti;
    public float bleedInterval;
    public int baseMaxStacks = 3;

    // Every hit adds a stack, each tick deals its damage once per stack
    public override void AddInstanceToEnemy(Enemy enemy, int stackCount) {
        if (enemy.bleed.HasValue) {
            ref InstanceData bleed = ref enemy.bleed.GetValue();
            bleed.damageMultiplier = GetBleedDamageMultiplier(stackCount);
            bleed.bleedInterval = bleedInterval;
            bleed.maxStacks = GetMaxStacks(stackCount);
            bleed.stacks = Mathf.Min(bleed.stacks + 1, bleed.maxStacks);
            return;
        }
        
        probability = GetProbability(stackCount);
        if (!RollProbability(probability)) return;
        
        InstanceData instance = new() {
            damageMultiplier = GetBleedDamageMultiplier(stackCount),
            bleedInterval = bleedInterval,
            lastBleedTime = 0f,
            timeAddedToEnemy = Time.time,
            stacks = 1,
            maxStacks = GetMaxStacks(stackCount),
        };
        enemy.bleed = new(instance);
    }

    protected override string GetUpgradeDescription(int stackCount) {
        return $"{DisplayProb(GetProbability(stackCount))} chance to inflict bleed, dealing {DisplayMultiplier(GetBleedDamageMultiplier(stackCount))} damage per tick, stacking up to {DisplayNumber(GetMaxStacks(stackCount))} times";
    }

    float GetProbability(int stackCount) {
        return TaperFloat(probability, stackCount, 0.35f);
    }
    
    float GetBleedDamageMultiplier(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.8f);
    }

    int GetMaxStacks(int stackCount) {
        return baseMaxStacks + (stackCount - 1);
    }

}
