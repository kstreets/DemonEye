using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/Executioner")]
public class ExecutionerAugment : Augment {

    public struct InstanceData {
        public float healthThreshold;
        public float damageMultiIncrease;
    }

    [Range(0f, 1f)]
    public float healthThreshold;
    public float damageMultiIncrease;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.executionerAugment = new() {
            healthThreshold = healthThreshold,
            damageMultiIncrease = GetDamageMultiIncrease(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"{DisplayMultiplierIncrease(GetDamageMultiIncrease(stackCount))} damage to enemies below {DisplayProb(healthThreshold)} health";
    }

    float GetDamageMultiIncrease(int stackCount) {
        return TaperFloat(damageMultiIncrease, stackCount, 0.4f);
    }

}
