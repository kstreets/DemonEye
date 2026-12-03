using UnityEngine;

public static class ShaderIds {

    // Material properties
    public static readonly int active = Shader.PropertyToID("_Active");
    public static readonly int aspectRatio = Shader.PropertyToID("_AspectRatio");
    public static readonly int completion = Shader.PropertyToID("_Completion");
    public static readonly int damageFlashTint = Shader.PropertyToID("_DamageFlashTint");
    public static readonly int dissolve = Shader.PropertyToID("_Dissolve");
    public static readonly int dissolveColor = Shader.PropertyToID("_DissolveColor");
    public static readonly int fill = Shader.PropertyToID("_Fill");
    public static readonly int fillMask = Shader.PropertyToID("_FillMask");
    public static readonly int hsvChannelMask = Shader.PropertyToID("_HSVChannelMask");
    public static readonly int hsvColor = Shader.PropertyToID("_HSVColor");
    public static readonly int mainTex = Shader.PropertyToID("_MainTex");
    public static readonly int mainTexST = Shader.PropertyToID("_MainTex_ST");
    public static readonly int intoOffsetSize = Shader.PropertyToID("_IntoOffset_Size");
    public static readonly int offsetSize = Shader.PropertyToID("_Offset_Size");
    public static readonly int opacity = Shader.PropertyToID("_Opacity");
    public static readonly int rotation = Shader.PropertyToID("_Rotation");
    public static readonly int useSmoothing = Shader.PropertyToID("_UseSmoothing");
    public static readonly int pixelDensity = Shader.PropertyToID("_PixelDensity");
    public static readonly int border = Shader.PropertyToID("_Border");
    public static readonly int radius = Shader.PropertyToID("_Radius");
    public static readonly int thickness = Shader.PropertyToID("_Thickness");

    // Globals
    public static readonly int bloodMask = Shader.PropertyToID("_BloodMask");
    public static readonly int bloodMaskRect = Shader.PropertyToID("_BloodMaskRect");
    public static readonly int deathWipeAlpha = Shader.PropertyToID("_DeathWipeAlpha");
    public static readonly int deathWipeFill = Shader.PropertyToID("_DeathWipeFill");
    public static readonly int damageIntensity = Shader.PropertyToID("_DamageIntensity");
    public static readonly int unscaledTime = Shader.PropertyToID("_UnscaledTime");
    public static readonly int waterMap = Shader.PropertyToID("_WaterMap");
    public static readonly int waterOcclusionMap = Shader.PropertyToID("_WaterOcclusionMap");
    public static readonly int waterUVScaler = Shader.PropertyToID("_WaterUVScaler");
    public static readonly int sceneCopyTexture = Shader.PropertyToID("_SceneCopyTexture");
    public static readonly int sceneTexelSize = Shader.PropertyToID("_SceneTexelSize");

    // Compute shader params
    public static readonly int width = Shader.PropertyToID("_width");
    public static readonly int height = Shader.PropertyToID("_height");
    public static readonly int input = Shader.PropertyToID("_Input");
    public static readonly int result = Shader.PropertyToID("_Result");
    public static readonly int sampleOffset = Shader.PropertyToID("_sampleOffset");
    public static readonly int inverseZoom = Shader.PropertyToID("_inverseZoom");
    public static readonly int camWorldXInPixels = Shader.PropertyToID("_camWorldXInPixels");
    public static readonly int pixelsPerUnit = Shader.PropertyToID("_pixelsPerUnit");
    public static readonly int waveStride = Shader.PropertyToID("_waveStride");
    public static readonly int startReflectionFade = Shader.PropertyToID("_startReflectionFade");
    public static readonly int endReflectionFade = Shader.PropertyToID("_endReflectionFade");
    public static readonly int waterFillColor = Shader.PropertyToID("_waterFillColor");
    public static readonly int sinOffsetInRadians = Shader.PropertyToID("_sinOffsetInRadians");
    public static readonly int waveHeightInPixels = Shader.PropertyToID("_waveHeightInPixels");
    public static int characterTint = Shader.PropertyToID("_CharacterTint");
    public static int secondSinOffsetInRadians = Shader.PropertyToID("_secondSinOffsetInRadians");
    public static int secondWaveStride = Shader.PropertyToID("_secondWaveStride");
    public static int secondWaveHeightInPixels = Shader.PropertyToID("_secondWaveHeightInPixels");
    public static int noiseTime = Shader.PropertyToID("_noiseTime");
    public static int noiseScale = Shader.PropertyToID("_noiseScale");
    public static int noiseHeightInPixels = Shader.PropertyToID("_noiseHeightInPixels");
    public static readonly int reflectionOffsetInPixels = Shader.PropertyToID("_reflectionOffsetInPixels");
    public static readonly int reflectionLengthInPixels = Shader.PropertyToID("_reflectionLengthInPixels");
    public static readonly int waterLineLengthInPixels = Shader.PropertyToID("_waterLineLengthInPixels");
    public static readonly int tilemapTexture = Shader.PropertyToID("_TilemapTexture");
    public static readonly int sceneTexture = Shader.PropertyToID("_SceneTexture");
    public static readonly int outputTexture = Shader.PropertyToID("_OutputTexture");
    
}
