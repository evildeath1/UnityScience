using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在配置的 RenderPassEvent 阶段把 cameraColor 降采样 Blit 到一张 RT，
/// 并用 SetGlobalTexture 注入为 _ScreenMirrorTex，供镜面 Shader 屏幕空间采样。
/// 仅主屏 Game 相机执行；无活跃镜面时由 RendererFeature 跳过 enqueue。
/// 一份抓取供任意多面镜子共享（N 面镜子仍只抓一次）。
/// </summary>
public class ScreenMirrorCapturePass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle grab;
    private ScreenMirrorDownsample downsample = ScreenMirrorDownsample.Half;
    private int grabWidth = 1;
    private int grabHeight = 1;

    private static readonly int GrabId = Shader.PropertyToID(ScreenMirrorUtil.GlobalTextureName);
    private static readonly int TexelId = Shader.PropertyToID(ScreenMirrorUtil.GlobalTexelSizeName);

    public void Setup(ScreenMirrorDownsample mode)
    {
        downsample = mode;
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
        RenderingUtils.ReAllocateIfNeeded(
            ref grab, desc,
            FilterMode.Bilinear, TextureWrapMode.Clamp,
            name: "_ScreenMirrorTex");

        cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType != CameraType.Game) return;
        // RT 相机（minimap / portal 等）视角与主屏不一致，跳过
        if (renderingData.cameraData.camera.targetTexture != null) return;
        if (ScreenMirrorRegistry.Count == 0) return;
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
