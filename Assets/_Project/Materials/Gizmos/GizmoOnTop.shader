// The Ascend gizmos: unlit, semi-transparent and on top of everything (ZTest Always), so the ray that
// runs inside the ceiling can be seen through the rock. The lines carry their color in the vertices (LineRenderer);
// the ghost capsule, in _BaseColor, with a more opaque rim so its shape reads.
Shader "Ascend/Gizmo On Top"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Toggle] _VertexColor ("Use the vertex color", Float) = 1
        _Rim ("Extra opacity at the rim", Range(0, 1)) = 0
    }

    SubShader
    {
        // Right before the UI (Transparent = 3000), so the texts stay above the lines.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _VertexColor;
                half _Rim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = lerp(half4(1, 1, 1, 1), input.color, _VertexColor) * _BaseColor;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                // Rim: where the surface is seen edge-on (the normal almost perpendicular to the view).
                // Only on the capsule: the lines have no normals, and normalizing (0, 0, 0) gives NaN.
                if (_Rim > 0)
                {
                    float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                    half edge = 1 - saturate(abs(dot(normalize(input.normalWS), view)));
                    color.a = saturate(color.a + _Rim * edge * edge);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
