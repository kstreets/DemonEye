using UnityEngine;
using static Game;

[CreateAssetMenu(menuName = "Scriptable Objects/Augments/DoubleCrit")]
public class DoubleCritAugment : Augment {
    
    public struct InstanceData {
        public float damageMulti;
    }

    public float damageMulti;
    
    public override void AddInstanceToEye(DemonEyeInstance eyeInstance, int stackCount) {
        eyeInstance.doubleCritAugment = new() {
            damageMulti = GetDamageMultiplier(stackCount),
        };
    }

    public override string GetDescription(int stackCount = 1) {
        return $"{DisplayMultiplier(GetDamageMultiplier(stackCount))} damage on the next shot after {DisplayNumber(2)} critical strikes in a row";
    }

    float GetDamageMultiplier(int stackCount) {
        return TaperFloat(damageMulti, stackCount, 0.25f);
    }
    
}
