using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "StatUpgradePath", menuName = "Scriptable Objects/StatUpgradePath")]
public class SkillUpgradePath : ScriptableObject {

    [FormerlySerializedAs("xpNeededPerLevel")]
    public List<int> soulsNeededPerLevel;
    public int MaxLevel => soulsNeededPerLevel.Count;

}
