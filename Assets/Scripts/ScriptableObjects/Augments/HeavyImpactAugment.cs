using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/HeavyImpact")]
public class HeavyImpactAugment : Augment {

    public struct InstanceData {
        public float knockBackDist;
        public float knockBackSpeed;
    }

    public float knockBackDist;
    public float knockBackSpeed;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.heavyImpactAugment = new() {
            knockBackDist = GetKnockBackDist(stackCount),
            knockBackSpeed = knockBackSpeed,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"The cannon blast knocks enemies back {DisplayDistance(GetKnockBackDist(stackCount))}";
    }

    float GetKnockBackDist(int stackCount) {
        return TaperFloat(knockBackDist, stackCount, 0.4f);
    }

}
