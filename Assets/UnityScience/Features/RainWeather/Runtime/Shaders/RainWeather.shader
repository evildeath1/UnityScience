Shader "UnityScience/RainWeather"
{
    // 全屏后处理：由 RainWeatherComposePass 通过 cmd.Blit(cameraColor, temp, mat) 调用，
    // _MainTex 在 source 侧自动绑定为「场景颜色」，可偏移 UV 折射；输出整页覆盖。
    Properties
    {
        _MainTex          ("Scene (auto by Blit)", 2D) = "black" {}
        _RainTex          ("Rain Streak", 2D) = "black" {}
        _NoiseTex         ("Noise", 2D) = "gray" {}
        _RainIntensity    ("Rain Intensity", Range(0,1)) = 0.5
        _WindTilt         ("Wind (x=tilt y=jitter)", Vector) = (0.15, 0.06, 0, 0)
        _Layer1           ("Layer1 tiling.xy speed.zw", Vector) = (1, 6, 0, 1.2)
        _Layer2           ("Layer2 tiling.xy speed.zw", Vector) = (1.6, 9, 0, 1.8)
        _Layer3           ("Layer3 tiling.xy speed.zw", Vector) = (2.4, 13, 0, 2.6)
        _RainBrightness   ("Rain Brightness", Float) = 0.28
        _DropletDensity   ("Droplet Density", Float) = 8
        _DropFall         ("Drop Fall (x=speed y=trail)", Vector) = (0.6, 0.25, 0, 0)
        _RefractStrength  ("Refract Strength (uv)", Float) = 0.025
        _WetTint          ("Wet Tint (rgb cold, a weight)", Color) = (0.55, 0.6, 0.7, 0.5)
        _LightningFlash   ("Lightning Flash", Range(0,1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Blit 整页覆盖，无需 blend
        Blend Off
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RainWeather"

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RainWeatherCommon.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_RainTex);  SAMPLER(sampler_RainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            // Blit 材质不走 SRP Batcher，直接声明 uniform
            float  _RainIntensity;
            float4 _WindTilt;
            float4 _Layer1, _Layer2, _Layer3;
            float  _RainBrightness;
            float  _DropletDensity;
            float4 _DropFall;
            float  _RefractStrength;
            float4 _WetTint;
            float  _LightningFlash;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            // 单层雨丝：纵向滚动 + 噪声横扰 + 风向倾角
            float RainLayer(float2 uv, float4 layer, float t)
            {
                float2 luv = uv * layer.xy;
                luv.x += _WindTilt.x * luv.y;                         // 风向倾角
                luv.y -= t * layer.w;                                 // 下落（uv.y 减 → 向下流）
                float jitter = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, luv * 0.1 + float2(0.0, t * 0.05)).r;
                luv.x += (jitter - 0.5) * _WindTilt.y;                // 横向抖动
                return SAMPLE_TEXTURE2D(_RainTex, sampler_RainTex, luv).r;
            }

            // 镜头水珠：屏幕 UV 分网格，每格 hash 出水珠位置/相位 → 圆 + 下滑拖尾。
            // 返回折射偏移（朝水珠中心），out 输出水珠遮罩用于高光。
            float2 Droplets(float2 uv, float aspect, float t, out float mask)
            {
                float2 gv = uv * float2(aspect, 1.0) * _DropletDensity;
                float2 id = floor(gv);
                float2 f  = frac(gv) - 0.5;
                float rnd = RW_N21(id);
                float2 c  = (RW_N22(id + 7.0) - 0.5) * 0.7;
                float slide = frac(rnd + t * (_DropFall.x * (0.5 + rnd)));
                c.y += lerp(0.45, -0.45, slide);                     // 缓慢下滑
                float d = length(f - c);
                float drop = smoothstep(0.30, 0.05, d);
                // 拖尾：水珠上方一段渐隐
                float trailX = smoothstep(0.12, 0.0, abs(f.x - c.x));
                float trailY = smoothstep(0.0, _DropFall.y + 0.25, c.y - f.y) * step(f.y, c.y);
                float trail = trailX * trailY * 0.4;
                mask = saturate(drop + trail) * step(0.35, rnd);     // 部分格子无水珠
                float2 grad = f - c;
                return -grad * (drop + trail);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);

                // 水珠折射偏移
                float dropMask;
                float2 off = Droplets(uv, aspect, t, dropMask) * _RefractStrength * _RainIntensity;

                // 雨丝（多层景深）
                float rain = RainLayer(uv, _Layer1, t)
                           + RainLayer(uv, _Layer2, t) * 0.7
                           + RainLayer(uv, _Layer3, t) * 0.5;
                rain = saturate(rain) * _RainIntensity;
                off.x += (rain - 0.3) * 0.004 * _RainIntensity;       // 雨丝带来轻微竖直折射

                // 折射采样场景（_MainTex = Blit source = cameraColor）
                half3 scene = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + off).rgb;

                // 湿润压暗（冷色调）
                half wet = _WetTint.a * _RainIntensity;
                scene = lerp(scene, scene * _WetTint.rgb, wet);

                // 雨丝叠加（半透明亮线）
                scene += rain * _RainBrightness;

                // 水珠高光
                scene += dropMask * 0.12 * _RainIntensity;

                // 雷电闪白
                scene = lerp(scene, half3(1.0, 1.0, 1.0), saturate(_LightningFlash));

                return half4(scene, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
