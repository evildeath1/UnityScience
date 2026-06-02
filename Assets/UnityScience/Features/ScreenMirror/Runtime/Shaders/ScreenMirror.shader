Shader "UnityScience/ScreenMirror"
{
    Properties
    {
        _UVOffset        ("UV Offset (screen-space)", Vector) = (0,0,0,0)
        _FlipBlend       ("Flip Blend (0 direct / 1 mirror)", Range(0,1)) = 0
        _DistortStrength ("Distort Strength", Float) = 0
        _FlowSpeed       ("Flow Speed (uv/s)", Vector) = (0,0,0,0)
        _NormalMap       ("Flow Normal Map", 2D) = "bump" {}
        _NormalTiling    ("Normal Tiling", Vector) = (1,1,0,0)
        _Tint            ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Transparent"
            "Queue"          = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector"= "True"
        }

        Pass
        {
            Name "ScreenMirror"
            // 自定义 LightMode：URP 2D Renderer 主光照 Pass 不识别此标签，故不会绘制镜面，
            // 抓屏阶段拿到的是无镜面的干净场景；镜面由 ScreenMirrorDrawPass 在抓屏后单独绘制（避免自照反馈）。
            Tags { "LightMode" = "ScreenMirror" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 全局抓屏纹理（由 ScreenMirrorCapturePass 注入）
            TEXTURE2D(_ScreenMirrorTex);
            SAMPLER(sampler_ScreenMirrorTex);
            float4 _ScreenMirrorTexelSize;   // 全局：xy=1/宽高，zw=宽高

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            // 逐物体参数（MaterialPropertyBlock 覆盖）
            CBUFFER_START(UnityPerMaterial)
                float4 _UVOffset;
                float  _FlipBlend;
                float  _DistortStrength;
                float4 _FlowSpeed;
                float4 _NormalTiling;
                float4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
                float2 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.screenPos  = ComputeScreenPos(o.positionCS);
                o.uv         = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 屏幕空间 UV（透视除法）
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // 法线贴图流动扭曲
                float2 nuv = i.uv * _NormalTiling.xy + _Time.y * _FlowSpeed.xy;
                float3 nrm = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nuv));
                screenUV += nrm.xy * _DistortStrength * _ScreenMirrorTexelSize.xy;

                // 手动 UV 偏移
                screenUV += _UVOffset.xy;

                // 直采 vs 水平翻转，按 FlipBlend 插值
                float2 directUV = screenUV;
                float2 flipUV   = float2(1.0 - screenUV.x, screenUV.y);
                half4 colD = SAMPLE_TEXTURE2D(_ScreenMirrorTex, sampler_ScreenMirrorTex, directUV);
                half4 colF = SAMPLE_TEXTURE2D(_ScreenMirrorTex, sampler_ScreenMirrorTex, flipUV);
                half4 col  = lerp(colD, colF, _FlipBlend);

                col *= _Tint;
                return col;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
