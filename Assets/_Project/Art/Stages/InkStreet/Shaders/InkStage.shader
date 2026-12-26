// The black and white ink street. Everything is drawn on paper: screen dots for light grey, hatching for darker grey, solid ink
// for black, red signs, and pen lines around things. It draws its own lines and tone in one pass, from the depth and normals
// that URP has already drawn before (the ambient occlusion asks for them). Only the street does this, so fighters and paint stay as they are;
// they get a clear paper rim and a dark outline from the street behind them.
//
// The meshes come from ArtSource/Blender/stage. Vertex colour: r how much it moves, g its phase, b its kind of motion or its frame,
// a the number of its material (a line is drawn between two numbers; whatever is not street has none).
Shader "ConceptHaus/Stage/Ink"
{
    Properties
    {
        [NoScaleOffset] _Art ("Drawn picture", 2D) = "white" {}
        [NoScaleOffset] _Paper ("Paper (R grain, G ink wash, B pen pressure)", 2D) = "gray" {}
        _Lift ("Brightness of the picture", Range(0.5, 2)) = 1
        [Enum(Street, 0, Crowd, 1, Flyers, 2, Sky, 3)] _Kind ("What it is", Float) = 0
        _PaperColor ("Paper", Color) = (0.957, 0.937, 0.894, 1)
        _InkColor ("Ink", Color) = (0.078, 0.071, 0.098, 1)
        _DotColor ("Dots", Color) = (0.553, 0.541, 0.576, 1)
        _RedColor ("Red", Color) = (0.867, 0.106, 0.133, 1)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "InkMotion.hlsl"
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" }

        Pass
        {
            Name "Ink"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "InkLook.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            struct Seen { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; half number : TEXCOORD1; };

            Seen vert(Attributes v)
            {
                Seen o;
                float3 p = v.positionOS.xyz, n = v.normalOS;
                Move(p, n, v.marks, v.uv1, v.uv2);
                o.positionCS = TransformObjectToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(n);
                o.number = v.marks.a;
                return o;
            }

            half4 frag(Seen i, bool front : SV_IsFrontFace) : SV_Target
            {
                return half4(normalize(i.normalWS) * (front ? 1 : -1), i.number);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 vert(Attributes v) : SV_POSITION
            {
                float3 p = v.positionOS.xyz, n = v.normalOS;
                Move(p, n, v.marks, v.uv1, v.uv2);
                float3 w = TransformObjectToWorld(p);
                n = TransformObjectToWorldNormal(n);
                float4 at = TransformWorldToHClip(ApplyShadowBias(w, dot(n, _LightDirection) < 0 ? -n : n, _LightDirection));
                return ApplyShadowClamping(at);
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
