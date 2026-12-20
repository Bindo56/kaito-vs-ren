// Fresnel energy shell (Drive Parry barrier and similar). Bright at the silhouette, almost clear facing the
// camera, with a scrolling hex pattern that only shows near the rim. _Intensity is driven per instance.
Shader "ConceptHaus/VFX/Shell"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.3, 2, 0.9, 1)
        _Power ("Rim power", Range(0.5, 8)) = 2.5
        _Intensity ("Intensity", Range(0, 4)) = 1
        _HexTex ("Pattern", 2D) = "black" {}
        _HexScroll ("Pattern scroll (xy) tiling (zw)", Vector) = (0, 0.15, 6, 3)
        _HexStrength ("Pattern strength", Range(0, 2)) = 0.6
        _Base ("Front fill", Range(0, 1)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_HexTex); SAMPLER(sampler_HexTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Power;
                half _Intensity;
                float4 _HexScroll;
                half _HexStrength;
                half _Base;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half ndv = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS))));
                half rim = pow(1.0h - ndv, _Power);
                half hex = SAMPLE_TEXTURE2D(_HexTex, sampler_HexTex, i.uv * _HexScroll.zw + _Time.y * _HexScroll.xy).r;
                half a = (_Base + rim + hex * _HexStrength * (rim + 0.15h)) * _Intensity;
                return half4(_Color.rgb, saturate(a * _Color.a));
            }
            ENDHLSL
        }
    }
}
