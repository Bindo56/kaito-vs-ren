// Painted fire: the colour runs from smoke and ink over red and orange to a white heart, in flat brushed tones.
// Opaque and alpha-clipped like VfxPaint.shader, so flames really pass behind and in front of a fighter, and driven by
// the same VfxPaintPart. Meshes come from ArtSource/Blender/vfx/fire.py, which describes the UV sets:
//   uv0 along the flow / across it, metres   uv1 distance from the source / heat   uv2 depth layer / random
//
// How hot a point looks is the tongue's own heat, more where it faces the camera and less towards its outline, moved
// about by the brush marks. Each tone therefore has a torn, bristly border that follows the flame.
Shader "ConceptHaus/VFX/Fire"
{
    Properties
    {
        _PaintTex ("Fire paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        [Normal] _SlopeTex ("Fire paint slope", 2D) = "bump" {}
        _ColorA ("Main: red", Color) = (1, 0.16, 0.01, 1)
        _ColorB ("Second: orange", Color) = (1, 0.56, 0, 1)
        _ColorC ("Accent: yellow", Color) = (1, 0.93, 0.12, 1)
        _Ink ("Smoke and ink", Color) = (0.09, 0.01, 0.03, 1)
        _White ("Heart", Color) = (1, 0.99, 0.86, 1)
        _Tile ("Paint tiles per metre (along, across)", Vector) = (1.5, 2.1, 0, 0)
        _Flow ("Paint runs along the flame (m/s)", Float) = 0.9
        _Heat ("Heat added", Range(-0.5, 0.5)) = 0
        _Round ("Hotter in the middle of a tongue", Range(0, 1)) = 0.42
        _Brush ("Brush marks in the heat", Range(0, 1)) = 0.26
        _Hairs ("Bristle marks in the hot paint", Range(0, 1)) = 0.34
        _Relief ("Thickness of the paint", Range(0, 3)) = 1.2
        _Hatch ("Pen hatching in the dark", Range(0, 1)) = 0.8
        _Dry ("Dry brush at the cool tips", Range(0, 1)) = 0.4
        _Outline ("Outline width (m)", Range(0, 0.05)) = 0.007
        _Bright ("Brightness", Range(0, 3)) = 1
        [Toggle] _Cool ("Ki: from the main paint over the second one to white, without the accent", Float) = 0
        [Toggle(_ALONG_PATH)] _AlongPath ("Bent along a way through the world (VfxTrail)", Float) = 0
        [HideInInspector] _OutlineCull ("Outline cull (off along a way)", Float) = 1
        [HideInInspector] _Head ("Head", Float) = 1
        [HideInInspector] _Tail ("Tail", Float) = 0
        [HideInInspector] _Erode ("Erode", Float) = 0
        [HideInInspector] _Boil ("Boil", Float) = 0
        [HideInInspector] _Age ("Age", Float) = 0
        [HideInInspector] _InkOnly ("Ink only", Float) = 0
        [HideInInspector] _Pin ("Point it hangs on (world xyz), on (w)", Vector) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_PaintTex); SAMPLER(sampler_PaintTex);
    TEXTURE2D(_SlopeTex); SAMPLER(sampler_SlopeTex);

    CBUFFER_START(UnityPerMaterial)
        half4 _ColorA, _ColorB, _ColorC, _Ink, _White;
        float4 _Tile, _Pin;
        half _Cool, _Heat, _Round, _Brush, _Hairs, _Relief, _Hatch, _Dry, _Bright;
        float _Flow, _Outline, _Head, _Tail, _Erode, _Boil, _Age, _InkOnly, _AlongPath;
    CBUFFER_END

    #ifdef _ALONG_PATH
    #define PATH_POINTS 32
    float4 _Path[PATH_POINTS]; // from the limb back, evenly spaced, world; w: the depth the limb was really at
    float4 _PathHow;           // metres between them, breadth, facing, and how it stands: 0 across the way, 1 upright, 2 upright whichever way it turns, 3 flat on the floor

    // The mesh lies along x, its head at 0 and the rest behind it (x < 0). Its depth stays the depth of the world, so what is
    // modelled at the back is at the back wherever the way goes.
    void Bend(inout float3 p, inout float3 n)
    {
        float s = -p.x / _PathHow.x;
        float k = clamp(s, 0, PATH_POINTS - 1.001);
        int i = (int)k;
        float f = k - i;
        float3 a = _Path[i].xyz, b = _Path[i + 1].xyz, before = _Path[max(0, i - 1)].xyz, after = _Path[min(PATH_POINTS - 1, i + 2)].xyz;
        float3 back = lerp(b - before, after - a, f);
        back /= max(length(back), 1e-4);
        float3 fore = -back, deep = float3(0, 0, 1);
        float3 up = _PathHow.w > 0.5 ? float3(0, 1, 0) : float3(-fore.y, fore.x, 0) * _PathHow.z;
        if (_PathHow.w > 1.5)
        {
            float3 side = cross(float3(0, 1, 0), fore);
            side /= max(length(side), 1e-4);
            up = _PathHow.w > 2.5 ? side : cross(fore, side);
            deep = _PathHow.w > 2.5 ? float3(0, 0.15, 0) : side;
        }
        up /= max(length(up), 1e-4);
        float real = lerp(_Path[i].w, _Path[i + 1].w, f);
        float3 on = lerp(a, b, f);
        on.xy += (on.xy - _WorldSpaceCameraPos.xy) * (on.z - real) / max(0.5, real - _WorldSpaceCameraPos.z); // pushed back, yet seen at the same place
        p = on + back * (s - k) * _PathHow.x + (up * p.y + deep * p.z) * _PathHow.y;
        n = normalize(fore * n.x + up * n.y + deep * n.z);
    }
    #endif

    struct Attributes
    {
        float4 positionOS : POSITION; float3 normalOS : NORMAL;
        float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2;
    };
    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float4 paint : TEXCOORD0;   // paint texture uv, distance from the source, heat
        float3 normalWS : TEXCOORD1;
        float3 posWS : TEXCOORD2;
    };

    Varyings Flame(Attributes v, float grow)
    {
        Varyings o;
        float3 n = TransformObjectToWorldNormal(v.normalOS);
        float2 uv = float2(v.uv0.x - floor(_Age * 20) / 20 * _Flow, v.uv0.y) * _Tile.xy + v.uv2.x * float2(0.37, 0.21);
        float3 w = TransformObjectToWorld(v.positionOS.xyz);
        #ifdef _ALONG_PATH
        w = v.positionOS.xyz; n = v.normalOS;
        Bend(w, n);
        #endif
        // the pen presses harder in some places
        w += n * grow * (0.55 + 0.9 * frac(sin(dot(floor(v.uv0 * 14), float2(12.99, 78.23))) * 43758.5));
        if (_Pin.w > 0.5) w.xy += (_Pin.xy - _WorldSpaceCameraPos.xy) * (w.z - _Pin.z) / max(0.5, _Pin.z - _WorldSpaceCameraPos.z); // see VfxPaint.shader
        o.positionCS = TransformWorldToHClip(w);
        o.posWS = w;
        o.normalWS = n;
        o.paint = float4(uv, v.uv1);
        return o;
    }

    half4 Marks(Varyings i) { return SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.paint.xy); }

    // How far inside the paint this point is; below zero there is none.
    half Cover(Varyings i, half4 marks)
    {
        half shown = min((_Head * 1.25h - i.paint.z) * 4 + (marks.r - 0.5h), (i.paint.z - _Tail * 1.25h) * 4 + 0.6h + (marks.r - 0.5h));
        shown = lerp(shown, 1, step(0.999, _Head) * step(_Tail, 0.001));
        half dry = saturate((0.2h - i.paint.w) * 6) * _Dry;
        // burns out along the bristles first and then in patches, the cool ends before the hot heart
        half patches = _Cool > 0.5h ? SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.posWS.xy * float2(1.1, 1.3)).g : marks.g; // ki breaks into drops
        half left = lerp(_Cool > 0.5h ? patches : marks.r, patches, saturate(_Erode * 2.5h)) + (i.paint.w - 0.4h) * 0.4h * step(0.001h, _Erode);
        return min(shown, left - dry * 0.5h - _Erode * 1.25h + 0.04h);
    }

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

        Pass
        {
            Name "Fire"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma shader_feature_local _ALONG_PATH
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v) { return Flame(v, 0); }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 marks = Marks(i);
                half cover = Cover(i, marks);
                half alpha = Edge(cover);

                // the brushed relief, laid out along the flow by the way the texture runs over the surface
                half3 n = normalize(i.normalWS);
                #ifdef _ALONG_PATH
                n *= dot(n, GetWorldSpaceViewDir(i.posWS)) < 0 ? -1 : 1; // where the way turns back, the mesh is seen inside out
                #else
                n *= front ? 1 : -1;
                #endif
                float3 px = ddx(i.posWS), py = ddy(i.posWS);
                float2 ux = ddx(i.paint.xy), uy = ddy(i.paint.xy);
                float3 t = cross(py, n) * ux.x + cross(n, px) * uy.x, b = cross(py, n) * ux.y + cross(n, px) * uy.y;
                float scale = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
                half2 slope = UnpackNormal(SAMPLE_TEXTURE2D(_SlopeTex, sampler_SlopeTex, i.paint.xy)).xy * _Relief;
                half3 bumped = normalize(n + (half3)(t * scale) * slope.x + (half3)(b * scale) * slope.y);

                half3 view = normalize(GetWorldSpaceViewDir(i.posWS));
                half facing = saturate(dot(n, view));
                half light = dot(bumped, normalize(half3(-0.3h, 0.75h, -0.6h)));

                half heat = i.paint.w + _Heat * smoothstep(0.1h, 0.4h, i.paint.w) + (facing > 0.66h ? facing - 0.66h : (facing - 0.66h) * 0.45h) * _Round * smoothstep(0, 0.25h, i.paint.w)
                    + ((marks.r - 0.5h) * _Brush + (marks.g - 0.5h) * _Brush * 0.45h) * (0.35h + 0.65h * smoothstep(0, 0.3h, i.paint.w)) - _Erode * 0.35h;

                // long bristle marks inside the hot paint
                half hairs = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.paint.xy * float2(0.55, 2.6) + 0.31).r;
                heat += (hairs - 0.5h) * _Hairs * smoothstep(0.3h, 0.6h, i.paint.w);

                half3 second = lerp(_ColorB.rgb, lerp(_ColorA.rgb, _ColorB.rgb, 0.5h) * half3(0.3h, 1, 1), _Cool), third = lerp(_ColorC.rgb, _ColorB.rgb, _Cool);
                half3 deep = lerp(_Ink.rgb, _ColorA.rgb, 0.42h), smoke = lerp(_Ink.rgb, _ColorA.rgb, 0.1h);
                half3 flame = lerp(_ColorA.rgb, second, 0.45h);
                const half T1 = 0.07h, T2 = 0.2h, T3 = 0.36h, T4 = 0.48h, T5 = 0.62h, T6 = 0.78h, T7 = 0.94h;
                half3 c = _Ink.rgb;
                c = lerp(c, smoke, Line(T1, heat));
                c = lerp(c, deep, Line(T2, heat));
                c = lerp(c, _ColorA.rgb, Line(T3, heat));
                c = lerp(c, flame, Line(T4, heat));
                c = lerp(c, second, Line(T5, heat));
                c = lerp(c, third, Line(T6, heat));
                c = lerp(c, _White.rgb, Line(T7, heat));

                // a thin brush line just inside two of the borders
                half border = min(abs(heat - T3 - 0.012h), abs(heat - T5 - 0.012h));
                c = lerp(c, lerp(_Ink.rgb, _ColorA.rgb, heat > 0.5h ? 0.85h : 0.55h), (1 - Line(0.011h, border)) * step(0.35h, marks.g));

                // and orange ones round the white heart, so that it is drawn as well
                half heart = min(abs(heat - T7 - 0.015h), abs(heat - T6 - 0.09h));
                c = lerp(c, lerp(second, third, 0.25h), (1 - Line(0.009h, heart)) * step(0.45h, marks.g));

                // light on thick paint: a stroke of the next tone, and shade with pen hatching in it
                half cool = 1 - smoothstep(0.5h, 0.75h, heat);
                half3 raised = heat < T3 ? lerp(c, _ColorA.rgb, 0.5h) : heat < T5 ? second : heat < T6 ? third : _White.rgb;
                c = lerp(c, raised, Line(0.86h, light + (hairs - 0.5h) * 0.34h) * step(T1, heat) * 0.8h);
                half shade = 1 - Line(0.02h, light + (marks.r - 0.5h) * 0.15h);
                c = lerp(c, lerp(c, _Ink.rgb, 0.45h), shade * cool);
                c = lerp(c, lerp(c, _Ink.rgb, 0.75h), Line(0.5h, marks.b) * _Hatch * cool * (1 - Line(0.32h, light)) * step(T2, heat));

                // burning paper: a bright rim where it is being eaten away, ink outside it
                half burn = step(0.001h, _Erode);
                c = lerp(c, second, (1 - Line(0.1h, cover)) * burn);
                c = lerp(c, _Ink.rgb, (1 - Line(0.045h, cover)) * max(burn, step(i.paint.w, 0.3h)));
                c = lerp(c, _Ink.rgb, _InkOnly);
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

            Varyings vert(Attributes v) { return Flame(v, _Outline); }

            half4 frag(Varyings i) : SV_Target
            {
                #ifdef _ALONG_PATH
                clip(-dot(i.normalWS, GetWorldSpaceViewDir(i.posWS))); // only the far side, whichever way round the mesh is
                #endif
                half alpha = Edge(Cover(i, Marks(i)));
                return half4(_Ink.rgb * _Bright, alpha);
            }
            ENDHLSL
        }
    }
}
