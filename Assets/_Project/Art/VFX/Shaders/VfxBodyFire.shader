// Fire on a fighter: charred paint with a glowing torn edge that climbs from the feet, over the fighter's own material
// (added as an extra material by FighterTint). Placed with the UV2 body gradient (y: 0 at the soles, 1 at the top of the
// head), so it fits any body. The char lies in patches and leaves the face and most of the cloth readable.
Shader "ConceptHaus/VFX/BodyFire"
{
    Properties
    {
        _PaintTex ("Fire paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        _ColorA ("Main: red", Color) = (1, 0.16, 0.01, 1)
        _ColorB ("Second: orange", Color) = (1, 0.56, 0, 1)
        _ColorC ("Accent: yellow", Color) = (1, 0.93, 0.12, 1)
        _Ink ("Char", Color) = (0.05, 0.01, 0.02, 1)
        _Tiling ("Paint tiles over the body", Float) = 0.9
        _Front ("How far the fire has climbed (0..1.2)", Range(-0.2, 1.3)) = 1.2
        _Left ("How much of it is left", Range(0, 1)) = 1
        _Step ("Drawing", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+11" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual
            ZWrite On
            Offset -1, -1
            Cull Back
            AlphaToMask On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_PaintTex); SAMPLER(sampler_PaintTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB, _ColorC, _Ink;
                float _Tiling;
                half _Front, _Left;
                float _Step;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 body : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 body : TEXCOORD1; float3 normalWS : TEXCOORD2; float3 posWS : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = v.uv * _Tiling;
                o.body = v.body;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 cloth = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.uv).rgb;
                // flames licking up the body: the brush marks stood on end, redrawn a little higher in every picture
                half3 lick = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, float2(i.body.y * 1.5 - _Step * 0.11, i.body.x * 1.3 + i.uv.x * 0.35)).rgb;
                half3 view = normalize(GetWorldSpaceViewDir(i.posWS));
                half rim = 1 - saturate(dot(normalize(i.normalWS), view));

                half high = i.body.y;
                half much = lerp(0.36h, 0.17h, smoothstep(0.05h, 0.7h, high)) * (1 - smoothstep(0.83h, 0.87h, high)); // nothing on the face
                much *= _Left * step(high, _Front + (lick.r - 0.5h) * 0.25h);
                half front = saturate(1 - abs(high - _Front) * 9) * step(_Front, 1.1h);
                half cover = max(cloth.g * 0.75h + lick.g * 0.25h - (1 - much), lick.r * 0.6h + rim * 0.8h + front * 0.4h - 1.2h);
                cover = min(cover, much - 0.02h) * step(0.001h, _Left);
                half alpha = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
                clip(alpha - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));

                half edge = cover + (cloth.r - 0.5h) * 0.05h;
                half3 c = _Ink.rgb;
                c = lerp(c, lerp(_Ink.rgb, _ColorA.rgb, 0.55h), step(0.66h, cloth.r) * step(cloth.b, 0.5h));
                c = edge < 0.10h ? _ColorA.rgb : c;
                c = edge < 0.065h ? _ColorB.rgb : c;
                c = edge < 0.03h ? _ColorC.rgb : c;
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
