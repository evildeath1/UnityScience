using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在配置的 RenderPassEvent 阶段把 cameraColor 降采样 Blit 到一张 RT，
/// 并用 SetGlobalTexture 注入为 _ScreenMirrorTex，供镜面 Shader 屏幕空间采样。
/// 相机适配性（仅主屏 Game 相机、无活跃镜面跳过）统一由 RendererFeature 在 enqueue 处裁决，本 Pass 不重复判断。
/// 一份抓取供任意多面镜子共享（N 面镜子仍只抓一次）。
/// </summary>
public class ScreenMirrorCapturePass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle grab;
    private ScreenMirrorDownsample downsample = ScreenMirrorDownsample.Half;
    private bool lowPrecision;
    private int grabWidth = 1;
    private int grabHeight = 1;

    private static readonly int GrabId = Shader.PropertyToID(ScreenMirrorUtil.GlobalTextureName);
    private static readonly int TexelId = Shader.PropertyToID(ScreenMirrorUtil.GlobalTexelSizeName);

    public void Setup(ScreenMirrorDownsample mode, bool lowPrecisionGrab)
    {
        downsample = mode;
        lowPrecision = lowPrecisionGrab;
    }

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var desc = renderingData.cameraData.cameraTargetDescriptor;
        ScreenMirrorUtil.CalcDownsampledSize(desc.width, desc.height, downsample,
            out grabWidth, out grabHeight);
        desc.width = grabWidth;
        desc.height = grabHeight;
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;   // 抓屏目标单采样，Blit 顺带解析 MSAA
        desc.useMipMap = false;
        desc.autoGenerateMips = false;
        // 低精度抓屏：强制标准 LDR 格式。FP16 HDR 项目可省一半带宽；
        // 32bit 打包 HDR（如 B10G11R11）下带宽持平，仍是更兼容的安全选项。默认沿用相机格式（保 HDR）。
        if (lowPrecision)
            desc.graphicsFormat = SystemInfo.GetGraphicsFormat(DefaultFormat.LDR);
        RenderingUtils.ReAllocateIfNeeded(
            ref grab, desc,
            FilterMode.Bilinear, TextureWrapMode.Clamp,
            name: "_ScreenMirrorTex");

        cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        // 相机适配性已由 RendererFeature 裁决（仅主屏 Game 相机入队），此处只做空安全。
        if (cameraColor == null || grab == null) return;

        CommandBuffer cmd = CommandBufferPool.Get("ScreenMirror Capture");
        Blitter.BlitCameraTexture(cmd, cameraColor, grab);
        cmd.SetGlobalTexture(GrabId, grab.nameID);
        cmd.SetGlobalVector(TexelId, new Vector4(
            1f / grabWidth, 1f / grabHeight, grabWidth, grabHeight));
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Cleanup()
    {
        grab?.Release();
        grab = null;
    }
}
