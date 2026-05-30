using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP 接入：在配置阶段把当前屏幕颜色降采样抓成全局纹理 _ScreenMirrorTex，供镜面 Shader 采样。
/// 使用方式：打开 UniversalRendererData → Add Renderer Feature → ScreenMirrorRendererFeature。
/// 主 ScreenMirror Runtime 通过 ScreenMirrorRegistry 暴露活跃镜面数，不直接依赖此 asmdef。
/// 无活跃镜面时直接 return，零额外开销。
/// </summary>
public class ScreenMirrorRendererFeature : ScriptableRendererFeature
{
    [Tooltip("在哪个阶段抓取屏幕颜色。镜面物体的渲染阶段必须晚于此，否则会自照反馈。")]
    public RenderPassEvent captureEvent = RenderPassEvent.AfterRenderingOpaques;

    [Tooltip("抓屏纹理降采样档：Full=1x / Half=0.5x / Quarter=0.25x")]
    public ScreenMirrorDownsample downsample = ScreenMirrorDownsample.Half;

    private ScreenMirrorCapturePass pass;

    public override void Create()
    {
        pass = new ScreenMirrorCapturePass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        // 无活跃镜面 → 零开销
        if (ScreenMirrorRegistry.Count == 0) return;
        // 只在 Game 相机抓取，避免 SceneView/Preview 视角错位
        if (renderingData.cameraData.cameraType != CameraType.Game) return;

        pass.renderPassEvent = captureEvent;
        pass.Setup(downsample);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Cleanup();
    }
}
