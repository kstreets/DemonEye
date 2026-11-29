using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/ChainReaction")]
public class ChainReactionAugment : Augment {

    public struct InstanceData {
        public float probability;
    }

    [Range(0f, 1f)]
    public float probability;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.chainReactionAugment = new() {
            probability = GetProbability(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Enemies killed by an explosion have a {DisplayProb(GetProbability(stackCount))} chance to explode";
    }

    float GetProbability(int stackCount) {
        return Mathf.Clamp01(TaperFloat(probability, stackCount, 0.3f));
    }

}
