Shader "UnityScience/FogOfWar"
{
    Properties
    {
        _MainColor    ("Main Color",   Color) = (0.85, 0.85, 0.92, 1)
        _CloudTex     ("Cloud",        2D)    = "white" {}
        _DissolveTex  ("Dissolve",     2D)    = "white" {}
        _FogMask      ("Fog Mask",     2D)    = "black" {}
        _CloudTiling  ("Cloud Tiling AB", Vector) = (0.05, 0.05, 0.08, 0.08)
        _CloudSpeed   ("Cloud Speed AB",  Vector) = (0.01, 0.005, -0.008, -0.012)
        _EdgeParams   ("Edge (softness/distort/offsetXY)", Vector) = (0.15, 0.04, 0, 0)
        _ShadowOffset ("Shadow Offset (xy)", Vector) = (0.4, -0.4, 0, 0)
        _ShadowColor  ("Shadow Color", Color) = (0, 0, 0, 0.35)
        _SelectTint   ("Select Tint",  Color) = (0.4, 0.85, 1, 0.6)
        _SelectBlinkSpeed ("Select Blink Speed (rad/s)", Float) = 6
        _GridParams   ("Grid (N/cellSize/originXY)", Vector) = (128, 1, 0, 0)
    }

    // URP 2D Renderer 对一次 DrawRenderer 只渲染一个匹配 ShaderTagId 的 Pass，
    // 因此把"投影 + 主云体"合并到单 Pass，用 over operator 在 fragment 内合成。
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
            Name "FogMain"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FogOfWarInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldXY    : TEXCOORD0;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.worldXY    = wp.xy;
                return o;
            }

            // 单个采样点：算"该位置的云不透明度 + 选中加亮"
            // 返回：x = visibility (玩家可见地图的程度 0-1)
            //      yzw = 云的 rgb（含选中加亮，已 premultiply 前）
            half4 SampleFogPoint(float2 worldXY, out half selectGlow)
            {
                // 1) 双向流动的云（文章要点 1）
                float2 uvA = worldXY * _CloudTiling.xy + _Time.y * _CloudSpeed.xy;
                float2 uvB = worldXY * _CloudTiling.zw + _Time.y * _CloudSpeed.zw;
                half3 cloudA = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uvA).rgb;
                half3 cloudB = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uvB).rgb;
                half3 cloud  = (cloudA + cloudB) * 0.5;

                // 2) 去色作噪声（文章要点 3）
                half noise = dot(cloud, half3(0.3333, 0.3333, 0.3333));

                // 3) 用噪声扰动 maskUV，叠加偏移修正
                //    distortStrength 单位是"格子数"：1 表示最大 ±0.5 格偏移，避免点击点和显示区域错位
                float2 distort = (noise - 0.5 + _EdgeParams.zw) * (_EdgeParams.y / _GridParams.x);
                float2 maskUV  = FogOfWar_WorldToMaskUV(worldXY) + distort;

                // 4) 采样 mask：R=已解锁数据 / G=选中 / B=溶解进度
                //    Bilinear 让相邻格子的 m.b 在边缘自然过渡（0→1 连续插值）
                half4 m = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, maskUV);

                // 5) 表现层 visibility 完全由 B 通道驱动（文章要点 7：数据/动画解耦）
                //    点击瞬间 R=1 但 B=0，云仍不透明；DissolveTimer 把 B 推到 1 才透明。
                half ds = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, maskUV * 2.0).r;
                //    阈值在 (1+edge, -edge) 之间随 m.b 平滑过渡；edge 即 edgeSoftness 的一半
                //    保证：m.b=0 时 visibility 严格=0（threshold>=1，ds<threshold），
                //          m.b=1 时 visibility 严格=1（threshold<=0，ds>=threshold），
                //          中间用 smoothstep + ds 噪声做"碎边"渐变
                half edge      = _EdgeParams.x * 0.5;
                half threshold = lerp(1.0 + edge, -edge, m.b);
                half visibility = smoothstep(threshold - edge, threshold + edge, ds);

                // 6) 选中闪烁（文章要点 5）：G 通道 + 时间正弦
                half blink = sin(_Time.y * _SelectBlinkSpeed) * 0.5 + 0.5;
                selectGlow = m.g * blink * _SelectTint.a;

                // 7) 云体颜色（不含 alpha，alpha 在外面合成）
                half3 cloudRgb = cloud * _MainColor.rgb + _SelectTint.rgb * selectGlow;
                return half4(visibility, cloudRgb);
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 主云体采样（当前像素）
                half selectGlow;
                half4 main = SampleFogPoint(i.worldXY, /*out*/ selectGlow);
                half  cloudVisibility = main.x;       // 玩家可见度
                half3 cloudRgb        = main.yzw;     // 云色（已含选中加亮）
                half  cloudAlpha      = (1.0 - cloudVisibility) * _MainColor.a;

                // 投影采样（偏移到云体相反方向，文章要点 4：阴影错位）
                half _glow_ignore;
                half4 shadowSample = SampleFogPoint(i.worldXY - _ShadowOffset.xy, /*out*/ _glow_ignore);
                half  shadowVisibility = shadowSample.x;
                half  shadowOpacity    = (1.0 - shadowVisibility) * _ShadowColor.a;

                // 阴影只在"当前像素无云"区域可见（云体会自然遮住自己的阴影）
                half shadowOnGround = shadowOpacity * (1.0 - cloudAlpha);

                // over operator 合成：背景 → 阴影 → 云
                // 输出 alpha = cloud + shadow*(1-cloud)（这里 shadowOnGround 已含 (1-cloud) 因子）
                half outAlpha = saturate(cloudAlpha + shadowOnGround);
                // 颜色按 premultiplied 累加，再除以非零 alpha 反预乘
                half3 outRgb  = (cloudRgb * cloudAlpha + _ShadowColor.rgb * shadowOnGround)
                              / max(outAlpha, 0.0001);
                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
