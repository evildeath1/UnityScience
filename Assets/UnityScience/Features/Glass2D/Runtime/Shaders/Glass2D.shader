Shader "UnityScience/Glass2D"
{
    Properties
    {
        _FrostStrength    ("Frost Strength", Range(0,1)) = 0
        _DistortStrength  ("Distort Strength", Float) = 0
        _FlowSpeed        ("Flow Speed (uv/s)", Vector) = (0,0,0,0)
        _NormalMap        ("Refraction Normal Map", 2D) = "bump" {}
        _NormalTiling     ("Normal Tiling", Vector) = (1,1,0,0)
        _Tint             ("Tint (RGB) / Opacity (A)", Color) = (1,1,1,1)
        _EdgeGlowColor    ("Edge Glow Color", Color) = (1,1,1,1)
        _EdgeGlowWidth    ("Edge Glow Width", Range(0,0.5)) = 0
        _EdgeGlowIntensity("Edge Glow Intensity", Float) = 0
        _GlossColor       ("Gloss Color", Color) = (1,1,1,1)
        _GlossWidth       ("Gloss Width", Float) = 0
        _GlossSpeed       ("Gloss Speed", Float) = 0
        _CrackMap         ("Crack Map (RG=normal,B=mask)", 2D) = "black" {}
        _CrackIntensity   ("Crack Intensity", Range(0,1)) = 0
        _CrackDistort     ("Crack Distort", Float) = 0
        _CrackTint        ("Crack Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "RenderType"      = "Transparent"
            "Queue"           = "Transparent"
            "RenderPipeline"  = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Glass2D"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 全局抓屏纹理（由 Glass2DCapturePass 注入）
            TEXTURE2D(_Glass2DTex);       SAMPLER(sampler_Glass2DTex);
            TEXTURE2D(_Glass2DBlurTex);   SAMPLER(sampler_Glass2DBlurTex);
            float4 _Glass2DTexelSize;     // xy=1/宽高, zw=宽高
            float4 _Glass2DBlurTexelSize; // 模糊纹理 texel size（由 CapturePass 注入，预留给基于 texel 的模糊采样）

            TEXTURE2D(_NormalMap);        SAMPLER(sampler_NormalMap);
            TEXTURE2D(_CrackMap);         SAMPLER(sampler_CrackMap);

            // 逐物体参数（MaterialPropertyBlock 覆盖）
            CBUFFER_START(UnityPerMaterial)
                float  _FrostStrength;
                float  _DistortStrength;
                float4 _FlowSpeed;
                float4 _NormalTiling;
                float4 _Tint;
                float4 _EdgeGlowColor;
                float  _EdgeGlowWidth;
                float  _EdgeGlowIntensity;
                float4 _GlossColor;
                float  _GlossWidth;
                float  _GlossSpeed;
                float  _CrackIntensity;
                float  _CrackDistort;
                float4 _CrackTint;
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

                // 折射：法线流动扭曲
                float2 nuv = i.uv * _NormalTiling.xy + _Time.y * _FlowSpeed.xy;
                float3 nrm = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nuv));
                screenUV += nrm.xy * _DistortStrength * _Glass2DTexelSize.xy;

                // 裂纹：局部法线扭曲 + 遮罩
                half4 crack = SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, i.uv);
                float crackMask = crack.b * _CrackIntensity;
                float2 crackN = crack.rg * 2.0 - 1.0;
                screenUV += crackN * _CrackDistort * crackMask * _Glass2DTexelSize.xy;

                // 锐 + 模糊，按 frost 插值
                half4 colSharp = SAMPLE_TEXTURE2D(_Glass2DTex, sampler_Glass2DTex, screenUV);
                half4 colBlur  = SAMPLE_TEXTURE2D(_Glass2DBlurTex, sampler_Glass2DBlurTex, screenUV);
                half3 col = lerp(colSharp.rgb, colBlur.rgb, saturate(_FrostStrength));

                // 染色 + 不透明度
                col *= _Tint.rgb;
                float alpha = _Tint.a;

                // 边缘高光：UV 到四边最近距离（2D 平面用距边近似菲涅尔）
                float edgeDist = min(min(i.uv.x, 1.0 - i.uv.x), min(i.uv.y, 1.0 - i.uv.y));
                float edge = 1.0 - smoothstep(0.0, max(_EdgeGlowWidth, 1e-4), edgeDist);
                col += _EdgeGlowColor.rgb * edge * _EdgeGlowIntensity;

                // 斜向流动反光条
                float diag = frac((i.uv.x + i.uv.y) * 0.5 - _Time.y * _GlossSpeed);
                float band = (_GlossWidth > 0.0) ? (1.0 - smoothstep(0.0, _GlossWidth, abs(diag - 0.5))) : 0.0;
                col += _GlossColor.rgb * band;

                // 裂纹亮线（裂纹处更实）
                col += _CrackTint.rgb * crackMask;
                alpha = max(alpha, crackMask);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
