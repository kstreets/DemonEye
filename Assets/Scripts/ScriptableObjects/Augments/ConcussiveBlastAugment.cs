using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/ConcussiveBlast")]
public class ConcussiveBlastAugment : Augment {

    public struct InstanceData {
        public float probability;
    }

    [Range(0f, 1f)]
    public float probability;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.concussiveBlastAugment = new() {
            probability = GetProbability(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Explosions have a {DisplayProb(GetProbability(stackCount))} chance to slow each enemy they hit";
    }

    float GetProbability(int stackCount) {
        return Mathf.Clamp01(TaperFloat(probability, stackCount, 0.3f));
    }

}
