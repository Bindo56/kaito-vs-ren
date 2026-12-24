// Solid comic paint for the graffiti effects (Drive Impact strokes, splashes, drops).
// Opaque and alpha-clipped, so it writes depth: strokes really pass behind and in front of a fighter.
// Meshes come from ArtSource/Blender/vfx/drive_impact.py, which describes the UV sets:
//   uv0 along the stroke / across the brush   uv1 appearance delay / colour zone   uv2 length in metres / random
// Flying drops (_Fly = 1) keep their launch velocity in uv0 and uv2.x instead.
//
// _Head and _Tail paint a stroke on and wipe it off along its length, _Erode eats holes through it along the
// bristles, and _Boil changes the ragged edge in steps so a held drawing stays alive. VfxPaintPart sets them.
// Torn edges are smoothed with alpha-to-coverage, so they need MSAA on the camera; without it they are cut hard.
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
        _Dots ("Spray dots", Range(0, 1)) = 0
        [Toggle] _NoAccent ("Leave the accent layer out", Float) = 0
        _Rough ("Broken line between the tones", Range(0, 1)) = 0.2
        _Mute ("Muted colours", Range(0, 1)) = 0
        _Fly ("Flying drops", Float) = 0
        _Gravity ("Drop gravity", Float) = 7
        _Drag ("Drop drag", Float) = 4
        _Unlit ("Kept bright under a darkened picture (64) or not (0)", Float) = 0
        [Toggle(_ALONG_PATH)] _AlongPath ("Bent along a way through the world (VfxTrail)", Float) = 0
        [HideInInspector] _OutlineCull ("Outline cull (off along a way)", Float) = 1
        [HideInInspector] _Head ("Head", Float) = 1
        [HideInInspector] _Tail ("Tail", Float) = 0
        [HideInInspector] _Erode ("Erode", Float) = 0
        [HideInInspector] _Boil ("Boil", Float) = 0
        [HideInInspector] _Age ("Age", Float) = 0
        [HideInInspector] _Stagger ("Stagger", Float) = 0.5
        [HideInInspector] _InkOnly ("Ink only", Float) = 0
        [HideInInspector] _Density ("Share of the drops shown", Float) = 1
        [HideInInspector] _Clear ("Kept clear: world centre xy, radii zw", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Pin ("Point it hangs on (world xyz), on (w)", Vector) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);

    CBUFFER_START(UnityPerMaterial)
        half4 _ColorA, _ColorB, _ColorC, _Ink;
        float4 _MaskScale;
        float4 _Clear, _Pin;
        half _Bright, _Dry, _EdgeWear, _Streaks, _Shade, _InkEdge, _Dots, _Rough, _Mute;
        float _Outline, _Fly, _Gravity, _Drag, _Unlit;
        float _Head, _Tail, _Erode, _Boil, _Age, _Stagger, _InkOnly, _Density, _NoAccent, _AlongPath;
    CBUFFER_END
    #include "VfxPath.hlsl"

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
        float3 posWS : TEXCOORD3;
    };

    Varyings Paint(Attributes v, float grow)
    {
        Varyings o;
        float3 p = v.positionOS.xyz;
        float fall = 0; // straight down, however the part is turned
        if (_Fly > 0.5)
        {
            // thrown from the origin: air drag first, then gravity; shrinks to nothing near the end
            float age = max(0, _Age - v.uv1.x * 0.05);
            float reach = (1 - exp(-_Drag * age)) / _Drag;
            float size = saturate(age * 40) * saturate((1 - _Erode) * 1.6 - v.uv2.y * 0.6) * step(v.uv2.y, _Density);
            p = p * size + float3(v.uv0.x, v.uv0.y, v.uv2.x) * reach;
            fall = 0.5 * _Gravity * age * age * length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
            o.paint = float4(0.5, 0.5, 0, v.uv1.y);
        }
        else o.paint = float4(v.uv0, v.uv1);
        float3 n = TransformObjectToWorldNormal(v.normalOS);
        float3 w = TransformObjectToWorld(p) + n * grow;
        w.y -= fall;
        #ifdef _ALONG_PATH
        w = p; n = v.normalOS;
        Bend(w, n);
        w += n * grow;
        #endif
        // Paint deeper than the fighter would slide off them as they move away from the middle of the picture. Pinned
        // paint is moved along with that, so it meets the fighter at the same point of the picture from everywhere.
        if (_Pin.w > 0.5) w.xy += (_Pin.xy - _WorldSpaceCameraPos.xy) * (w.z - _Pin.z) / max(0.5, _Pin.z - _WorldSpaceCameraPos.z);
        o.positionCS = TransformWorldToHClip(w);
        o.posWS = w;
        o.normalWS = n;
        o.piece = v.uv2;
        return o;
    }

    // How far inside the paint this point is; below zero there is none. Sets the mask for colouring, and how torn
    // the paint is here (0 solid, 1 ragged end), which is where streaks and ink lines may show.
    half Cover(Varyings i, out half3 mask, out half torn)
    {
        float2 uv = float2(i.paint.x * i.piece.x * _MaskScale.x, i.paint.y * _MaskScale.y) + i.piece.y * float2(3.7, 7.3) + _Boil * float2(0.37, 0.61);
        mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv).rgb;
        torn = 0;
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
        torn = saturate(max(end, _Erode * 2) + smoothstep(0.4h, 0.8h, u) * 0.5h);
        // it breaks into big flakes, not into hairs
        half body = lerp(mask.r, mask.g, lerp(0.35h, 0.85h, saturate(_Erode * 3)));
        half cover = min(c * 3, body - wear * 1.02h + 0.02h);
        if (_NoAccent > 0.5 && i.paint.w > 0.75) cover = -1;
        if (_Clear.z > 0)
        {
            // a gap around the fighter's silhouette, measured where the fighter stands
            float2 eye = _WorldSpaceCameraPos.xy;
            float2 seen = eye + (i.posWS.xy - eye) * (_Pin.z - _WorldSpaceCameraPos.z) / max(0.1, i.posWS.z - _WorldSpaceCameraPos.z);
            float2 d = (seen - _Clear.xy) / _Clear.zw;
            cover = min(cover, (length(d) - 1) * 1.5 + (mask.g - 0.5h) * 0.25h);
        }
        return cover;
    }

    // Coverage of a torn edge about one pixel wide; cuts hard where there is no MSAA to blend it.
    half Edge(half cover)
    {
        half a = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
        clip(a - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));
        return a;
    }

    // step(edge, x) with a one pixel soft line
    half Line(half edge, half x) { return saturate((x - edge) / max(fwidth(x), 0.0001h) + 0.5h); }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        // the mark by which the super backdrop leaves the lettering out
        Stencil { Ref [_Unlit] WriteMask 64 Pass Replace }

        Pass
        {
            Name "Paint"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma shader_feature_local _ALONG_PATH
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v) { return Paint(v, 0); }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 mask;
                half torn;
                half cover = Cover(i, mask, torn);
                half alpha = Edge(cover);
                half3 n = normalize(i.normalWS);
                #ifdef _ALONG_PATH
                n *= dot(n, GetWorldSpaceViewDir(i.posWS)) < 0 ? -1 : 1; // where the way turns back, the mesh is seen inside out
                #else
                n *= front ? 1 : -1;
                #endif
                half zone = i.paint.w;
                half3 col = zone > 0.75h ? _ColorC.rgb : zone > 0.25h ? _ColorB.rgb : _ColorA.rgb;
                half3 other = zone > 0.75h ? _ColorB.rgb : zone > 0.25h ? _ColorA.rgb : _ColorB.rgb;

                // three flat tones; the brush pattern breaks the line between them
                half light = dot(n, normalize(half3(-0.25h, 0.8h, -0.55h))) + (mask.r - 0.5h) * _Rough;
                half3 lit = lerp(col, _ColorC.rgb, Line(1 - _Streaks * 0.22h, mask.r) * step(0.3h, torn) * step(0.001h, _Streaks) * step(zone, 0.75h));
                lit = lerp(lit, other, Line(0.5h, mask.b) * _Dots);
                lit = lerp(lit, lerp(col, half3(1, 1, 1), 0.45h), Line(0.93h, light));
                half3 deep = lerp(col, _Ink.rgb, 0.72h);
                half3 c = lit;
                c = lerp(c, deep, 1 - Line(_Shade * 1.3h - 0.45h, light));
                c = lerp(c, _Ink.rgb, 1 - Line(_Shade * 1.3h - 0.85h, light));
                c = lerp(c, _Ink.rgb, (1 - Line(_InkEdge, cover)) * (_Fly < 0.5 && torn > 0.15h));
                c = lerp(c, _Ink.rgb, _InkOnly);
                c = lerp(c, dot(c, half3(0.2126h, 0.7152h, 0.0722h)), _Mute);
                return half4(c * _Bright, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull [_OutlineCull]
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma shader_feature_local _ALONG_PATH
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v) { return Paint(v, _Outline); }

            half4 frag(Varyings i) : SV_Target
            {
                #ifdef _ALONG_PATH
                clip(-dot(i.normalWS, GetWorldSpaceViewDir(i.posWS))); // only the far side, whichever way round the mesh is
                #endif
                half3 mask;
                half torn;
                half alpha = Edge(Cover(i, mask, torn));
                return half4(_Ink.rgb * _Bright, alpha);
            }
            ENDHLSL
        }
    }
}
