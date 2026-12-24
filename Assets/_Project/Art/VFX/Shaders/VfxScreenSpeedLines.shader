// Full-screen radial speed lines for the super backdrop (drawn by ScreenFx). Two copies at different
// rotations swap a few times a second so the lines flicker like hand-drawn frames.
Shader "ConceptHaus/Screen/SpeedLines"
{
    Properties
    {
        _MainTex ("Speed lines", 2D) = "black" {}
        [HDR] _Color ("Colour", Color) = (1, 0.85, 0.2, 1)
        _Aspect ("Screen aspect (w/h)", Float) = 1.777
        _Frame ("Flicker frame", Float) = 0
        [HideInInspector] _Stencil ("Stencil", Float) = 0
        [HideInInspector] _StencilComp ("Stencil comparison", Float) = 8
        [HideInInspector] _StencilReadMask ("Stencil read mask", Float) = 255
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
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
            half4 _Color;
            float _Aspect, _Frame;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            half4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(_Aspect, 1.0) * 0.62;      // fill the screen, lines reach the corners
                float ang = frac(_Frame * 0.6180339) * 6.2831853;
                float s = sin(ang), c = cos(ang);
                p = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                half a = tex2D(_MainTex, p + 0.5).a;
                return half4(_Color.rgb, saturate(a * _Color.a));
            }
            ENDHLSL
        }
    }
}
