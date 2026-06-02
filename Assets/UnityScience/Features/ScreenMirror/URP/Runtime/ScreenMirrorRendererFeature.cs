using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP 接入：在配置阶段把当前屏幕颜色降采样抓成全局纹理 _ScreenMirrorTex（不含镜面），供镜面 Shader 采样；
/// 再在抓屏之后由 ScreenMirrorDrawPass 单独绘制镜面，规避 2D Renderer 单 Pass 架构下的镜面自照反馈。
/// 使用方式：打开 Renderer Data → Add Renderer Feature → ScreenMirrorRendererFeature。
/// 主 ScreenMirror Runtime 通过 ScreenMirrorRegistry 暴露活跃镜面数，不直接依赖此 asmdef。
/// 无活跃镜面时直接 return，零额外开销。
///
/// 注意：镜面 Shader 的 Pass 使用自定义 LightMode（ScreenMirrorUtil.LightModeTag），不会被任何内置渲染
/// Pass 绘制；镜面的实际绘制完全依赖本 Feature 的 ScreenMirrorDrawPass，故本 Feature 必须挂在 Renderer 上。
/// </summary>
public class ScreenMirrorRendererFeature : ScriptableRendererFeature
{
    [Tooltip("在哪个阶段抓取屏幕颜色。镜面绘制紧随其后（本阶段 +1）。" +
             "默认 After Rendering Transparents：反射可包含其它透明物体（粒子/VFX）。")]
    public RenderPassEvent captureEvent = RenderPassEvent.AfterRenderingTransparents;

    [Tooltip("抓屏纹理降采样档：Full=1x / Half=0.5x（推荐甜点）/ Quarter=0.25x")]
    public ScreenMirrorDownsample downsample = ScreenMirrorDownsample.Half;

    [Tooltip("低精度抓屏：强制标准 LDR 格式。FP16 HDR 项目可省一半带宽；" +
             "32bit 打包 HDR 下带宽持平。默认关（沿用相机格式，保 HDR 高光）。")]
    public bool lowPrecisionGrab = false;

    private ScreenMirrorCapturePass capturePass;
    private ScreenMirrorDrawPass drawPass;

    public override void Create()
    {
        capturePass = new ScreenMirrorCapturePass();
        drawPass = new ScreenMirrorDrawPass();
    }

    // 相机适配性的唯一裁决处：哪些相机抓屏、哪些相机绘制镜面，全部在此决定，
    // 两个 Pass 内部不再重复判断（只做空安全），避免裁决逻辑分散两处。
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        // 无活跃镜面 → 零开销
        if (ScreenMirrorRegistry.Count == 0) return;

        var cameraData = renderingData.cameraData;
        var cameraType = cameraData.cameraType;
        // 预览相机（材质/资源缩略图）无意义且可能无有效抓屏，跳过
        if (cameraType == CameraType.Preview) return;

        // 抓屏仅对主屏 Game 相机：RT 相机（minimap/portal）与 SceneView 视角和主屏不一致，
        // 抓了会污染全局抓屏纹理，跳过。（SceneView 下镜面仍绘制，采样上一帧 Game 抓屏，与改造前一致。）
        if (cameraType == CameraType.Game && cameraData.camera.targetTexture == null)
        {
            capturePass.renderPassEvent = captureEvent;
            capturePass.Setup(downsample, lowPrecisionGrab);
            renderer.EnqueuePass(capturePass);
        }

        // 镜面绘制：紧随抓屏阶段之后（captureEvent + 1），早于后处理；
        // Game / SceneView 均绘制以保证编辑器可见。
        drawPass.renderPassEvent = captureEvent + 1;
        renderer.EnqueuePass(drawPass);
    }

    protected override void Dispose(bool disposing)
    {
        capturePass?.Cleanup();
    }
}
