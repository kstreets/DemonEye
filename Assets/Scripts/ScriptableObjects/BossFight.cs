using UnityEngine;

// The boss fight at the end of a raid, played on its own scene that loads alongside the raid map
[CreateAssetMenu(fileName = "BossFight", menuName = "Scriptable Objects/Boss Fight")]
public class BossFight : ScriptableObject {

    public string sceneReference;
    public RaidSpawnPattern.BossPhase wave;

#if UNITY_EDITOR
    void OnValidate() {
        wave.name = "Boss Wave";
        for (int i = 0; i < wave.variants.Count; i++) {
            wave.variants[i].name = $"Variant {i}";
        }
    }
#endif

}
