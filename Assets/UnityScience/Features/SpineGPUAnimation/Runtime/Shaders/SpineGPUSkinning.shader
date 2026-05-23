Shader "UnityScience/SpineGPUSkinning"
{
    Properties
    {
        _MainTex ("Spine Atlas", 2D) = "white" {}
        _AnimTex ("Animation Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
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
            #include "SpineGPUAnimInput.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                float4 boneWeights0 : TEXCOORD2; // UV2: boneIdx0, weight0, boneIdx1, weight1
                float4 boneWeights1 : TEXCOORD3; // UV3: boneIdx2, weight2, boneIdx3, weight3
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 skinnedPos = SpineGPUAnimate(
                    input.positionOS.xyz,
                    input.boneWeights0,
                    input.boneWeights1);

                output.positionCS = TransformObjectToHClip(skinnedPos);
                output.uv = input.uv;
                output.color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                return texColor * input.color;
            }
            ENDHLSL
        }
    }
}
