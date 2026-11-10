// Section view, step 2: paints the cut face. It covers the whole image, but only where SectionStencil left a value other
// than zero, and it puts the stencil back to zero so the next group of solids can be counted. Flat color with optional
// diagonal lines in world meters, like the hatching of a drawing in section.
Shader "Ascend/Section Cap"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.2, 0.2, 0.2, 1)
        _HatchColor ("Hatch color", Color) = (0.3, 0.3, 0.3, 1)
        _HatchSpacing ("Hatch spacing (m, 0 = none)", Float) = 0.4
        _HatchWidth ("Hatch width (0-1)", Float) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil
            {
                Ref 0
                Comp NotEqual
                Pass Zero
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HatchColor;
                float _HatchSpacing;
                float _HatchWidth;
            CBUFFER_END

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(position.xyz);
                output.clip = TransformWorldToHClip(output.world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_HatchSpacing <= 0.0) return _BaseColor;
                // Horizontal position along the cut plus height: diagonals that stay still on the rock if the camera moves.
                float along = input.world.x + input.world.z + input.world.y;
                return frac(along / _HatchSpacing) < _HatchWidth ? _HatchColor : _BaseColor;
            }
            ENDHLSL
        }
    }
}
