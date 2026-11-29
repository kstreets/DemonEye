using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/BleedingEdge")]
public class BleedingEdgeAugment : Augment {

    public struct InstanceData {
        public int extraStacks;
    }

    public int extraStacks;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.bleedingEdgeAugment = new() {
            extraStacks = GetExtraStacks(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Shots that pass through an enemy add {DisplayNumber(GetExtraStacks(stackCount))} extra bleed stacks";
    }

    int GetExtraStacks(int stackCount) {
        return TaperInteger(extraStacks, stackCount, 0.5f);
    }

}
