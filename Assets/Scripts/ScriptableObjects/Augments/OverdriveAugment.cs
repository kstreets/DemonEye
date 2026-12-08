using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/Overdrive")]
public class OverdriveAugment : Augment {

    public struct InstanceData {
        public int curConsecutiveHitCount;
        public float firerateIncreasePerShot;
        public int maxShots;
    }

    public float firerateIncreasePerShot;
    public int maxShots;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.overdriveAugment = new InstanceData {
            curConsecutiveHitCount = 0,
            firerateIncreasePerShot = GetIncreasePerShot(stackCount),
            maxShots = maxShots,
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"{DisplayProbIncDec(GetIncreasePerShot(stackCount))} rate of fire for every shot that hits an enemy " +
               $"{DisplayMax(DisplayProb(GetIncreasePerShot(stackCount) * maxShots))}. A shot that misses resets it";
    }

    float GetIncreasePerShot(int stackCount) {
        return TaperFloat(firerateIncreasePerShot, stackCount, 0.4f);
    }

}
