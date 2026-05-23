Shader "UnityScience/Light2DComposite"
{
    Properties
    {
        // _MainTex 由 cmd.Blit(src, dst, mat) 在 source 侧自动绑定（cameraColor）。
        _MainTex   ("Camera Color", 2D) = "white" {}
        _LightRT   ("Light RT", 2D)    = "white" {}
        _ShadowRT  ("Shadow RT", 2D)   = "black" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Blit 时 source 直接作为输入，输出整页覆盖到 dst（temp / cameraColor），无需 blend
        Blend Off
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
            TEXTURE2D(_LightRT);   SAMPLER(sampler_LightRT);
            TEXTURE2D(_ShadowRT);  SAMPLER(sampler_ShadowRT);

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
                half3 src    = SAMPLE_TEXTURE2D(_MainTex,  sampler_MainTex,  input.uv).rgb;
                half3 light  = SAMPLE_TEXTURE2D(_LightRT,  sampler_LightRT,  input.uv).rgb;
                half4 shadow = SAMPLE_TEXTURE2D(_ShadowRT, sampler_ShadowRT, input.uv);

                // 不透明已渲染到 cameraColor（src），先乘 lightRT 得到「被光照亮的场景」，
                // 再用 shadowRT.a 作为遮罩 lerp 到 shadowColor，实现「阴影区显示绝对覆盖色」。
                half3 lit   = src * light;
                half3 final = lerp(lit, shadow.rgb, shadow.a);
                return half4(final, 1.0);
            }
            ENDHLSL
        }
    }
}
