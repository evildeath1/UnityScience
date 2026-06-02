using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP 接入：抓取屏幕颜色为全局锐纹理 _Glass2DTex，并产模糊版 _Glass2DBlurTex，供玻璃 Shader 采样。
/// 使用方式：打开 UniversalRendererData → Add Renderer Feature → Glass2DRendererFeature。
/// 主 Glass2D Runtime 通过 Glass2DRegistry 暴露活跃玻璃数，不直接依赖此 asmdef。
/// 无活跃玻璃时直接 return，零额外开销。
/// </summary>
public class Glass2DRendererFeature : ScriptableRendererFeature
{
    [Tooltip("在哪个阶段抓取屏幕颜色。玻璃物体的渲染阶段必须晚于此，否则会自照反馈。")]
    public RenderPassEvent captureEvent = RenderPassEvent.AfterRenderingOpaques;

    [Tooltip("锐抓屏降采样档：Full=1x / Half=0.5x / Quarter=0.25x")]
    public Glass2DDownsample captureDownsample = Glass2DDownsample.Half;

    [Tooltip("模糊源降采样档（更小更快）")]
    public Glass2DDownsample blurDownsample = Glass2DDownsample.Quarter;

    [Range(0, 6)]
    [Tooltip("毛玻璃 ping-pong 模糊迭代次数（0=不模糊）")]
    public int blurIterations = 3;

    [Tooltip("单次模糊基础偏移（逐迭代递增）")]
    public float blurOffset = 1.5f;

    private Glass2DCapturePass pass;
    private Material blurMaterial;

    public override void Create()
    {
        pass = new Glass2DCapturePass();
        var shader = Shader.Find("UnityScience/Glass2DBlur");
        if (shader != null)
            blurMaterial = CoreUtils.CreateEngineMaterial(shader);
        else
            Debug.LogWarning("[Glass2D] 找不到 Shader UnityScience/Glass2DBlur，毛玻璃将退化为锐图。");
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        // 无活跃玻璃 → 零开销
        if (Glass2DRegistry.Count == 0) return;
        // 只在 Game 相机抓取，避免 SceneView/Preview 视角错位
        if (renderingData.cameraData.cameraType != CameraType.Game) return;

        pass.renderPassEvent = captureEvent;
        pass.Setup(captureDownsample, blurDownsample, blurIterations, blurOffset, blurMaterial);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Cleanup();
        CoreUtils.Destroy(blurMaterial);
    }
}
