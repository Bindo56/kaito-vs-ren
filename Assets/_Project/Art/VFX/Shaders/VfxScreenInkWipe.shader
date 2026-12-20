// Full-screen ink brush band for the round-start wipe (drawn by ScreenFx). T_InkWipe: R = ink coverage,
// G = when the sweep reaches the pixel. The band runs from _Progress (leading edge) back by _Tail.
Shader "ConceptHaus/Screen/InkWipe"
{
    Properties
    {
        _MainTex ("Ink wipe (R coverage, G sweep)", 2D) = "black" {}
        [HDR] _Color ("Ink colour", Color) = (0.45, 0.15, 0.9, 1)
        [HDR] _EdgeColor ("Leading edge colour", Color) = (1, 0.6, 1, 1)
        _Progress ("Progress", Range(-0.3, 1.6)) = 0.5
        _Tail ("Tail length", Range(0.05, 1)) = 0.45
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
            half4 _Color, _EdgeColor;
            float _Progress, _Tail;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            half4 frag(v2f i) : SV_Target
            {
                half2 t = tex2D(_MainTex, i.uv).rg;
                float behind = _Progress - t.g;                       // > 0 once the sweep has passed
                half head = saturate(behind * 30.0);
                half tail = saturate(1.0 - behind / _Tail);
                half edge = saturate(1.0 - behind * 18.0) * head;
                half a = t.r * head * tail;
                half3 rgb = lerp(_Color.rgb, _EdgeColor.rgb, edge);
                return half4(rgb, saturate(a * _Color.a));
            }
            ENDHLSL
        }
    }
}
