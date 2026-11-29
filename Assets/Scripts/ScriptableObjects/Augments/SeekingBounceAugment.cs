using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/SeekingBounce")]
public class SeekingBounceAugment : Augment {

    public struct InstanceData {
        public float range;
    }

    public float range;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.seekingBounceAugment = new() {
            range = GetRange(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Reflected shots aim at the nearest enemy within {DisplayDistance(GetRange(stackCount))}";
    }

    float GetRange(int stackCount) {
        return TaperFloat(range, stackCount, 0.3f);
    }

}
