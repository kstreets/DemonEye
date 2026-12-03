using UnityEngine;

[CreateAssetMenu(fileName = "MapWaterSettings", menuName = "Scriptable Objects/MapWaterSettings")]
public class MapWaterSettings : ScriptableObject {
    
    public float waveSpeed;
    public float waveStride;
    public float waveHeight;
    
    // Layered on the main wave; a stride that isn't a multiple of waveStride stops the pattern repeating
    [Header("Second Wave")]
    public float secondWaveSpeed;
    public float secondWaveStride;
    public float secondWaveHeight;
    
    // Choppy noise that changes in place over time
    [Header("Noise")]
    public float noiseSpeed;
    public float noiseScale;
    public float noiseHeight;
    
    public int waterLineLength;
    
    public Color waterFillColor;
    
    public int reflectionLength;
    public int reflectionOffset;
    [Range(0f, 1f)]
    public float startReflectionFade;
    [Range(0f, 1f)]
    public float endReflectionFade;
    
}
