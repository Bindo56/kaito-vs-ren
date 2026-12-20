// Overlay drawn on top of a fighter's own material (added as an extra material on the body renderers).
// Two parts in one premultiplied pass:
//   fill: an alpha-blended colour wash over the whole body (Burnout grey-out)
//   rim:  an additive fresnel glow with scrolling noise flicker (super aura, burn)
// _Weight fades the whole overlay in and out; it is driven per fighter by FighterTint.
Shader "ConceptHaus/VFX/BodyTint"
{
    Properties
    {
        [HDR] _Color ("Rim colour", Color) = (2, 0.8, 0.2, 1)
        _RimPower ("Rim power", Range(0.5, 8)) = 2.5
        _Rim ("Rim strength", Range(0, 4)) = 1
        _FillColor ("Fill colour", Color) = (0.45, 0.48, 0.55, 1)
        _Fill ("Fill amount", Range(0, 1)) = 0
        _NoiseTex ("Flicker noise", 2D) = "white" {}
        _NoiseScroll ("Noise scroll (xy) world tiling (zw)", Vector) = (0, -1.5, 2, 2)
        _NoiseAmount ("Noise amount", Range(0, 1)) = 0.5
        _Weight ("Weight", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _RimPower;
                half _Rim;
                half4 _FillColor;
                half _Fill;
                float4 _NoiseTex_ST;
                float4 _NoiseScroll;
                half _NoiseAmount;
                half _Weight;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float3 posWS : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                o.posWS = posWS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half ndv = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS))));
                half rim = pow(1.0h - ndv, _RimPower) * _Rim;
                float2 nuv = float2(i.posWS.x + i.posWS.z, i.posWS.y) * _NoiseScroll.zw + _Time.y * _NoiseScroll.xy;
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).r;
                rim *= lerp(1.0h, n * 1.8h, _NoiseAmount);
                half fillA = saturate(_Fill * _Weight);
                half3 rgb = _FillColor.rgb * fillA + _Color.rgb * rim * _Weight;
                return half4(rgb, fillA);
            }
            ENDHLSL
        }
    }
}
