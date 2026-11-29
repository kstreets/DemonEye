using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/SoulBomb")]
public class SoulBombAugment : Augment {

    public struct InstanceData {
        public float probability;
        public float damageMulti;
    }

    [Range(0f, 1f)]
    public float probability;
    public float damageMulti;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.soulBombAugment = new() {
            probability = GetProbability(stackCount),
            damageMulti = damageMulti,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Volley souls have a {DisplayProb(GetProbability(stackCount))} chance to explode on hit, dealing {DisplayMultiplier(damageMulti)} explosion damage";
    }

    float GetProbability(int stackCount) {
        return Mathf.Clamp01(TaperFloat(probability, stackCount, 0.3f));
    }

}
