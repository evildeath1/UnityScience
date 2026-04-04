Shader "UnityScience/SDFFrameBlend"
{
    Properties
    {
        _MainTex ("Color Sprite Sheet", 2D) = "white" {}
        _SDFTex  ("SDF Sprite Sheet", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SDFFrameBlendInput.hlsl"
            #include "SDFFrameBlend.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uvA : TEXCOORD0;
                float2 uvB : TEXCOORD1;
                float  frameLerp : TEXCOORD2;
                float  sdfThreshold : TEXCOORD3;
                float  sdfSoftness : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_SDFTex);
            SAMPLER(sampler_SDFTex);

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                float4 uvA_OS = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _FrameA_UVOffsetScale);
                float4 uvB_OS = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _FrameB_UVOffsetScale);

                output.uvA = input.uv * uvA_OS.zw + uvA_OS.xy;
                output.uvB = input.uv * uvB_OS.zw + uvB_OS.xy;
                output.frameLerp = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _FrameLerp);
                output.sdfThreshold = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _SDFThreshold);
                output.sdfSoftness = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _SDFSoftness);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return SDFFrameBlendColor(
                    _MainTex, sampler_MainTex,
                    _SDFTex, sampler_SDFTex,
                    input.uvA, input.uvB,
                    input.frameLerp,
                    input.sdfThreshold,
                    input.sdfSoftness);
            }
            ENDHLSL
        }
    }
}
