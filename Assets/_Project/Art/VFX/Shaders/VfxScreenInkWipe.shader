// Full-screen paint wipe (drawn by ScreenFx): eight broad strokes of ink, one above the other, run across the picture from
// the left, a yellow lip at the front of each. They run dry at the back, hair by hair, and give the picture free again.
// _Progress is where the front is, in picture widths; _Tail how long the strokes are.
Shader "ConceptHaus/Screen/InkWipe"
{
    Properties
    {
        _MainTex ("Paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        _Color ("Ink", Color) = (0.035, 0.03, 0.06, 1)
        _Second ("Dry ink", Color) = (0.17, 0.16, 0.24, 1)
        _EdgeColor ("Front", Color) = (1, 0.78, 0.05, 1)
        _Progress ("Progress", Range(-0.3, 3)) = 0.5
        _Tail ("Length of the strokes", Range(0.05, 2)) = 0.6
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Color, _Second, _EdgeColor;
            float _Progress, _Tail;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float Rand(float n) { return frac(sin(n * 91.7) * 43758.5); }

            // one stroke: how far inside its paint the point is (below zero outside), and how far behind the front
            float2 Stroke(float2 uv, float row, float hairs, float rough)
            {
                float lag = Rand(row + 0.3) * 0.26, middle = (row + 0.5) / 8;
                float x = uv.x * 0.94 + lag;
                float y = uv.y - middle - 0.02 * sin(uv.x * 5 + row * 2.1);
                float behind = _Progress - x + (hairs - 0.5) * 0.05 - y * y * 9; // round at the front
                float left = _Tail * (0.8 + 0.3 * Rand(row + 7.7)) - behind + (hairs - 0.5) * 0.5;
                float side = 0.088 - abs(y) + (rough - 0.5) * 0.022;
                return float2(min(min(behind, left * 0.5), side), behind);
            }

            half4 frag(v2f i) : SV_Target
            {
                half hairs = tex2D(_MainTex, i.uv * float2(0.9, 3.4)).r;
                half3 marks = tex2D(_MainTex, i.uv * float2(2.2, 1.6)).rgb;
                float here = floor(i.uv.y * 8);
                float2 s = float2(-1, 0);
                for (int k = -1; k <= 1; k++) // they lie over one another at their sides
                {
                    float2 t = Stroke(i.uv, here + k, hairs, marks.r);
                    if (t.x > 0 && (s.x <= 0 || t.y < s.y)) s = t;
                    else if (s.x <= 0) s.x = max(s.x, t.x);
                }
                half a = saturate(s.x / max(fwidth(s.x), 1e-4) + 0.5);
                half3 c = lerp(_Color.rgb, _Second.rgb, step(0.66, hairs) * step(0.05, s.y));
                c = lerp(c, _EdgeColor.rgb, step(s.y, 0.05 + (hairs - 0.5) * 0.05));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
