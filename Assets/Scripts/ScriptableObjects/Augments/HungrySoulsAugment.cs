using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/HungrySouls")]
public class HungrySoulsAugment : Augment {

    public struct InstanceData {
        public int soulsNeededReduction;
    }

    public int soulsNeededReduction;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.hungrySoulsAugment = new() {
            soulsNeededReduction = GetReduction(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Soul volleys need {DisplayNumber(GetReduction(stackCount))} fewer souls";
    }

    int GetReduction(int stackCount) {
        return TaperInteger(soulsNeededReduction, stackCount, 0.5f);
    }

}
