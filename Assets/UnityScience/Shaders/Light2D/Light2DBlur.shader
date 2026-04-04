Shader "UnityScience/Light2DBlur"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BlurOffset ("Blur Offset", Float) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _BlurOffset;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 offset = _BlurOffset * _MainTex_TexelSize.xy;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2( offset.x,  offset.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(-offset.x,  offset.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2( offset.x, -offset.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(-offset.x, -offset.y));
                return c * 0.2;
            }
            ENDHLSL
        }
    }
}
