// Paint that has landed on a fighter: opaque blots over the fighter's own material (added as an extra material by
// FighterTint). Placed with the outfit's own UVs so it sticks to the cloth, thickest on the upper body through
// the UV2 body gradient (y: 0 at the soles, 1 at the top of the head). _Amount 1 is fresh paint, 0 none.
Shader "ConceptHaus/VFX/BodyPaint"
{
    Properties
    {
        _MaskTex ("Paint mask (R bristles, G blotches, B dots)", 2D) = "gray" {}
        _ColorA ("Main paint", Color) = (0.1, 0.4, 1, 1)
        _ColorB ("Second paint", Color) = (0.9, 0.97, 1, 1)
        _ColorC ("Accent paint", Color) = (1, 0.85, 0.1, 1)
        _Ink ("Ink edge", Color) = (0.02, 0.04, 0.15, 1)
        _Tiling ("Mask tiling", Float) = 1.1
        _From ("Side it came from (world x, -1 or 1)", Float) = 1
        _Amount ("Amount", Range(0, 1)) = 1
        [HideInInspector] _Contact ("Contact point (world xyz), how far the paint has run (w, m)", Vector) = (0, 0, 0, 100)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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

            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB, _ColorC, _Ink;
                float _Tiling, _From;
                half _Amount;
                float4 _Contact;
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

            // step(edge, x) with a one pixel soft line
            half Line(half edge, half x) { return saturate((x - edge) / max(fwidth(x), 0.0001h) + 0.5h); }

            half4 frag(Varyings i) : SV_Target
            {
                half3 a = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv).rgb;
                half3 b = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv * 0.61 + 0.37).rgb;
                half3 n = normalize(i.normalWS);
                // thickest on the chest and on the side that was hit, little on the legs, next to none on the face and hair
                half where_ = smoothstep(0.25h, 0.7h, i.body.y) * (1 - smoothstep(0.76h, 0.82h, i.body.y)) * (0.55h + 0.45h * n.x * _From);
                half cover = max(a.g, a.b * 0.9h) + (a.r - 0.5h) * 0.12h - (1 - _Amount * lerp(0.1h, 0.58h, where_));
                cover -= smoothstep(0.8h, 0.86h, i.body.y) * 0.5h; // the face stays readable
                cover -= max(0, distance(i.posWS, _Contact.xyz) - _Contact.w) * 3; // still running out from the contact
                half alpha = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
                clip(alpha - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));
                half3 c = lerp(lerp(_ColorC.rgb, _ColorA.rgb, Line(0.1h, b.g)), _ColorB.rgb, Line(0.74h, b.g));
                half light = dot(n, normalize(half3(-0.25h, 0.8h, -0.55h)));
                c = lerp(c, lerp(c, _Ink.rgb, 0.6h), 1 - Line(-0.05h, light));
                c = lerp(c, _Ink.rgb, 1 - Line(0.025h, cover));
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
