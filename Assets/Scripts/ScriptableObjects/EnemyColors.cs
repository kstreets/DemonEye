using UnityEngine;

[CreateAssetMenu(fileName = "EnemyColors", menuName = "Scriptable Objects/EnemyColors")]
public class EnemyColors : ScriptableObject {
    
    public Color enemyDissolveBloodColor; 
    public Color enemyDissolvePetrifyColor; 
    public Vector3 poisonHSV;
    public Vector3 petrifiedHSV;

    // Every sprite on MainSpriteShader shares these, so they're globals instead of per sprite values
    public void SetShaderGlobals() {
        Shader.SetGlobalColor(ShaderIds.dissolveColor, enemyDissolveBloodColor);
        Shader.SetGlobalVector(ShaderIds.poisonHSV, poisonHSV);
        Shader.SetGlobalVector(ShaderIds.petrifyHSV, petrifiedHSV);
    }

    void OnValidate() {
        SetShaderGlobals();
    }
    
}
