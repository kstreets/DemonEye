using UnityEngine;
using static Game;

[CreateAssetMenu(fileName = "ConsumableItem", menuName = "Scriptable Objects/ConsumableItem")]
public class ConsumableItem : Item {

    public enum AnimationType { Drink, Eat, Bandage }

    public AnimationType animationType;
    public int healingAmount;
    public int bandageAmount;
    public float healingDuration;
    
    public override string GetDescription(int stackCount = 1) {
        int healing = ItemHealingAmount(this);
        float duration = HealingDuration(healingDuration);
        return animationType switch {
            AnimationType.Drink => $"Drink and restore {DisplayHealth(healing)} health over {DisplaySeconds(duration)}",
            AnimationType.Eat => $"Eat and restore {DisplayHealth(healing)} health over {DisplaySeconds(duration)}",
            // We kinda just assume the bandage is the only one stopping bleeds
            AnimationType.Bandage => $"Stops bleeding and restores {DisplayHealth(healing)} health over {DisplaySeconds(duration)}", 
            _ => $"Restores {DisplayHealth(healing)} health over {DisplaySeconds(duration)}"
        };
    }

}
