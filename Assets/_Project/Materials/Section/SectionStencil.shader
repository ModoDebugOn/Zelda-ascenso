// Section view, step 1: draws nothing, it only counts. Every solid is drawn from both sides on the stencil: a face
// seen from outside subtracts one and a face seen from inside adds one. The faces in front of the cut are clipped, so a
// pixel ends up with a value other than zero only where the cut falls inside a solid. See SectionView.cs.
Shader "Ascend/Section Stencil"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ColorMask 0
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil
            {
                Comp Always
                PassFront DecrWrap
                PassBack IncrWrap
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 position : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(position.xyz);
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
