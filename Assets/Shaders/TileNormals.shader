// Unlit tiles that also draw their normals into _TilemapNormals, for lighting that is added later (see Lava.shader).
Shader "DemonEye/TileNormals" {
    Properties {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        [NoScaleOffset] _NormalTex ("Normals (same layout as the tileset)", 2D) = "bump" {}
    }
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Attributes {
            float4 positionOS : POSITION;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
        };

        struct Varyings {
            float4 positionCS : SV_POSITION;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
        };

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_NormalTex);

        Varyings Vert(Attributes input) {
            Varyings output;
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.color = input.color;
            output.uv = input.uv;
            return output;
        }
        ENDHLSL

        Pass {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
            }
            ENDHLSL
        }

        Pass {
            Tags { "LightMode" = "TilemapNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a - 0.25);
                return float4(SAMPLE_TEXTURE2D(_NormalTex, sampler_MainTex, input.uv).xyz * 2 - 1, 1);
            }
            ENDHLSL
        }
    }
}
