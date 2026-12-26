// Overlay drawn on top of a fighter's own material (added as an extra material on the body renderers).
// Two parts, both flat paint with hard, bristly borders, so the fighter's own colours are never washed over:
//   rim:     a brushed line round the body, redrawn ten times a second
//   patches: torn patches of paint on the cloth, for the share _Fill of it; none on the face and the hands
// _Weight fades the whole overlay in and out; it is driven per fighter by FighterTint.
// Sweep: on the modular fighter every mesh (skin and each clothing piece) carries UV2, a body-space gradient
// (y: 0 at the soles, 1 at the top of the head; x: 0 at the chest and spine, 1 at the finger and toe tips).
// The overlay only covers the part of the body where dot(uv2, _SweepDir) < _Sweep, with a bright band at the
// front, so a look can climb from the feet or run out from the chest. _Sweep >= 1.2 covers everything.
Shader "ConceptHaus/VFX/BodyTint"
{
    Properties
    {
        [HDR] _Color ("Rim colour", Color) = (1, 0.6, 0.1, 1)
        _RimPower ("Rim power", Range(0.5, 8)) = 2.5
        _Rim ("Rim strength", Range(0, 4)) = 1
        _FillColor ("Patch colour", Color) = (0.45, 0.48, 0.55, 1)
        _FillInk ("Patch border", Color) = (0.05, 0.05, 0.08, 1)
        _Fill ("Share of the cloth under patches", Range(0, 1)) = 0
        _PaintTex ("Paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        _NoiseScroll ("Bristles run (xy) world tiling (zw)", Vector) = (0, -1.5, 2, 2)
        _NoiseAmount ("How torn the rim is", Range(0, 1)) = 0.5
        _Weight ("Weight", Range(0, 1)) = 1
        _Sweep ("Sweep front (UV2)", Range(-0.2, 1.2)) = 1.2
        _SweepDir ("Sweep axis (UV2 xy weights)", Vector) = (0, 1, 0, 0)
        [HDR] _SweepEdgeColor ("Sweep front colour", Color) = (3, 1.5, 0.5, 1)
        _SweepEdge ("Sweep front width", Range(0, 0.2)) = 0.05
        [HideInInspector] _Clock ("Seconds for the drawings of the rim (FighterTint)", Float) = 0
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

            TEXTURE2D(_PaintTex); SAMPLER(sampler_PaintTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _RimPower;
                half _Rim;
                half4 _FillColor, _FillInk;
                half _Fill;
                float4 _NoiseScroll;
                half _NoiseAmount;
                float _Clock;
                half _Weight;
                half _Sweep;
                float4 _SweepDir;
                half4 _SweepEdgeColor;
                half _SweepEdge;
                float4 _ArmFrom, _ArmTo;
                half4 _ArmColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float3 posWS : TEXCOORD2; float gradient : TEXCOORD3; float4 cloth : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                o.posWS = posWS;
                o.gradient = dot(v.uv2, _SweepDir.xy);
                o.cloth = float4(v.uv, v.uv2);
                return o;
            }

            // step(edge, x) with a one pixel soft line
            half Line(half edge, half x) { return saturate((x - edge) / max(fwidth(x), 0.0001h) + 0.5h); }

            half4 frag(Varyings i) : SV_Target
            {
                half ndv = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS))));
                float drawing = floor(_Clock * 10);
                float2 nuv = float2(i.posWS.x + i.posWS.z, i.posWS.y) * _NoiseScroll.zw * 0.5 + drawing * 0.1 * _NoiseScroll.xy + float2(drawing * 0.37, 0);
                half3 marks = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, nuv).rgb;
                half3 cloth = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.cloth.xy * 0.8).rgb;

                // on the skin and the cloth behind the front of the sweep, whose border is torn as well
                half torn = i.gradient + (marks.r - 0.5h) * 0.16h;
                half behind = _Sweep >= 1.15h ? 1 : 1 - Line(_Sweep, torn);
                half front = _Sweep < 1.15h ? behind * Line(_Sweep - _SweepEdge, torn) * (1 - smoothstep(0.8h, 0.84h, i.cloth.w)) : 0; // never over the face

                // the rim: its place is where the smooth one was half as bright; the outer half is the lighter tone
                half edge = 1 - ndv + (marks.r - 0.5h) * 0.34h * _NoiseAmount - (1 - _Weight) * 0.5h;
                half place = pow(0.5h, 1 / _RimPower);
                half rim = Line(place, edge) * step(0.01h, _Rim) * behind;
                half3 rimColor = lerp(_Color.rgb * 0.62h, _Color.rgb, Line(place + 0.07h, edge));

                // patches of a fixed share of the cloth; they grow and dry with the weight
                half share = _Fill * _Weight * (1 - smoothstep(0.8h, 0.84h, i.cloth.w)) * (1 - smoothstep(0.84h, 0.88h, i.cloth.z));
                half patchy = share - cloth.g + (cloth.r - 0.5h) * 0.05h;
                half covered = Line(0, patchy) * step(0.001h, share) * behind;
                half3 patch = lerp(_FillInk.rgb, lerp(_FillColor.rgb * 0.6h, _FillColor.rgb, Line(0.4h, cloth.r)), Line(0.03h, patchy));
                patch = lerp(patch, _FillInk.rgb, Line(0.55h, cloth.b) * 0.7h);

                half4 c = half4(patch, 1) * covered;
                c = lerp(c, half4(rimColor, 1), rim);
                c = lerp(c, half4(_SweepEdgeColor.rgb, 1), front * step(0.01h, dot(_SweepEdgeColor.rgb, 1)));

                // a clean line along the striking arm
                float3 arm = _ArmTo.xyz - _ArmFrom.xyz;
                float along = saturate(dot(i.posWS - _ArmFrom.xyz, arm) / max(dot(arm, arm), 1e-4));
                half onArm = step(distance(i.posWS, _ArmFrom.xyz + arm * along), 0.15) * step(0.32, along) * Line(0.6h, 1 - ndv) * step(0.01h, dot(_ArmColor.rgb, 1));
                c = lerp(c, half4(_ArmColor.rgb, 1), onArm);
                return c;
            }
            ENDHLSL
        }
    }
}
