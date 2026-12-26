// Paint that stays on the floor of the ink street after a hit. One picture holds four splats: R the paint, G its lighter middle.
Shader "ConceptHaus/Stage/Floor Paint"
{
    Properties
    {
        [NoScaleOffset] _Splats ("Four splats (R paint, G lighter middle)", 2D) = "black" {}
        _Main ("Paint", Color) = (0.1, 0.4, 1, 1)
        _Second ("Lighter paint", Color) = (0.7, 0.9, 1, 1)
        _Which ("Which of the four", Float) = 0
        _Grow ("How far it has come out", Range(0, 1)) = 1
        _Dry ("How far it has gone", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Splats); SAMPLER(sampler_Splats);
            CBUFFER_START(UnityPerMaterial)
                half4 _Main, _Second;
                float _Which, _Grow, _Dry;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p.xyz);
                o.uv = uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 at = (float2(fmod(_Which, 2), floor(_Which / 2)) + clamp(i.uv, 0.01, 0.99)) * 0.5;
                half2 s = SAMPLE_TEXTURE2D(_Splats, sampler_Splats, at).rg;
                half cover = s.r - 0.5h - _Dry * 0.5h - step(_Grow * 0.72, length(i.uv - 0.5));
                half a = saturate(cover / max(fwidth(s.r), 0.001h) + 0.5h);
                clip(a - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));
                half3 c = lerp(_Main.rgb, _Second.rgb, saturate((s.g - 0.5h) / max(fwidth(s.g), 0.001h) + 0.5h));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
