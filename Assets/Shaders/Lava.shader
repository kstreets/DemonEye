// Flat lava that gets deeper in steps away from the coastline. Everything is evaluated per pixel art texel.
Shader "DemonEye/Lava" {
    Properties {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}

        _ShallowColor ("Shallow", Color) = (0.755, 0.269, 0.164, 1)
        _DeepColor ("Deep", Color) = (0.5, 0.13, 0.135, 1)
        _EdgeColor ("Edge", Color) = (0.88, 0.36, 0.16, 1)

        [Header(Layers in texels)]
        [IntRange] _LayerCount ("Count", Range(1, 8)) = 3
        _LayerWidth ("Width", Range(2, 24)) = 14
        _Blend ("Blend", Range(0, 1)) = 0.5
        _Wobble ("Wobble", Range(0, 16)) = 9
        _WobbleSpeed ("Wobble Speed", Range(0, 2)) = 0.2

        [Header(Light on the cliff rocks)]
        _LightColor ("Color", Color) = (1, 0.45, 0.12, 1)
        _LightStrength ("Strength", Range(0, 16)) = 11
        _LightHeight ("Height (texels)", Range(1, 40)) = 20
        _LightFlicker ("Flicker", Range(0, 1)) = 0.3
        [IntRange] _LightSteps ("Steps (0 is smooth)", Range(0, 8)) = 5
    }
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha // Premultiplied, so the light on the rocks can be added with 0 alpha

        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define TEXELS_PER_UNIT 100.0 // Pixels per unit of the tile and sprite art
            #define COAST_DIRECTIONS 16
            #define COAST_STEPS 8

            struct Attributes {
                float4 positionOS : POSITION;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 positionWS : TEXCOORD0;
            };

            Texture2D<float4> _WaterMap;
            Texture2D<float4> _WaterOcclusionMap;
            Texture2D<float4> _TilemapTexture;
            Texture2D<float4> _TilemapNormals;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _EdgeColor;
                float _LayerCount;
                float _LayerWidth;
                float _Blend;
                float _Wobble;
                float _WobbleSpeed;
                float4 _LightColor;
                float _LightStrength;
                float _LightHeight;
                float _LightFlicker;
                float _LightSteps;
            CBUFFER_END

            Varyings Vert(Attributes input) {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS.xy;
                return output;
            }

            float Hash(int2 cell) {
                uint h = (uint)cell.x * 374761393u + (uint)cell.y * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535.0;
            }

            float Noise(float2 p) {
                int2 cell = floor(p);
                float2 t = smoothstep(0, 1, frac(p));
                float bottom = lerp(Hash(cell), Hash(cell + int2(1, 0)), t.x);
                float top = lerp(Hash(cell + int2(0, 1)), Hash(cell + int2(1, 1)), t.x);
                return lerp(bottom, top, t.y);
            }

            // Texels to the nearest land, or reach when there is none that close
            float CoastDistance(float2 pixel, float2 pixelsPerTexel, float reach) {
                float stepLength = reach / COAST_STEPS;

                float nearest = reach;
                for (int dir = 0; dir < COAST_DIRECTIONS; dir++) {
                    float2 direction;
                    sincos(dir * TWO_PI / COAST_DIRECTIONS, direction.y, direction.x);
                    direction.y *= 0.7; // Layers bunch up vertically, so the surface looks tilted away

                    for (float dist = stepLength; dist < nearest + stepLength; dist += stepLength) {
                        #define IS_LAND(d) (_TilemapTexture.Load(int3(pixel + round(direction * (d)) * pixelsPerTexel, 0)).a > 0.25)
                        if (!IS_LAND(dist)) continue;

                        // Land starts somewhere in the last step, halve it down to about a texel
                        float water = dist - stepLength, land = dist;
                        for (int i = 0; i < 3; i++) {
                            float middle = (water + land) / 2;
                            if (IS_LAND(middle)) land = middle;
                            else water = middle;
                        }
                        nearest = min(nearest, land);
                        break;
                    }
                }
                return nearest;
            }

            // Light rising from the lava below, caught by the sides of the stones that face it
            float3 RockLight(float2 pixel, float2 pixelsPerTexel, float2 texel) {
                float light = 0;
                float2 toLava = 0;
                for (int side = -1; side <= 1; side++) {
                    for (float dist = 1; dist <= _LightHeight; dist++) {
                        float2 offset = float2(side * 0.6, -1) * dist;
                        bool isLava = _TilemapTexture.Load(int3(pixel + round(offset) * pixelsPerTexel, 0)).a < 0.25;
                        if (!isLava) continue;
                        float falloff = (1 - dist / (_LightHeight + 1)) / 3;
                        light += falloff;
                        toLava += normalize(offset) * falloff;
                        break;
                    }
                }
                if (light <= 0) return 0;

                float3 normal = _TilemapNormals.Load(int3(pixel, 0)).xyz;
                float facing = saturate(dot(normal.xy, normalize(toLava)) * 0.9 + normal.z * 0.12);
                float flicker = 1 - _LightFlicker * Noise(float2(texel.x / 30, _Time.y * 1.5));
                float lit = saturate(light * facing * flicker * 1.6);
                if (_LightSteps > 0) lit = floor(lit * _LightSteps) / _LightSteps;

                float brightness = dot(_TilemapTexture.Load(int3(pixel, 0)).rgb, 1 / 3.0);
                return brightness * _LightColor.rgb * lit * _LightStrength;
            }

            float4 Frag(Varyings input) : SV_Target {
                int2 pixel = input.positionCS.xy;
                float4 water = _WaterMap.Load(int3(pixel, 0));
                clip(-any(_WaterOcclusionMap.Load(int3(pixel, 0)).rgb));

                float2 textureSize;
                _TilemapTexture.GetDimensions(textureSize.x, textureSize.y);
                // Signed, so it also turns world up into the render texture's up
                float2 pixelsPerTexel = float2(UNITY_MATRIX_VP._m00, -UNITY_MATRIX_VP._m11) * textureSize / 2 / TEXELS_PER_UNIT;

                // Measure from the center of the art texel, so all of its screen pixels get the same result
                float2 texel = floor(input.positionWS * TEXELS_PER_UNIT);
                float2 toCenter = texel + 0.5 - input.positionWS * TEXELS_PER_UNIT;
                float2 texelCenter = input.positionCS.xy + toCenter * pixelsPerTexel;

                bool isLand = water.a < 0.01;
                if (isLand) return float4(RockLight(texelCenter, pixelsPerTexel, texel), 0);

                // Drawn over the layers
                bool isShoreline = water.r < 0.5;
                if (isShoreline) return float4(_EdgeColor.rgb, 1);

                float wobble = (Noise(texel / 24 + _Time.y * _WobbleSpeed) - 0.5) * _Wobble;
                float dist = CoastDistance(texelCenter, pixelsPerTexel, _LayerCount * _LayerWidth + _Wobble);
                float depth = (dist + wobble) / _LayerWidth;
                float toNextLayer = smoothstep(1 - _Blend, 1, frac(depth)); // Blends over the outer part of each layer
                float layer = clamp(floor(depth) + toNextLayer, 0, _LayerCount);
                return float4(lerp(_ShallowColor.rgb, _DeepColor.rgb, layer / _LayerCount), 1);
            }
            ENDHLSL
        }
    }
}
