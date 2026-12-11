using UnityEngine;
using UnityEngine.Serialization;

public class PlayerStatsPanel : MonoBehaviour {

    public RectTransform rectTransform;
    public PlayerStatRow carryCapacityRow;
    public PlayerStatRow critChanceRow;
    public PlayerStatRow critMultiRow;
    public PlayerStatRow damageRow;
    public PlayerStatRow firerateRow;
    public PlayerStatRow healthRow;
    public PlayerStatRow healingSpeedRow;
    [FormerlySerializedAs("healingOnRaidExitRow")] public PlayerStatRow itemHealingRow;
    public PlayerStatRow lootingSpeedRow;
    public PlayerStatRow movementSpeedRow;
    public PlayerStatRow projectileCountRow;

}
