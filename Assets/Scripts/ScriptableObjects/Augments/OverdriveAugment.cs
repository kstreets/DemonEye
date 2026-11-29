using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/Overdrive")]
public class OverdriveAugment : Augment {

    public struct InstanceData {
        public float firerateIncreasePerShot;
        public int maxShots;
    }

    public float firerateIncreasePerShot;
    public int maxShots;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.overdriveAugment = new() {
            firerateIncreasePerShot = GetIncreasePerShot(stackCount),
            maxShots = maxShots,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"Each shot in a row increases rate of fire by {DisplayProb(GetIncreasePerShot(stackCount))}, up to {DisplayProb(GetIncreasePerShot(stackCount) * maxShots)}";
    }

    float GetIncreasePerShot(int stackCount) {
        return TaperFloat(firerateIncreasePerShot, stackCount, 0.4f);
    }

}
