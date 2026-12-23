// Mesh particles of the painted fire: embers, paint flakes and scorch marks. The particle's colour is the paint; its
// alpha is how much of the piece is left (it burns away in torn patches). Ink shows at the edges of solid pieces.
Shader "ConceptHaus/VFX/Ember"
{
    Properties
    {
        _PaintTex ("Fire paint (R height, G blotches, B hatching)", 2D) = "gray" {}
        _Ink ("Ink", Color) = (0.09, 0.01, 0.03, 1)
        _Rim ("Ink at the edge", Range(0, 1)) = 0.5
        _Tile ("Paint tiles per metre", Float) = 1.5
        _Marks ("Brush marks", Range(0, 1)) = 0.5
        _Lift ("Draw over the floor", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On
            Offset [_Lift], [_Lift]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_PaintTex); SAMPLER(sampler_PaintTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Ink;
                half _Rim, _Marks;
                float _Tile, _Lift;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 posWS : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = v.uv * _Tile;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 marks = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, i.uv).rgb;
                half cover = marks.g + marks.r * 0.3h - (1 - i.color.a) * 1.35h;
                half a = saturate(cover / max(fwidth(cover), 0.0001h) + 0.5h);
                clip(a - (_AlphaToMaskAvailable > 0 ? 0.01h : 0.5h));
                half facing = abs(dot(normalize(i.normalWS), normalize(GetWorldSpaceViewDir(i.posWS))));
                half3 c = lerp(i.color.rgb, _Ink.rgb, step(marks.r, 0.42h) * _Marks);
                c = lerp(c, _Ink.rgb, step(facing, _Rim));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
