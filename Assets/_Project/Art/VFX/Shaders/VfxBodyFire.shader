// Fire on a fighter: patches of charred paint, with flames licking up out of them, that spread from the feet over the fighter's own material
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
        _Patches ("Char patches across the cloth's texture", Float) = 13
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
                float _Patches;
                half _Front, _Left;
                float _Step;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 body : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 body : TEXCOORD1; float3 posWS : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = v.uv;
                o.body = v.body;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1147)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + 1), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half high = i.body.y;
                // where the cloth is charred: round-edged patches of all sizes that stay where they are on it
                float2 at = i.uv * _Patches;
                at += (float2(Noise(at * 0.9 + 7.3), Noise(at * 0.9 + 31.7)) - 0.5) * 1.3;
                half patches = Noise(at) * 0.56 + Noise(at * 2.3 + 11.1) * 0.29 + Noise(at * 5.1 + 3.7) * 0.15;

                // flames that lick up out of them: tall in the world whichever way the limb lies, a new picture every step
                float2 air = float2(i.posWS.x, i.posWS.y - _Step * 0.045);
                air.x += (Noise(air * float2(5, 4)) - 0.5) * 0.09;
                half lick = Noise(air * float2(30, 7)) * 0.65 + Noise(air * float2(64, 17) + 5.5) * 0.35;
                half4 brush = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, float2(air.y * 1.7, i.posWS.x * 2.3));

                // it starts at the feet, and every patch grows once the fire has reached it; none on the face
                half reached = saturate((_Front - high + (lick - 0.5h) * 0.12h) * 4);
                half much = lerp(0.47h, 0.33h, smoothstep(0.02h, 0.4h, high)) * (1 - smoothstep(0.8h, 0.85h, high)) * reached * _Left;
                much *= 1 - 0.85h * smoothstep(0.55h, 0.72h, i.body.x) * step(0.3h, high); // little on the hands
                half burnt = patches - (1 - much) + (brush.r - 0.5h) * 0.05h;
                half cover = burnt + 0.062h * _Left + (lick - 0.5h) * 0.34h;
                cover = max(cover, burnt);
                cover = min(cover, much - 0.02h) - (1 - step(0.001h, _Left));
                half alpha = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
                clip(alpha - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));

                // from the outside in: red tips, orange, a yellow seam at the char, then black with embers in its cracks
                half warm = cover + (brush.r - 0.5h) * 0.05h;
                half3 c = _ColorA.rgb;
                c = warm > 0.028h ? lerp(_ColorA.rgb, _ColorB.rgb, 0.6h) : c;
                c = warm > 0.058h ? _ColorB.rgb : c;
                c = warm > 0.1h ? _ColorC.rgb : c;
                half crack = abs(Noise(at * 3.4 + 19.0) - 0.5h);
                half3 burning = lerp(_Ink.rgb, _ColorA.rgb, crack < 0.035h ? 0.9h : brush.r > 0.66h ? 0.3h : 0.06h);
                burning = lerp(burning, _ColorB.rgb, step(crack, 0.014h));
                c = burnt > 0.012h ? _ColorA.rgb : c;
                c = burnt > 0.03h ? burning : c;
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
