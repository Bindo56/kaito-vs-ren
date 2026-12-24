// The paint round the picture while a super takes its breath (drawn by ScreenFx): brush marks set down at the border and
// pulled in towards the middle, in the fighter's two colours and ink. The middle, where the fighters are, stays free. A new
// drawing a few times a second.
Shader "ConceptHaus/Screen/SpeedLines"
{
    Properties
    {
        _MainTex ("Paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        _Color ("Main", Color) = (1, 0.3, 0.02, 1)
        _Second ("Second", Color) = (1, 0.7, 0.05, 1)
        _Ink ("Ink", Color) = (0.05, 0.01, 0.03, 1)
        _Aspect ("Screen aspect (w/h)", Float) = 1.777
        _Frame ("Drawing", Float) = 0
        _Amount ("How far they reach in (0..1)", Range(0, 1)) = 1
        [HideInInspector] _Stencil ("Stencil", Float) = 0
        [HideInInspector] _StencilComp ("Stencil comparison", Float) = 8
        [HideInInspector] _StencilReadMask ("Stencil read mask", Float) = 255
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Stencil { Ref [_Stencil] Comp [_StencilComp] ReadMask [_StencilReadMask] }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Color, _Second, _Ink;
            float _Aspect, _Frame, _Amount;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float Rand(float n) { return frac(sin(n * 91.7 + _Frame * 3.1) * 43758.5); }

            // brush marks side by side round the middle; x: inside (above zero), y: which one, z: across it (-1..1)
            float3 Ring(float turn, float r, float count, float first, float nearest, float seed)
            {
                float at = turn * count + seed * 3.7, n = floor(at);
                float who = fmod(n + count * 8, count) + seed * 40;
                float wide = 0.2 + 0.26 * Rand(who + 1.3), across = (at - n - 0.5 - (Rand(who + 5) - 0.5) * 0.3);
                float tip = nearest + (first - nearest) * Rand(who + 9.1) + (1 - _Amount) * 0.5;
                float along = r - tip;
                float body = wide * saturate(along * 2.6 + 0.12) - abs(across);
                return float3(min(body, along), who, across / wide);
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(_Aspect, 1);
                float2 q = abs(i.uv - 0.5) * 2, q2 = q * q;
                float r = sqrt(sqrt(dot(q2, q2))), turn = atan2(p.y, p.x) / 6.2831853 + 0.5;
                half hairs = tex2Dgrad(_MainTex, float2(r * 0.8, turn * 9), ddx(p) * 0.5, ddy(p) * 0.5).r; // no seam where the turn starts over
                half rough = tex2D(_MainTex, p * 1.7).g;
                half4 c = 0;
                float3 back = Ring(turn, r, 19, 1.02, 0.74, 0.2), mid = Ring(turn, r, 27, 1.04, 0.78, 0.6);
                float torn = (hairs - 0.5) * 0.14 - step(rough, 0.12) * 0.1;
                if (back.x + torn > 0) c = half4(_Ink.rgb, 1);
                if (mid.x + torn > 0)
                {
                    half3 paint = Rand(mid.y + 21) > 0.55 ? _Second.rgb : _Color.rgb;
                    c = half4(mid.x + torn < 0.03 || hairs < 0.26 ? _Ink.rgb : paint, 1);
                }
                return c;
            }
            ENDHLSL
        }
    }
}
