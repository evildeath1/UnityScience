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
        _DropletSize      ("Droplet Size (screen radius)", Float) = 0.0375
        _DropletStretch   ("Droplet Stretch (vertical)", Float) = 1
        _DropletSoftness  ("Droplet Softness", Range(0,0.95)) = 0.83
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
            // 画质档（由 RainWeatherController 按平台切换；无关键字=High）
            #pragma multi_compile_local _ RAIN_QUALITY_MEDIUM RAIN_QUALITY_LOW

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
            float  _DropletSize;
            float  _DropletStretch;
            float  _DropletSoftness;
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

            // 单层雨丝：纵向滚动 + 噪声横扰 + 风向倾角。
            // useJitter 传字面量常量 → false 时编译期裁掉 _NoiseTex 采样（远层省一次纹理采样）。
            float RainLayer(float2 uv, float4 layer, float t, bool useJitter)
            {
                float2 luv = uv * layer.xy;
                luv.x += _WindTilt.x * luv.y;                         // 风向倾角
                luv.y -= t * layer.w;                                 // 下落（uv.y 减 → 向下流）
                if (useJitter)
                {
                    float jitter = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, luv * 0.1 + float2(0.0, t * 0.05)).r;
                    luv.x += (jitter - 0.5) * _WindTilt.y;            // 横向抖动
                }
                return SAMPLE_TEXTURE2D(_RainTex, sampler_RainTex, luv).r;
            }

            // === 镜头水珠调参（具名常量，集中调参；改值不改逻辑）===
            #define DROP_PRESENCE      0.35    // 格 hash 高于此才生成水珠（其余格留空）
            #define DROP_WANDER        0.7     // 水珠在格内横向漂移范围
            #define DROP_SPAWN_TOP     0.5     // 周期起点（格顶）
            #define DROP_SPAWN_BOTTOM (-0.6)   // 周期终点（格底外，确保完整滑出）
            #define DROP_SIZE_MIN      0.6     // 水珠最小尺寸系数（随机大小变化）
            #define DROP_SIZE_MAX      1.0     // 水珠最大尺寸系数
            #define DROP_TRAIL_WIDTH_RATIO 0.4 // 拖尾横向半宽 / 外缘半径（=旧 0.12/0.30）
            #define DROP_TRAIL_LEN_BASE    0.8 // 拖尾基础纵向长度系数（× 外缘半径）
            #define DROP_TRAIL_GAIN    0.35    // 拖尾强度
            #define DROP_FADE_IN       0.08    // 生成淡入区间（slide 起始）
            #define DROP_FADE_OUT      0.85    // 落底淡出区间（slide 末段）
            #define DROP_CYCLE_SEED    17.13   // 每下落周期重随机的 hash 种子步长
            #define DROP_L2_DENSITY    1.7     // 第二层相对密度倍率
            #define DROP_L2_SPEED      1.3     // 第二层相对速度倍率
            #define DROP_L2_UVOFFSET   7.31    // 第二层 UV 偏移（错开网格）
            #define DROP_L2_LO         0.45    // 第二层水珠淡入起点（雨势）
            #define DROP_L2_HI         0.60    // 第二层水珠淡入终点（雨势）

            // 单格水珠贡献：cid=格坐标，lf=邻域局部坐标，R=屏幕半径(换算到 cell 单位)。
            // 返回 xy=折射偏移（指向水珠中心），z=水珠遮罩（用于高光）；空格/淡出时权重 w 为 0。
            float3 DropCell(float2 cid, float2 lf, float R, float t)
            {
                float rnd   = RW_N21(cid);
                float has   = step(DROP_PRESENCE, rnd);              // 部分格无水珠
                float speed = _DropFall.x * (0.5 + rnd);
                float phase = rnd + t * speed;
                float cycle = floor(phase);                          // 下落周期计数
                float slide = frac(phase);                           // 0..1 本周期下滑进度
                float2 h = RW_N22(cid + cycle * DROP_CYCLE_SEED);    // 每周期重随机位置/大小
                float2 c = float2((h.x - 0.5) * DROP_WANDER, lerp(DROP_SPAWN_TOP, DROP_SPAWN_BOTTOM, slide));
                float size  = lerp(DROP_SIZE_MIN, DROP_SIZE_MAX, h.y);
                float2 delta = lf - c;
                float ro = R * size;                                 // 本滴外缘半径（含随机大小变化）
                float2 dd = float2(delta.x, delta.y / max(0.01, _DropletStretch)); // 纵向拉伸成水滴形
                float drop = smoothstep(ro, ro * (1.0 - _DropletSoftness), length(dd));
                // 拖尾：水珠上方一段渐隐（按外缘半径比例缩放，故与密度无关）
                float trailX = smoothstep(ro * DROP_TRAIL_WIDTH_RATIO, 0.0, abs(delta.x));
                float trailY = smoothstep(0.0, ro * (DROP_TRAIL_LEN_BASE + _DropFall.y), c.y - lf.y) * step(lf.y, c.y);
                float trail = trailX * trailY * DROP_TRAIL_GAIN;
                // 生成淡入 + 落底淡出，避免突现/突消
                float fade = smoothstep(0.0, DROP_FADE_IN, slide) * smoothstep(1.0, DROP_FADE_OUT, slide);
                float w = has * fade;
                return float3(-delta * (drop + trail) * w, saturate(drop + trail) * w);
            }

            // 单层镜头水珠（Heartfelt 风格）：屏幕 UV（已乘 aspect）分网格，
            // 3x3 邻域累加避免跨格裁切；每个下落周期重随机水珠位置/大小，避免“永远在一个位置”。
            // 返回 xy=折射偏移（指向水珠中心），z=水珠遮罩（用于高光）。
            float3 DropLayer(float2 aspUV, float density, float t)
            {
                float2 gv = aspUV * density;
                float2 id = floor(gv);
                float2 f  = frac(gv) - 0.5;
                // 屏幕空间半径换算回 cell 单位（loop 不变量）：density 在屏幕投影时约掉 → 大小与密度无关
                float R = _DropletSize * density;
                float3 acc = float3(0.0, 0.0, 0.0);                  // xy=offset z=mask
            #if defined(RAIN_QUALITY_MEDIUM) || defined(RAIN_QUALITY_LOW)
                // 2x2 象限：只采样朝向最近邻的 4 格，邻域采样减半
                float2 s = float2(f.x >= 0.0 ? 1.0 : -1.0, f.y >= 0.0 ? 1.0 : -1.0);
                float2 offs[4] = { float2(0.0, 0.0), float2(s.x, 0.0), float2(0.0, s.y), float2(s.x, s.y) };
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float3 d = DropCell(id + offs[i], f - offs[i], R, t);
                    acc.xy += d.xy;
                    acc.z   = max(acc.z, d.z);
                }
            #else
                // High：3x3 全邻域，水珠跨格不裁切
                [unroll] for (int oy = -1; oy <= 1; oy++)
                [unroll] for (int ox = -1; ox <= 1; ox++)
                {
                    float2 o = float2(ox, oy);
                    float3 d = DropCell(id + o, f - o, R, t);        // f - o = 该邻格的局部坐标
                    acc.xy += d.xy;
                    acc.z   = max(acc.z, d.z);
                }
            #endif
                return acc;
            }

            // 双层叠加（不同密度/相位/速度）打破单层网格规则感。
            // 返回折射偏移（朝水珠中心），out 输出水珠遮罩用于高光。
            float2 Droplets(float2 uv, float aspect, float t, out float mask)
            {
                float2 aspUV = uv * float2(aspect, 1.0);
                float3 a = DropLayer(aspUV, _DropletDensity, t);
            #if defined(RAIN_QUALITY_LOW)
                // Low：恒单层水珠
                mask = saturate(a.z);
                return a.xy;
            #else
                // High/Medium：暴雨时叠加第二层，低雨势省略（按强度，阈值附近平滑淡入避免突跳）
                UNITY_BRANCH
                if (_RainIntensity >= DROP_L2_LO)
                {
                    float l2 = smoothstep(DROP_L2_LO, DROP_L2_HI, _RainIntensity);
                    float3 b = DropLayer(aspUV + DROP_L2_UVOFFSET, _DropletDensity * DROP_L2_DENSITY, t * DROP_L2_SPEED);
                    mask = saturate(a.z + b.z * l2);
                    return a.xy + b.xy * l2;
                }
                mask = saturate(a.z);
                return a.xy;
            #endif
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);

                // 水珠折射偏移
                float dropMask;
                float2 off = Droplets(uv, aspect, t, dropMask) * _RefractStrength * _RainIntensity;

                // 雨丝（多层景深）：L1 恒抖动；L2 仅 High 抖动；L3 恒不抖动（远层省噪声采样）
            #if defined(RAIN_QUALITY_MEDIUM) || defined(RAIN_QUALITY_LOW)
                bool jitL2 = false;
            #else
                bool jitL2 = true;
            #endif
                float rain = RainLayer(uv, _Layer1, t, true)
                           + RainLayer(uv, _Layer2, t, jitL2) * 0.7
                           + RainLayer(uv, _Layer3, t, false) * 0.5;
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
