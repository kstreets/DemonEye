using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/Bloodthirst")]
public class BloodthirstAugment : Augment {

    public struct InstanceData {
        public int healingPerKill;
    }

    public int healingPerKill;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.bloodthirstAugment = new() {
            healingPerKill = GetHealingPerKill(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Killing an enemy heals {DisplayNumber(GetHealingPerKill(stackCount))} health";
    }

    int GetHealingPerKill(int stackCount) {
        return TaperInteger(healingPerKill, stackCount, 0.5f);
    }

}
