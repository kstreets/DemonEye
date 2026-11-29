using UnityEngine;
using UnityEngine.Serialization;
using static Game;

[CreateAssetMenu(fileName = "BackwardsShotModifier", menuName = "Scriptable Objects/Modifiers/BackwardsShotModifier")]
public class ReflectingShotEyeUpgrade : EyeUpgrade {

    public struct InstanceData {
        public float probability;
        public int maxReflections;
    }

    public float probability;
    [FormerlySerializedAs("maxReflections")]
    public int startingReflectionCount = 1;

    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.reflectingShot = new() {
            probability = GetProbability(stackCount),
            maxReflections = GetReflectionsCount(stackCount),
        };
    }

    protected override string GetUpgradeDescription(int stackCount) {
        int reflections = GetReflectionsCount(stackCount);
        string reflectText = reflections == 1 ? "reflect in a random direction" : $"reflect in a random direction up to {DisplayNumber(reflections)} times";
        return $"{DisplayProb(GetProbability(stackCount))} chance for a projectile to {reflectText} after damaging an enemy";
    }

    float GetProbability(int stackCount) {
        return TaperFloat(probability, stackCount, 0.5f);
    }
    
    int GetReflectionsCount(int stackCount) {
        return startingReflectionCount + (stackCount - 1);
    }

}
