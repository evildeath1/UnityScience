using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在配置的 RenderPassEvent 阶段把 cameraColor 降采样 Blit 成全局锐纹理 _Glass2DTex，
/// 再用可分离高斯模糊（水平 Pass + 垂直 Pass，多轮 ping-pong）产模糊版 _Glass2DBlurTex（供毛玻璃）。
/// 大范围模糊靠「低分辨率基底 + 多轮 H+V 迭代」获得，全局 _BlurStrength 调每轮采样间距，
/// 全程依赖硬件双线性插值，平滑无块状。两张纹理由 SetGlobalTexture 注入，供玻璃 Shader 屏幕空间采样。
/// 仅主屏 Game 相机执行；无活跃玻璃时由 RendererFeature 跳过 enqueue。
/// 一份抓取 + 模糊供任意多块玻璃共享（N 块玻璃仍只抓+模糊一次）。
/// </summary>
public class Glass2DCapturePass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle grabSharp;
    // 高斯 ping-pong 双缓冲（同基底分辨率）。仅 OnCameraSetup 重分配，帧内不 new。
    private RTHandle blurA;
    private RTHandle blurB;

    private Glass2DDownsample captureDownsample = Glass2DDownsample.Half;
    private Glass2DDownsample blurDownsample = Glass2DDownsample.Quarter;
    private int blurIterations = 5;
    private float blurStrength = 1.3f;
    private Material blurMaterial;

    private int sharpW = 1, sharpH = 1;
    private int blurW = 1, blurH = 1;

    private static readonly int SharpId = Shader.PropertyToID(Glass2DUtil.GlobalTextureName);
    private static readonly int SharpTexelId = Shader.PropertyToID(Glass2DUtil.GlobalTexelSizeName);
    private static readonly int BlurId = Shader.PropertyToID(Glass2DUtil.GlobalBlurTextureName);
    private static readonly int BlurTexelId = Shader.PropertyToID(Glass2DUtil.GlobalBlurTexelSizeName);
    private static readonly int BlurStrengthId = Shader.PropertyToID("_BlurStrength");
    // 每趟模糊的单步向量（H=(1/宽,0)，V=(0,1/高)，已含 texel 步长）。
    // 单 Pass shader 靠它区分水平/垂直；必须用 cmd.SetGlobalVector 按命令缓冲顺序注入。
    private static readonly int BlurDirId = Shader.PropertyToID("_BlurDir");

    public void Setup(Glass2DDownsample capture, Glass2DDownsample blur,
        int iterations, float strength, Material blurMat)
    {
        captureDownsample = capture;
        blurDownsample = blur;
        blurIterations = Mathf.Max(0, iterations);
        blurStrength = strength;
        blurMaterial = blurMat;
    }

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var desc = renderingData.cameraData.cameraTargetDescriptor;
        Glass2DUtil.CalcDownsampledSize(desc.width, desc.height, captureDownsample, out sharpW, out sharpH);
        Glass2DUtil.CalcDownsampledSize(desc.width, desc.height, blurDownsample, out blurW, out blurH);

        AllocTarget(ref grabSharp, desc, sharpW, sharpH, "_Glass2DTex");
        AllocTarget(ref blurA, desc, blurW, blurH, "_Glass2DBlurA");
        AllocTarget(ref blurB, desc, blurW, blurH, "_Glass2DBlurB");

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
        SetGlobalTexel(cmd, SharpTexelId, sharpW, sharpH);

        // ② 毛玻璃可分离高斯模糊（多轮 H+V ping-pong）
        RTHandle blurResult = grabSharp;            // 兜底：无材质或迭代为 0 时直接用锐图
        int blurResW = sharpW, blurResH = sharpH;   // 兜底用锐图尺寸；启用模糊时改为基底尺寸
        if (blurMaterial != null && blurIterations > 0 && blurA != null && blurB != null)
        {
            cmd.SetGlobalFloat(BlurStrengthId, blurStrength);
            Blitter.BlitCameraTexture(cmd, grabSharp, blurA, 0f, true);    // 降采样拷到基底（bilinear 防锯齿）
            var hDir = new Vector4(1f / blurW, 0f, 0f, 0f);                 // 水平单步
            var vDir = new Vector4(0f, 1f / blurH, 0f, 0f);                 // 垂直单步
            for (int k = 0; k < blurIterations; k++)
            {
                cmd.SetGlobalVector(BlurDirId, hDir);
                Blitter.BlitCameraTexture(cmd, blurA, blurB, blurMaterial, 0);   // 水平：A→B
                cmd.SetGlobalVector(BlurDirId, vDir);
                Blitter.BlitCameraTexture(cmd, blurB, blurA, blurMaterial, 0);   // 垂直：B→A
            }
            blurResult = blurA;          // 每轮 H+V 成对，结果恒落 blurA
            blurResW = blurW; blurResH = blurH;
        }
        cmd.SetGlobalTexture(BlurId, blurResult.nameID);
        // texel size 跟随 blurResult 实际尺寸（兜底=锐图尺寸，模糊=基底尺寸），避免日后 shader 采样错位
        SetGlobalTexel(cmd, BlurTexelId, blurResW, blurResH);

        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    // 按指定尺寸（沿用相机描述符的格式/色彩空间）重分配一张 Bilinear/Clamp 抓屏目标。
    // desc 为值类型，按值传入，内部改动不影响调用方。
    private static void AllocTarget(ref RTHandle handle, RenderTextureDescriptor desc,
        int width, int height, string name)
    {
        desc.width = width;
        desc.height = height;
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;
        RenderingUtils.ReAllocateIfNeeded(ref handle, desc,
            FilterMode.Bilinear, TextureWrapMode.Clamp, name: name);
    }

    // 注入纹理 texel size 全局向量（xy=1/宽高, zw=宽高），供 shader 屏幕空间采样。
    private static void SetGlobalTexel(CommandBuffer cmd, int id, int width, int height)
    {
        cmd.SetGlobalVector(id, new Vector4(1f / width, 1f / height, width, height));
    }

    public void Cleanup()
    {
        grabSharp?.Release(); grabSharp = null;
        blurA?.Release(); blurA = null;
        blurB?.Release(); blurB = null;
    }
}
