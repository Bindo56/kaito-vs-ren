// A soft round light on nothing, for two dark shapes to stand before. Lies on a unit quad and only adds light.
Shader "ConceptHaus/VFX/IntroGlow"
{
    Properties { _Color ("Colour", Color) = (0.55, 0.68, 0.85, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-200" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float k = pow(1 - smoothstep(0, 1, saturate(length(i.uv))), 1.6);
                k += (InterleavedGradientNoise(i.positionCS.xy, 0) - 0.5) / 255; // no bands in the dark
                return half4(_Color.rgb * saturate(k), 0);
            }
            ENDHLSL
        }
    }
}
