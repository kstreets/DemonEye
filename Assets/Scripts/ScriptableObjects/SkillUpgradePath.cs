using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "StatUpgradePath", menuName = "Scriptable Objects/StatUpgradePath")]
public class SkillUpgradePath : ScriptableObject {

    // Xp needed to go from each level to the next
    [FormerlySerializedAs("soulsNeededPerLevel")]
    public List<int> xpNeededPerLevel;
    public int MaxLevel => xpNeededPerLevel.Count;

}
