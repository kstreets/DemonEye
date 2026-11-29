using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/SoulHarvest")]
public class SoulHarvestAugment : Augment {

    public struct InstanceData {
        public int extraSouls;
    }

    public int extraSouls;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.soulHarvestAugment = new() {
            extraSouls = GetExtraSouls(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Enemies killed by a soul volley drop {DisplayNumber(GetExtraSouls(stackCount))} extra souls";
    }

    int GetExtraSouls(int stackCount) {
        return TaperInteger(extraSouls, stackCount, 0.5f);
    }

}
