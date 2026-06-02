using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在配置的 RenderPassEvent 阶段把 cameraColor 降采样 Blit 成全局锐纹理 _Glass2DTex，
/// 再对其做 N 次 ping-pong 盒状模糊得到 _Glass2DBlurTex（供毛玻璃）。
/// 两张纹理由 SetGlobalTexture 注入，供玻璃 Shader 屏幕空间采样。
/// 仅主屏 Game 相机执行；无活跃玻璃时由 RendererFeature 跳过 enqueue。
/// 一份抓取 + 模糊供任意多块玻璃共享（N 块玻璃仍只抓+模糊一次）。
/// </summary>
public class Glass2DCapturePass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle grabSharp;
    private RTHandle blurA;
    private RTHandle blurB;

    private Glass2DDownsample captureDownsample = Glass2DDownsample.Half;
    private Glass2DDownsample blurDownsample = Glass2DDownsample.Quarter;
    private int blurIterations = 3;
    private float blurOffset = 1.5f;
    private Material blurMaterial;

    private int sharpW = 1, sharpH = 1;
    private int blurW = 1, blurH = 1;

    private static readonly int SharpId = Shader.PropertyToID(Glass2DUtil.GlobalTextureName);
    private static readonly int SharpTexelId = Shader.PropertyToID(Glass2DUtil.GlobalTexelSizeName);
    private static readonly int BlurId = Shader.PropertyToID(Glass2DUtil.GlobalBlurTextureName);
    private static readonly int BlurTexelId = Shader.PropertyToID(Glass2DUtil.GlobalBlurTexelSizeName);
    private static readonly int BlurOffsetId = Shader.PropertyToID("_BlurOffset");

    public void Setup(Glass2DDownsample capture, Glass2DDownsample blur,
        int iterations, float offset, Material blurMat)
    {
        captureDownsample = capture;
        blurDownsample = blur;
        blurIterations = Mathf.Max(0, iterations);
        blurOffset = offset;
        blurMaterial = blurMat;
    }

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var desc = renderingData.cameraData.cameraTargetDescriptor;
        Glass2DUtil.CalcDownsampledSize(desc.width, desc.height, captureDownsample, out sharpW, out sharpH);
        Glass2DUtil.CalcDownsampledSize(desc.width, desc.height, blurDownsample, out blurW, out blurH);

        var sharpDesc = desc;
        sharpDesc.width = sharpW;
        sharpDesc.height = sharpH;
        sharpDesc.depthBufferBits = 0;
        sharpDesc.msaaSamples = 1;
        RenderingUtils.ReAllocateIfNeeded(ref grabSharp, sharpDesc,
            FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_Glass2DTex");

        var blurDesc = desc;
        blurDesc.width = blurW;
        blurDesc.height = blurH;
        blurDesc.depthBufferBits = 0;
        blurDesc.msaaSamples = 1;
        RenderingUtils.ReAllocateIfNeeded(ref blurA, blurDesc,
            FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_Glass2DBlurA");
        RenderingUtils.ReAllocateIfNeeded(ref blurB, blurDesc,
            FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_Glass2DBlurB");

        cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType != CameraType.Game) return;
        // RT 相机（minimap / portal 等）视角与主屏不一致，跳过
        if (renderingData.cameraData.camera.targetTexture != null) return;
        if (Glass2DRegistry.Count == 0) return;
        if (cameraColor == null || grabSharp == null) return;

        CommandBuffer cmd = CommandBufferPool.Get("Glass2D Capture");

        // ① 锐抓屏（Blitter 顺带解析 MSAA）
        Blitter.BlitCameraTexture(cmd, cameraColor, grabSharp);
        cmd.SetGlobalTexture(SharpId, grabSharp.nameID);
        cmd.SetGlobalVector(SharpTexelId, new Vector4(1f / sharpW, 1f / sharpH, sharpW, sharpH));

        // ② 毛玻璃模糊 ping-pong
        RTHandle blurResult = grabSharp;            // 兜底：无材质或迭代为 0 时直接用锐图
        int blurResW = sharpW, blurResH = sharpH;   // 兜底用锐图尺寸；启用模糊时改为模糊尺寸
        if (blurMaterial != null && blurIterations > 0 && blurA != null && blurB != null)
        {
            Blitter.BlitCameraTexture(cmd, grabSharp, blurA);   // 降采样到模糊尺寸
            RTHandle src = blurA, dst = blurB;
            for (int k = 0; k < blurIterations; k++)
            {
                cmd.SetGlobalFloat(BlurOffsetId, blurOffset * (k + 1));
                cmd.Blit(src.nameID, dst.nameID, blurMaterial, 0);   // 经典 Blit：source 绑到 _MainTex
                var tmp = src; src = dst; dst = tmp;
            }
            blurResult = src;            // 交换后 src 即最后写入的纹理
            blurResW = blurW; blurResH = blurH;
        }
        cmd.SetGlobalTexture(BlurId, blurResult.nameID);
        // texel size 跟随 blurResult 实际尺寸（兜底=锐图尺寸，模糊=模糊尺寸），避免日后 shader 采样错位
        cmd.SetGlobalVector(BlurTexelId, new Vector4(1f / blurResW, 1f / blurResH, blurResW, blurResH));

        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Cleanup()
    {
        grabSharp?.Release(); grabSharp = null;
        blurA?.Release(); blurA = null;
        blurB?.Release(); blurB = null;
    }
}
