using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/BloodStep")]
public class BloodStepAugment : Augment {

    public struct InstanceData {
        public float damageMulti;
    }

    public float damageMulti;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.voidStepAugment = new() {
            damageMulti = GetDamageMulti(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"The first shot after a teleport deals {DisplayMultiplier(GetDamageMulti(stackCount))} damage";
    }

    float GetDamageMulti(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.4f);
    }

}
