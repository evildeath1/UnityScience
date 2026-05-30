Shader "UnityScience/RainGround"
{
    // 世界空间地面涟漪/积水：贴在俯视地面 Quad 上的普通 URP 透明物体材质。
    // 涟漪强度由全局 _GlobalRainIntensity 驱动（RainWeatherController 用 Shader.SetGlobalFloat 推），
    // 其余参数由 RainGroundSurface 的 MaterialPropertyBlock 推。
    Properties
    {
        _RippleTiling   ("Ripple Tiling", Vector) = (1, 1, 0, 0)
        _RippleSpeed    ("Ripple Speed", Float) = 1.2
        _RippleStrength ("Ripple Strength", Float) = 0.4
        _RippleFreq     ("Ripple Freq", Float) = 18
        _PuddleTint     ("Puddle Tint", Color) = (0.2, 0.25, 0.3, 0.6)
        _WetGloss       ("Wet Gloss", Float) = 0.5
        _NoiseTex       ("Noise", 2D) = "gray" {}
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
            Name "RainGround"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RainWeatherCommon.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            // 真正的全局变量（声明在 CBUFFER 外），由 RainWeatherController.Shader.SetGlobalFloat 推
            float _GlobalRainIntensity;

            CBUFFER_START(UnityPerMaterial)
                float4 _RippleTiling;
                float  _RippleSpeed;
                float  _RippleStrength;
                float  _RippleFreq;
                float4 _PuddleTint;
                float  _WetGloss;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldXY    : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.worldXY = wp.xy;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float intensity = saturate(_GlobalRainIntensity);
                float2 guv = input.worldXY * _RippleTiling.xy;
                float t = _Time.y;

                // 3x3 邻域涟漪叠加：每格 hash 出涟漪中心 + 随机相位，径向 sin 扩散 + 时间/距离衰减
                float ripple = 0.0;
                float2 baseCell = floor(guv);
                [unroll] for (int oy = -1; oy <= 1; oy++)
                {
                    [unroll] for (int ox = -1; ox <= 1; ox++)
                    {
                        float2 cell = baseCell + float2(ox, oy);
                        float2 rnd = RW_N22(cell);
                        float2 center = cell + 0.5 + (rnd - 0.5) * 0.7;
                        float d = length(guv - center);
                        float phase = frac(rnd.x + t * _RippleSpeed * (0.6 + rnd.y * 0.8));
                        float wave = sin((d - phase * 1.5) * _RippleFreq);
                        float decay = saturate(1.0 - d / 0.55) * saturate(1.0 - phase);
                        ripple += wave * decay;
                    }
                }
                ripple *= _RippleStrength * intensity;

                float noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, guv * 0.5 + t * 0.02).r;
                half3 col = _PuddleTint.rgb;
                half gloss = saturate(ripple * 0.5 + 0.5) * _WetGloss * intensity;
                col += gloss.xxx + noise * 0.05 * intensity;

                half alpha = saturate((_PuddleTint.a + abs(ripple) * 0.5) * intensity);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
