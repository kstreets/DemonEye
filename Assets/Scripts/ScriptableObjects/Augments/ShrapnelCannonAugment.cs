using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/ShrapnelCannon")]
public class ShrapnelCannonAugment : Augment {

    public struct InstanceData {
        public float probability;
    }

    [Range(0f, 1f)]
    public float probability;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.shrapnelCannonAugment = new() {
            probability = GetProbability(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"The cannon blast has a {DisplayProb(GetProbability(stackCount))} chance to shatter the bones of each enemy it hits";
    }

    float GetProbability(int stackCount) {
        return Mathf.Clamp01(TaperFloat(probability, stackCount, 0.3f));
    }

}
