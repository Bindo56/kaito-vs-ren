// Graffiti letters of the on-screen text (PaintWord): solid letters with a chiselled face, a block behind it and an ink shell.
// One mesh holds a whole word, so the letters are told apart by what PaintWord writes into the UV sets:
//   uv0 xy place in the letter (drops: the way they fly)   zw centre of the letter in the word
//   uv1 x part: 0 face, 1 chiselled edge, 2 block, 3 ink, 4 drop, 5 ink round a drop   y height of the chisel   z random   w 1 in the other colours
// _Break takes a word apart: the letters drift off, holes eat them along the bristles and drops fly out of them.
Shader "ConceptHaus/VFX/PaintLetters"
{
    Properties
    {
        _MaskTex ("Paint mask (R bristles, G blotches, B dots)", 2D) = "gray" {}
        _Top ("Upper face", Color) = (1, 0.95, 0.6, 1)
        _Bottom ("Lower face", Color) = (1, 0.7, 0.1, 1)
        _Top2 ("Upper face of marked letters", Color) = (1, 1, 1, 1)
        _Bottom2 ("Lower face of marked letters", Color) = (1, 0.9, 0.2, 1)
        _Block ("Block", Color) = (1, 0.2, 0, 1)
        _Ink ("Ink", Color) = (0.02, 0.02, 0.05, 1)
        _MaskScale ("Bristle tiles per letter height (x along, y across)", Vector) = (0.22, 0.6, 0, 0)
        [HideInInspector] _Break ("Break-up", Float) = 0
        [HideInInspector] _Boil ("Boil", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+22" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            AlphaToMask On
            Stencil { Ref 64 WriteMask 64 Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Bottom, _Top2, _Bottom2, _Block, _Ink;
                float4 _MaskScale;
                float _Break, _Boil;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;      // place in the letter, random, break-up of this letter
                float2 part : TEXCOORD1;    // part, marked
                float3 normal : TEXCOORD2;  // as modelled: the word is squashed flat, which would turn it
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                float2 middle = v.uv0.zw;
                float rnd = v.uv1.z, part = v.uv1.x;
                float gone = saturate(_Break * 1.35 - rnd * 0.35);
                if (part > 3.5)
                {
                    // thrown out of the letters, shrinking; nothing to see while the word is whole
                    float size = saturate(_Break * 8) * saturate(1.5 - _Break * 1.5);
                    float far = 1 - (1 - _Break) * (1 - _Break);
                    p.xy = middle + (p.xy - middle) * size + v.uv0.xy * far + float2(0, -0.7) * _Break * _Break;
                }
                else if (_Break > 0)
                {
                    float s, c;
                    sincos((rnd - 0.5) * 1.1 * gone, s, c);
                    float2 d = (p.xy - middle) * (1 - 0.12 * gone);
                    float2 way = float2((frac(rnd * 7.13) - 0.5) * 0.9, frac(rnd * 3.77) * 0.5 - 0.2);
                    p.xy = middle + float2(d.x * c - d.y * s, d.x * s + d.y * c) + way * gone + float2(0, -0.35) * gone * gone;
                }
                o.positionCS = TransformObjectToHClip(p);
                o.uv = float4(v.uv0.xy, rnd, part > 3.5 ? 0 : gone);
                o.part = float2(part + v.uv1.y * 0.001, v.uv1.w);
                o.normal = v.normalOS;
                return o;
            }

            half Line(half edge, half x) { return saturate((x - edge) / max(fwidth(x), 0.0001h) + 0.5h); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv.xy * _MaskScale.xy + i.uv.z * float2(3.7, 7.3) + _Boil * float2(0.37, 0.61);
                half3 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv).rgb;
                half alpha = 1;
                if (i.uv.w > 0)
                {
                    half cover = lerp(mask.r, mask.g, 0.65h) + 0.12h - i.uv.w * 1.15h;
                    alpha = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
                    clip(alpha - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));
                }
                half part = i.part.x;
                half3 top = i.part.y > 0.5 ? _Top2.rgb : _Top.rgb, bottom = i.part.y > 0.5 ? _Bottom2.rgb : _Bottom.rgb;
                half3 n = normalize(i.normal);
                // the face is filled in two colours with a brushed edge between them
                half high = i.uv.y / 0.74h + (mask.r - 0.5h) * 0.55h;
                half3 face = lerp(bottom, top, Line(0.5h, high));
                half3 c;
                if (part < 0.5h) c = face;
                else if (part < 1.5h)
                {
                    half light = dot(n, normalize(half3(-0.55h, 0.8h, -0.1h)));
                    c = lerp(face, _Block.rgb, 0.45h);
                    c = lerp(c, face, Line(-0.15h, light));
                    c = lerp(c, lerp(top, half3(1, 1, 1), 0.75h), Line(0.3h, light));
                }
                else if (part < 2.5h)
                {
                    half light = dot(n, normalize(half3(0.9h, -0.25h, 0))) + (mask.r - 0.5h) * 0.35h;
                    c = lerp(lerp(_Block.rgb, _Ink.rgb, 0.5h), _Block.rgb, Line(0.1h, light));
                }
                else if (part < 3.5h || part > 4.5h) c = _Ink.rgb;
                else c = i.part.y > 0.5 ? _Top.rgb : _Block.rgb;
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
