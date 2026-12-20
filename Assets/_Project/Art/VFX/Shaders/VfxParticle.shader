// Unlit particle shader for all fight VFX. Additive or alpha blended (set by the blend enums).
// Vertex colour tints the texture. With Erode > 0, vertex alpha becomes a dissolve threshold instead of a
// plain fade, so smoke, flames and paint break up as they die rather than going transparent evenly.
Shader "ConceptHaus/VFX/Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [HDR] _Color ("Tint", Color) = (1,1,1,1)
        _NoiseTex ("Noise", 2D) = "white" {}
        _NoiseScroll ("Noise scroll (xy) tiling (zw)", Vector) = (0, 0, 1, 1)
        _NoiseStrength ("Noise strength", Range(0, 1)) = 0
        _Erode ("Erode by vertex alpha", Range(0, 1)) = 0
        _Softness ("Erode softness", Range(0.01, 1)) = 0.2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float4 _NoiseScroll;
                half _NoiseStrength;
                half _Erode;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float2 nuv = i.uv * _NoiseScroll.zw + _Time.y * _NoiseScroll.xy;
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).r;
                half mask = tex.a * lerp(1.0h, saturate(n * 1.6h), _NoiseStrength);

                half threshold = 1.0h - i.color.a;
                half eroded = saturate((mask - threshold) / _Softness);
                half alpha = lerp(mask * i.color.a, eroded, _Erode);

                half3 rgb = tex.rgb * _Color.rgb * i.color.rgb;
                return half4(rgb, saturate(alpha * _Color.a));
            }
            ENDHLSL
        }
    }
}
