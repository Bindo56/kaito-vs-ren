// Ki on a fighter: patches of wet blue paint on the cloth with bright lines that crackle between them. Worn as an extra
// material by FighterTint like VfxBodyFire.shader, with the same controls, but it runs out from the chest (UV2 x: 0 at the
// chest, 1 at the hands and feet). It leaves the face and most of the cloth free.
Shader "ConceptHaus/VFX/BodyKi"
{
    Properties
    {
        _PaintTex ("Paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        _ColorA ("Main: blue", Color) = (0.03, 0.3, 1, 1)
        _ColorB ("Second: pale", Color) = (0.72, 0.93, 1, 1)
        _ColorC ("Accent (not used)", Color) = (1, 0.84, 0.05, 1)
        _Ink ("Ink", Color) = (0.02, 0.03, 0.14, 1)
        _Patches ("Patches across the cloth's texture", Float) = 10
        _Lines ("Crackling lines per metre", Float) = 5
        _Front ("How far it has run out (0..1.2)", Range(-0.2, 1.3)) = 1.2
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
                float _Patches, _Lines;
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
                half shown = 1 - smoothstep(0.8h, 0.85h, i.body.y);                    // none on the face
                shown *= 1 - smoothstep(0.84h, 0.88h, i.body.x);                       // nor on the hands and feet
                half reached = saturate((_Front - i.body.x) * 5) * shown;

                // paint that lies on the cloth in rounded patches, less of it as it dries
                float2 at = i.uv * _Patches;
                at += (float2(Noise(at * 0.8 + 3.1), Noise(at * 0.8 + 27.9)) - 0.5) * 1.5;
                half patches = Noise(at) * 0.62 + Noise(at * 2.3 + 8.4) * 0.38;
                half brush = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.uv * 3).r;
                half paint = patches - 1 + 0.3h * reached * _Left + (brush - 0.5h) * 0.05h;

                // jagged lines, somewhere else in every drawing
                float2 air = i.posWS.xy * _Lines + float2(_Step * 3.7, _Step * 5.3);
                float2 jag = air + (float2(Noise(air * 4.1), Noise(air * 4.1 + 17.0)) - 0.5) * 0.5;
                float n = Noise(jag);
                float metres = length(fwidth(i.posWS)) + 1e-6;
                half ridge = abs(n - 0.5) / max(fwidth(n), 1e-5) * metres; // the same width everywhere
                half where = smoothstep(0.5h, 0.62h, Noise(air * 0.55 + 40.0)) * reached * step(0.05h, _Left);
                half thin = 0.011h * where;
                half spark = thin - ridge;

                half cover = max(paint, spark * 4) - (1 - step(0.001h, reached * _Left));
                half alpha = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
                clip(alpha - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));

                half3 c = paint < 0.014h ? _Ink.rgb : paint < 0.032h ? _ColorB.rgb : lerp(_ColorA.rgb, _Ink.rgb, step(brush, 0.3h) * 0.6h);
                c = spark > 0 ? (spark > 0.004h ? half3(0.97h, 1, 1) : lerp(_ColorA.rgb, _ColorB.rgb, 0.35h)) : c;
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
