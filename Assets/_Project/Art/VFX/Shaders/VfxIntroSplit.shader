// Shows a second camera's picture where the mesh covers the screen, point for point.
Shader "ConceptHaus/VFX/IntroSplit"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-20" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, GetNormalizedScreenSpaceUV(i.positionCS), 0).rgb, 1);
            }
            ENDHLSL
        }
    }
}
