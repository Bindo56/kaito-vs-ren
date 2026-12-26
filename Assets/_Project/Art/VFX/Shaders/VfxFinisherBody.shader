// A fighter while a finisher plays: flat inked colours, and over that from the feet up a black and white drawing, ice, or coal.
// The same look on the pieces a body breaks into, which fly by themselves, and on crystals that grow out of the floor (_Moves).
Shader "ConceptHaus/VFX/FinisherBody"
{
    Properties
    {
        _BaseMap("Own colours", 2D) = "white" {}
        _BaseColor("Own tint", Color) = (1, 1, 1, 1)
        [Enum(Colours, 0, Drawing, 1, Ice, 2, Coal, 3)] _Kind("What it turns into", Float) = 0
        _Level("Height up to which it has", Float) = -10
        _Base("Height of the feet", Float) = 0
        _Crack("Cracks in the ice", Range(0, 1)) = 0
        _Glow("Heat in the coal", Range(0, 2)) = 1
        _Line("Outline, metres", Float) = 0.011
        [Enum(No, 0, Pieces, 1, Crystals, 2)] _Moves("Moves by itself", Float) = 0
        _Clock("Seconds since the break", Float) = 0
        _Fall("Gravity of the pieces", Float) = 9.8
        _Shrink("Pieces go from, to, in seconds", Vector) = (99, 100, 0, 0)
        [Toggle] _Cut("Not there", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _Shrink;
            float _Kind, _Level, _Base, _Crack, _Glow, _Line, _Moves, _Clock, _Fall, _Cut;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float4 middle : TEXCOORD1; // of the piece, and when it lands; of a crystal its foot, and when it grows
            float4 way : TEXCOORD2;    // speed of the piece, and its own chance 0 to 1
            float4 spin : TEXCOORD3;   // axis, and radians a second
        };

        struct Varyings
        {
            float4 clip : SV_POSITION;
            float3 normal : TEXCOORD0;
            float3 world : TEXCOORD1;
            float3 still : TEXCOORD2; // where it was before it flew: the pattern stays on it
            float2 uv : TEXCOORD3;
        };

        float3 Turn(float3 v, float3 axis, float angle)
        {
            float s, c;
            sincos(angle, s, c);
            return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
        }

        Varyings Place(Attributes i, float outline)
        {
            Varyings o;
            float3 at = TransformObjectToWorld(i.position.xyz), n = TransformObjectToWorldNormal(i.normal);
            o.still = at;
            if (_Moves > 1.5)
            {
                float t = saturate((_Clock - i.middle.w) / 0.16);
                float grown = t <= 0.0 ? 0.0 : 1.0 + 1.9 * pow(t - 1.0, 3.0) + 0.9 * pow(t - 1.0, 2.0); // past its height, and back
                at = i.middle.xyz + (at - i.middle.xyz) * grown;
            }
            else if (_Moves > 0.5)
            {
                float t = max(0.0, min(_Clock, i.middle.w));
                float left = 1.0 - smoothstep(_Shrink.x, _Shrink.y, _Clock + (i.way.w - 0.5) * (_Shrink.y - _Shrink.x) * 0.8);
                at = i.middle.xyz + Turn(at - i.middle.xyz, i.spin.xyz, i.spin.w * t) * left + i.way.xyz * t + float3(0.0, -0.5 * _Fall * t * t, 0.0);
                n = Turn(n, i.spin.xyz, i.spin.w * t);
                outline *= left;
            }
            at += n * outline;
            o.world = at;
            o.normal = n;
            o.uv = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            o.clip = _Cut > 0.5 ? float4(2, 2, 2, 1) : TransformWorldToHClip(at);
            return o;
        }

        float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float3 Hash3(float3 p)
        {
            p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
            return frac(sin(p) * 43758.5453);
        }
        float Noise(float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }
        // A cell's own number and the distance to its border.
        void Cells(float3 x, out float3 id, out float edge)
        {
            float3 b = floor(x);
            float nearest = 9.0, next = 9.0;
            id = 0.0;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++)
            {
                float3 g = b + float3(i, j, k);
                float d = distance(x, g + Hash3(g));
                if (d < nearest) { next = nearest; nearest = d; id = Hash3(g + 7.0); }
                else if (d < next) next = d;
            }
            edge = next - nearest;
        }

        static const float3 Light = normalize(float3(-0.35, 0.75, -0.55));
        static const half3 Ink = half3(0.05, 0.05, 0.06);

        half3 Colours(half3 own, half lit, half rim, float2 pixel)
        {
            half top = max(own.r, max(own.g, own.b)) + 0.001;
            half3 hue = own / top;
            half full = 1.0 - min(own.r, min(own.g, own.b)) / top;
            hue = lerp(hue, saturate(lerp(dot(hue, 0.333).xxx, hue, 1.35)), step(0.25, full));
            half value = top > 0.62 ? 0.97 : top > 0.3 ? 0.8 : top > 0.12 ? 0.5 : 0.13;
            half shade = saturate(lit * 0.5 + 0.5);
            half3 c = hue * value;
            half3 dark = lerp(c * 0.55, c * 0.55 * half3(0.8, 0.85, 1.15), 0.6);
            if (shade <= 0.5) c = shade > 0.32 ? lerp(c, dark, step(0.45, frac((pixel.x + pixel.y) / 8.0))) : dark;
            if (shade > 0.985 && value > 0.4) c = lerp(c, 1.0, 0.22);
            return lerp(Ink, c, smoothstep(0.2, 0.26, rim));
        }

        half3 Drawing(half3 own, half lit, half rim, float2 pixel)
        {
            half one = step(0.5, frac((pixel.x + pixel.y) / 9.0)), two = step(0.5, frac((pixel.x - pixel.y) / 9.0));
            half dark = (1.0 - saturate(lit * 0.8 + 0.35)) * 0.75 + (1.0 - saturate(dot(own, half3(0.3, 0.6, 0.1)) * 1.9)) * 0.4;
            half3 c = half3(0.95, 0.93, 0.88);
            if (dark > 0.42) c = lerp(Ink, c, one);
            if (dark > 0.62) c = lerp(Ink, c, two * one);
            if (dark > 0.82) c = Ink;
            return lerp(Ink, c, smoothstep(0.16, 0.24, rim));
        }

        half3 Ice(float3 at, float3 n, half rim)
        {
            float3 id, big;
            float edge, wide;
            Cells(at * 7.0, id, edge);
            half l = dot(normalize(n + (id - 0.5) * 1.1), Light);
            half3 c = l > 0.72 ? half3(0.97, 1, 1) : l > 0.3 ? half3(0.66, 0.9, 1) : l > -0.1 ? half3(0.33, 0.7, 0.98) : half3(0.13, 0.42, 0.85);
            c = lerp(half3(0.9, 0.98, 1), c, smoothstep(0.02, 0.05, edge));
            if (_Crack > 0.0)
            {
                Cells(at * 3.1 + 3.0, big, wide);
                c = lerp(half3(0.02, 0.06, 0.2), c, smoothstep(0.02, 0.045, wide / max(_Crack, 0.01)));
            }
            return lerp(half3(0.04, 0.12, 0.36), c, smoothstep(0.14, 0.2, rim));
        }

        half3 Coal(float3 at, half lit, half rim)
        {
            float k = Noise(at * 6.0) * 0.72 + Noise(at * 19.0) * 0.28;
            half vein = smoothstep(0.055, 0.0, abs(k - 0.5)) * smoothstep(0.36, 0.56, Noise(at * 3.1 + 5.0)); // here and there
            half3 c = lit > 0.35 ? half3(0.05, 0.045, 0.05) : half3(0.012, 0.01, 0.014);
            c = lerp(c, vein > 0.62 ? half3(1.0, 0.62, 0.08) : half3(1.0, 0.16, 0.01), step(0.22, vein) * saturate(_Glow));
            return c + half3(1, 0.32, 0.04) * (step(0.72, 1.0 - rim) * 0.55 * _Glow);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Varyings Vert(Attributes i) { return Place(i, 0.0); }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float3 n = normalize(i.normal), eye = normalize(_WorldSpaceCameraPos - i.world);
                half lit = dot(n, Light), facing = dot(n, eye), rim = abs(facing);
                // the inside of a piece is as solid as its outside
                bool inside = _Moves > 0.5 && facing < 0.0;
                if (inside) { n = -n; lit = -lit; }
                float3 at = i.still - float3(0.0, _Base, 0.0);
                half3 c = Colours(own, lit, rim, i.clip.xy);
                if (_Kind > 0.5)
                {
                    float over = at.y + (Noise(at * 7.0) - 0.5) * 0.35 - _Level;
                    if (over < 0.0) c = _Kind < 1.5 ? Drawing(own, lit, rim, i.clip.xy) : _Kind < 2.5 ? Ice(at, n, rim) : Coal(at, lit, rim);
                    half3 border = _Kind < 1.5 ? Ink : _Kind < 2.5 ? half3(1, 1, 1) : half3(1, 0.62, 0.12);
                    c = lerp(c, border, smoothstep(0.035, 0.02, abs(over)));
                }
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Line"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Varyings Vert(Attributes i) { return Place(i, _Line); }
            half4 Frag(Varyings i) : SV_Target { return half4(0.04, 0.04, 0.05, 1.0); }
            ENDHLSL
        }

        Pass
        {
            Name "Shadow"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Varyings Vert(Attributes i) { return Place(i, 0.0); }
            half4 Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
