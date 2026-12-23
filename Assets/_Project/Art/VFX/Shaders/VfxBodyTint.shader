// Overlay drawn on top of a fighter's own material (added as an extra material on the body renderers).
// Two parts in one premultiplied pass:
//   fill: an alpha-blended colour wash over the whole body (Burnout grey-out)
//   rim:  an additive fresnel glow with scrolling noise flicker (super aura, burn)
// _Weight fades the whole overlay in and out; it is driven per fighter by FighterTint.
// Sweep: on the modular fighter every mesh (skin and each clothing piece) carries UV2, a body-space gradient
// (y: 0 at the soles, 1 at the top of the head; x: 0 at the chest and spine, 1 at the finger and toe tips).
// The overlay only covers the part of the body where dot(uv2, _SweepDir) < _Sweep, with a bright band at the
// front, so a look can climb from the feet or run out from the chest. _Sweep >= 1.2 covers everything.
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
        _Sweep ("Sweep front (UV2)", Range(-0.2, 1.2)) = 1.2
        _SweepDir ("Sweep axis (UV2 xy weights)", Vector) = (0, 1, 0, 0)
        _SweepSoftness ("Sweep softness", Range(0.001, 0.3)) = 0.06
        [HDR] _SweepEdgeColor ("Sweep front colour", Color) = (3, 1.5, 0.5, 1)
        _SweepEdge ("Sweep front width", Range(0, 0.2)) = 0.05
        [HideInInspector] _ArmFrom ("Striking arm: shoulder (world)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ArmTo ("Striking arm: fist (world)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ArmColor ("Striking arm: rim colour", Color) = (0, 0, 0, 0)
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
                half _Sweep;
                float4 _SweepDir;
                half _SweepSoftness;
                half4 _SweepEdgeColor;
                half _SweepEdge;
                float4 _ArmFrom, _ArmTo;
                half4 _ArmColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float3 posWS : TEXCOORD2; float gradient : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                o.posWS = posWS;
                o.gradient = dot(v.uv2, _SweepDir.xy);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half ndv = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS))));
                half rim = pow(1.0h - ndv, _RimPower) * _Rim;
                float2 nuv = float2(i.posWS.x + i.posWS.z, i.posWS.y) * _NoiseScroll.zw + _Time.y * _NoiseScroll.xy;
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).r;
                rim *= lerp(1.0h, n * 1.8h, _NoiseAmount);
                // sweep: covered behind the front, a glowing band right at it
                half behind = 1.0h - smoothstep(_Sweep - _SweepSoftness, _Sweep, i.gradient);
                half front = _Sweep < 1.15h ? saturate(1.0h - abs(i.gradient - _Sweep) / max(_SweepEdge, 1e-3h)) : 0.0h;
                half fillA = saturate(_Fill * _Weight * behind);
                half3 rgb = _FillColor.rgb * fillA + _Color.rgb * rim * _Weight * behind + _SweepEdgeColor.rgb * front * front * _Weight;
                // a thin clean rim along the striking arm
                float3 arm = _ArmTo.xyz - _ArmFrom.xyz;
                float along = saturate(dot(i.posWS - _ArmFrom.xyz, arm) / max(dot(arm, arm), 1e-4));
                half near = 1.0h - smoothstep(0.13h, 0.17h, (half)distance(i.posWS, _ArmFrom.xyz + arm * along));
                rgb += _ArmColor.rgb * near * smoothstep(0.25h, 0.4h, (half)along) * smoothstep(0.5h, 0.75h, 1.0h - ndv);
                return half4(rgb, fillA);
            }
            ENDHLSL
        }
    }
}
