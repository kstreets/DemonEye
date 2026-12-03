#ifndef CHARACTER_TINT_INCLUDED
#define CHARACTER_TINT_INCLUDED

// rgb = tint, a = strength. Set globally per map so characters pick up the map's light
float4 _CharacterTint;

// Shifts the hue toward the tint while keeping the pixel's brightness; glowing pixels are left alone
void CharacterTint_float(float4 Color, float GlowMask, bool Enabled, out float4 Out) {
    const float3 lumaWeights = float3(0.299, 0.587, 0.114);
    float luma = dot(Color.rgb, lumaWeights);
    float tintLuma = max(dot(_CharacterTint.rgb, lumaWeights), 0.001);
    float3 tinted = saturate(_CharacterTint.rgb * (luma / tintLuma));
    float strength = Enabled ? _CharacterTint.a * (1 - GlowMask) : 0;
    Out = float4(lerp(Color.rgb, tinted, strength), Color.a);
}

void CharacterTint_half(half4 Color, half GlowMask, bool Enabled, out half4 Out) {
    float4 result;
    CharacterTint_float(Color, GlowMask, Enabled, result);
    Out = result;
}

#endif
