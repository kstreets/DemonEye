using UnityEngine;
using static Game;

[CreateAssetMenu(fileName = "PoisonModifier", menuName = "Scriptable Objects/Modifiers/PoisonModifier")]
public class PoisonEyeUpgrade : EyeUpgrade {

    public struct InstanceData {
        public float probability;
        public float damageMulti;
        public float minHealthPercentForMulti;
    }
    
    public float probability;
    public float damageMulti;
    public float minHealthPercentForMulti; 

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.poison = new() {
            probability = GetProbability(stackCount),
            damageMulti = GetDamageMulti(stackCount),
            minHealthPercentForMulti = minHealthPercentForMulti,
        };
    }

    protected override string GetUpgradeDescription(int stackCount) {
        return $"{DisplayProb(GetProbability(stackCount))} chance for a projectile to poison an enemy, " +
               $"dealing {DisplayMultiplier(GetDamageMulti(stackCount))} damage to enemies over {DisplayProb(minHealthPercentForMulti)} health";
    }

    float GetProbability(int stackCount) {
        return TaperFloat(probability, stackCount, 0.5f);
    }

    float GetDamageMulti(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.2f);
    }
    
}
