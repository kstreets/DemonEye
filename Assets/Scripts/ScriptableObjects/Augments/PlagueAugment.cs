using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/Plague")]
public class PlagueAugment : Augment {

    public struct InstanceData {
        public float damageMulti;
        public float duration;
        public float tickInterval;
    }

    public float damageMulti;
    public float duration;
    public float tickInterval;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.plagueAugment = new() {
            damageMulti = GetDamageMulti(stackCount),
            duration = duration,
            tickInterval = tickInterval,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Poisoned enemies leave a poison pool when they die, dealing {DisplayMultiplier(GetDamageMulti(stackCount))} damage every {DisplaySeconds(tickInterval)} for {DisplaySeconds(duration)}";
    }

    float GetDamageMulti(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.4f);
    }

}
