Shader "UnityScience/Glass2DBlur"
{
    // 由 Glass2DCapturePass 通过 Blitter.BlitCameraTexture(cmd, src, dst, material, 0) 调用。
    // 必须遵循 URP core Blit.hlsl 约定：source 绑为 _BlitTexture，顶点用 Blit.hlsl 的 Vert（全屏三角形）。
    // 这是本项目 2D Renderer 下确定可执行材质的路径——cmd.Blit(src,dst,mat) 在此不跑 shader。
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "Glass2DBlur"

            HLSLPROGRAM
            #pragma vertex Vert        // Blit.hlsl 提供：全屏三角形 + 处理 _BlitScaleBias
            #pragma fragment frag

            // Core.hlsl 必须在前：建立 TEXTURE2D_X 等 TextureXR 宏，否则 Blit.hlsl 编译报未定义。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // 由 CapturePass 用 cmd.SetGlobalVector/Float 按命令缓冲顺序注入。
            float4 _BlurDir;        // xy = 单步向量（H=(1/宽,0)，V=(0,1/高)，已含 texel 步长）
            float _BlurStrength;    // per-tap 间距倍率

            // rastergrid 9-tap → 5-sample 线性优化高斯核（权重已归一，和为 1，无需额外除法）。
            static const float kGaussWeight[3] = { 0.2270270270, 0.3162162162, 0.0702702703 };
            static const float kGaussOffset[3] = { 0.0,          1.3846153846, 3.2307692308 };

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv) * kGaussWeight[0];
                [unroll]
                for (int i = 1; i < 3; i++)
                {
                    float2 off = _BlurDir.xy * kGaussOffset[i] * _BlurStrength;
                    col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + off) * kGaussWeight[i];
                    col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - off) * kGaussWeight[i];
                }
                return col;
            }
            ENDHLSL
        }
    }
}
