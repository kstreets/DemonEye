using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/VolatileCrits")]
public class VolatileCritsAugment : Augment {

    public struct InstanceData {
        public float damageMulti;
    }

    public float damageMulti;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.volatileCritsAugment = new() {
            damageMulti = GetDamageMulti(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Critical strikes always explode, dealing {DisplayMultiplier(GetDamageMulti(stackCount))} explosion damage";
    }

    float GetDamageMulti(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.3f);
    }

}
