// The Gem Details Panel's glass: the shop behind it, blurred, tinted by the Image colour.
// Reads URP's Opaque Texture (GemDetailsView turns it on for the camera while the panel shows).
// Image colour rgb = tint, _TintAmount = how much tint covers the blur; alpha = sprite shape x
// Image alpha, so a CanvasGroup fade still fades the whole panel.
Shader "JewelryShop/GemPanelGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _TintAmount ("Tint Amount", Range(0, 1)) = 0.6
        _BlurRadius ("Blur Radius (screen UV)", Range(0, 0.05)) = 0.015

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Pass
        {
            Name "GemPanelGlass"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest [unity_GUIZTestMode]
            ColorMask [_ColorMask]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _TintAmount;
                float _BlurRadius;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPos = ComputeScreenPos(output.positionHCS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            // Two rings of 6 taps plus the centre, the outer ring turned half a step.
            static const float2 Taps[13] =
            {
                float2(0, 0),
                float2(0.5, 0), float2(0.25, 0.433), float2(-0.25, 0.433),
                float2(-0.5, 0), float2(-0.25, -0.433), float2(0.25, -0.433),
                float2(0.866, 0.5), float2(0, 1), float2(-0.866, 0.5),
                float2(-0.866, -0.5), float2(0, -1), float2(0.866, -0.5),
            };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                half3 blur = 0;
                [unroll] for (int i = 0; i < 13; i++)
                    blur += SampleSceneColor(screenUV + Taps[i] * _BlurRadius);
                blur /= 13.0;
                half shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                return half4(lerp(blur, input.color.rgb, _TintAmount), shape * input.color.a);
            }
            ENDHLSL
        }
    }
}
