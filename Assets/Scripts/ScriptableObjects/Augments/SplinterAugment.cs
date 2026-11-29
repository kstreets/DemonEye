using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/Splinter")]
public class SplinterAugment : Augment {

    public struct InstanceData {
        public float damageMulti;
        public float spreadAngle;
    }

    public float damageMulti;
    public float spreadAngle;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.splinterAugment = new() {
            damageMulti = GetDamageMulti(stackCount),
            spreadAngle = spreadAngle,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Shots that pass through an enemy split in two, each dealing {DisplayMultiplier(GetDamageMulti(stackCount))} damage";
    }

    float GetDamageMulti(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.4f);
    }

}
