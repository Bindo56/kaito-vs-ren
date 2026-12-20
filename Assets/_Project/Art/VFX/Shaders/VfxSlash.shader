// Swept arc for uppercuts, spinning kicks and heel kicks. The mesh runs uv.x from the start of the swing (0)
// to the end (1) and uv.y from the inner edge (0) to the outer edge (1). _Progress is the head of the swing;
// everything behind it within _Length is drawn, fading and breaking up towards the tail.
Shader "ConceptHaus/VFX/Slash"
{
    Properties
    {
        _MainTex ("Profile (across)", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "white" {}
        [HDR] _Color ("Body colour", Color) = (0.4, 0.7, 2, 1)
        [HDR] _EdgeColor ("Edge colour", Color) = (2, 2, 2, 1)
        _Progress ("Head position", Range(0, 2)) = 1
        _Length ("Tail length", Range(0.05, 1.5)) = 0.6
        _Fade ("Fade", Range(0, 1)) = 1
        _NoiseScroll ("Noise scroll (xy) tiling (zw)", Vector) = (-2, 0, 3, 1)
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                half _Progress;
                half _Length;
                half _Fade;
                float4 _NoiseScroll;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half behind = _Progress - i.uv.x;               // > 0 means the head has passed this point
                half head = smoothstep(0.0h, 0.04h, behind);    // soft leading edge
                half along = saturate(behind / _Length);        // 0 at the head, 1 at the end of the tail

                half profile = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(0.5, i.uv.y)).a;
                float2 nuv = i.uv * _NoiseScroll.zw + _Time.y * _NoiseScroll.xy;
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).r;

                // Break the tail up: the further from the head, the more noise eats it.
                half body = saturate((profile * (0.55h + n) - along * 0.9h) / 0.25h);
                half alpha = body * head * (1.0h - along * along) * _Fade;

                half3 rgb = lerp(_Color.rgb, _EdgeColor.rgb, saturate(i.uv.y * i.uv.y * (1.0h - along)));
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
