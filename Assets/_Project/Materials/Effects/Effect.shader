// The Ascend effects: additive light with no shadows (with the post-process bloom, it glows). Two shapes, depending on _Shape:
// 0 = a soft dot (the particles) and 1 = a ring with a barely filled center (the ripples on the ceiling).
// The color comes from the vertices (the particles) times _BaseColor (the ripples, with a MaterialPropertyBlock).
Shader "Ascend/Effect"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Range(0, 10)) = 3
        _Shape ("Shape (0 dot, 1 ring)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Intensity;
                half _Shape;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color * _BaseColor;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float r = length(input.uv * 2 - 1);   // 0 at the center, 1 at the edge
                half shape;
                if (_Shape < 0.5)
                {
                    shape = saturate(1 - r);
                    shape *= shape;
                }
                else
                {
                    shape = saturate(1 - abs(r - 0.82) / 0.14) + 0.15 * saturate(1 - r);
                }
                half4 color = input.color;
                return half4(color.rgb * _Intensity, color.a * shape);
            }
            ENDHLSL
        }
    }
}
