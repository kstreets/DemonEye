using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/HeavyImpact")]
public class HeavyImpactAugment : Augment {

    public struct InstanceData {
        public float knockBackDist;
        public float knockBackSpeed;
        public float probability;
    }

    public float knockBackDist;
    public float knockBackSpeed;
    public float probability;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.heavyImpactAugment = new() {
            knockBackDist = GetKnockBackDist(stackCount),
            knockBackSpeed = knockBackSpeed,
            probability = probability,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"The cannon blast has a {DisplayProb(probability)} chance to knock each enemy back {DisplayDistance(GetKnockBackDist(stackCount))}";
    }

    float GetKnockBackDist(int stackCount) {
        return TaperFloat(knockBackDist, stackCount, 0.4f);
    }

}
