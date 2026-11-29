using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/InfectedWounds")]
public class InfectedWoundsAugment : Augment {

    public struct InstanceData {
        public float damageMulti;
    }

    public float damageMulti;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.infectedWoundsAugment = new() {
            damageMulti = GetDamageMulti(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Bleed ticks on poisoned enemies deal {DisplayMultiplier(GetDamageMulti(stackCount))} damage";
    }

    float GetDamageMulti(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.3f);
    }

}
