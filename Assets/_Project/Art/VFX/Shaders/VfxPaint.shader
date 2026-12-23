// Solid comic paint for the graffiti effects (Drive Impact strokes, splashes, drops).
// Opaque and alpha-clipped, so it writes depth: strokes really pass behind and in front of a fighter.
// Meshes come from ArtSource/Blender/vfx/drive_impact.py, which describes the UV sets:
//   uv0 along the stroke / across the brush   uv1 appearance delay / colour zone   uv2 length in metres / random
// Flying drops (_Fly = 1) keep their launch velocity in uv0 and uv2.x instead.
//
// _Head and _Tail paint a stroke on and wipe it off along its length, _Erode eats holes through it along the
// bristles, and _Boil changes the ragged edge in steps so a held drawing stays alive. VfxPaintPart sets them.
Shader "ConceptHaus/VFX/Paint"
{
    Properties
    {
        _MaskTex ("Paint mask (R bristles, G blotches, B dots)", 2D) = "gray" {}
        _ColorA ("Main paint", Color) = (0.1, 0.4, 1, 1)
        _ColorB ("Second paint", Color) = (0.9, 0.97, 1, 1)
        _ColorC ("Accent paint", Color) = (1, 0.85, 0.1, 1)
        _Ink ("Shadow and ink", Color) = (0.02, 0.04, 0.15, 1)
        _Bright ("Brightness", Range(0, 3)) = 1
        _Dry ("Dry brush at the ends", Range(0, 1)) = 0.6
        _EdgeWear ("Ragged sides", Range(0, 1)) = 0.35
        _Streaks ("Accent streaks", Range(0, 1)) = 0.35
        _Shade ("Shadow amount", Range(0, 1)) = 0.45
        _InkEdge ("Ink line in torn edges", Range(0, 0.3)) = 0.07
        _Outline ("Outline width (m)", Range(0, 0.05)) = 0.012
        _MaskScale ("Bristle tiles per metre (x) across (y)", Vector) = (0.3, 0.55, 0, 0)
        _Fly ("Flying drops", Float) = 0
        _Gravity ("Drop gravity", Float) = 7
        _Drag ("Drop drag", Float) = 4
        [HideInInspector] _Head ("Head", Float) = 1
        [HideInInspector] _Tail ("Tail", Float) = 0
        [HideInInspector] _Erode ("Erode", Float) = 0
        [HideInInspector] _Boil ("Boil", Float) = 0
        [HideInInspector] _Age ("Age", Float) = 0
        [HideInInspector] _Stagger ("Stagger", Float) = 0.5
        [HideInInspector] _InkOnly ("Ink only", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);

    CBUFFER_START(UnityPerMaterial)
        half4 _ColorA, _ColorB, _ColorC, _Ink;
        float4 _MaskScale;
        half _Bright, _Dry, _EdgeWear, _Streaks, _Shade, _InkEdge;
        float _Outline, _Fly, _Gravity, _Drag;
        float _Head, _Tail, _Erode, _Boil, _Age, _Stagger, _InkOnly;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION; float3 normalOS : NORMAL;
        float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2;
    };
    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float4 paint : TEXCOORD0;   // along, across, delay, zone
        float3 normalWS : TEXCOORD1;
        float2 piece : TEXCOORD2;   // length, random
    };

    Varyings Paint(Attributes v, float grow)
    {
        Varyings o;
        float3 p = v.positionOS.xyz;
        if (_Fly > 0.5)
        {
            // thrown from the origin: air drag first, then gravity; shrinks to nothing near the end
            float age = max(0, _Age - v.uv1.x * 0.05);
            float reach = (1 - exp(-_Drag * age)) / _Drag;
            float size = saturate(age * 40) * saturate((1 - _Erode) * 1.6 - v.uv2.y * 0.6);
            p = p * size + float3(v.uv0.x, v.uv0.y, v.uv2.x) * reach - float3(0, 0.5 * _Gravity * age * age, 0);
            o.paint = float4(0.5, 0.5, 0, v.uv1.y);
        }
        else o.paint = float4(v.uv0, v.uv1);
        float3 n = TransformObjectToWorldNormal(v.normalOS);
        float3 w = TransformObjectToWorld(p) + n * grow;
        o.positionCS = TransformWorldToHClip(w);
        o.normalWS = n;
        o.piece = v.uv2;
        return o;
    }

    // How far inside the paint this point is; below zero there is none. Sets the mask for colouring.
    half Cover(Varyings i, out half3 mask)
    {
        float2 uv = float2(i.paint.x * i.piece.x * _MaskScale.x, i.paint.y * _MaskScale.y) + i.piece.y * float2(3.7, 7.3) + _Boil * float2(0.37, 0.61);
        mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv).rgb;
        if (_Fly > 0.5) return 1;
        float u = i.paint.x;
        float show = (_Head * (1 + _Stagger) - i.paint.z * _Stagger);
        float hide = (_Tail * (1 + _Stagger) - i.paint.z * _Stagger);
        half ragged = (mask.r - 0.5h) * 0.35h;
        half c = min(show * 1.2 - u - 0.1 + ragged, u - hide * 1.2 + 0.1 + ragged);
        c = lerp(c, 1, step(0.999, _Head) * step(_Tail, 0.001));
        half end = 1 - smoothstep(0, 0.3, min(u, 1 - u));
        half side = 1 - smoothstep(0, 0.16, min(i.paint.y, 1 - i.paint.y));
        half wear = saturate(_Erode + end * _Dry + side * _EdgeWear);
        half body = lerp(mask.r, mask.g, 0.35h);
        return min(c * 3, body - wear * 1.02h + 0.02h);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Paint"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v) { return Paint(v, 0); }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 mask;
                half cover = Cover(i, mask);
                clip(cover);
                half3 n = normalize(i.normalWS) * (front ? 1 : -1);
                half zone = i.paint.w;
                half3 col = zone > 0.75h ? _ColorC.rgb : zone > 0.25h ? _ColorB.rgb : _ColorA.rgb;
                half3 other = zone > 0.75h ? _ColorB.rgb : zone > 0.25h ? _ColorA.rgb : _ColorB.rgb;

                // three flat tones; the brush pattern breaks the line between them
                half light = dot(n, normalize(half3(-0.25h, 0.8h, -0.55h))) + (mask.r - 0.5h) * 0.5h;
                half3 lit = lerp(col, _ColorC.rgb, step(1 - _Streaks * 0.22h, mask.r) * step(zone, 0.75h));
                lit = lerp(lit, other, step(0.5h, mask.b) * 0.9h);
                lit = lerp(lit, lerp(col, half3(1, 1, 1), 0.45h), step(0.93h, light));
                half3 deep = lerp(col, _Ink.rgb, 0.72h);
                half3 c = lit;
                c = lerp(c, deep, step(light, _Shade * 1.3h - 0.45h));
                c = lerp(c, _Ink.rgb, step(light, _Shade * 1.3h - 0.85h));
                c = lerp(c, _Ink.rgb, step(cover, _InkEdge) * (_Fly < 0.5));
                c = lerp(c, _Ink.rgb, _InkOnly);
                return half4(c * _Bright, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v) { return Paint(v, _Outline); }

            half4 frag(Varyings i) : SV_Target
            {
                half3 mask;
                clip(Cover(i, mask));
                return half4(_Ink.rgb * _Bright, 1);
            }
            ENDHLSL
        }
    }
}
