using UnityEngine;
using UnityEngine.Rendering;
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

    [Tooltip("高斯模糊基底分辨率档（越低越糊越省）")]
    public Glass2DDownsample blurDownsample = Glass2DDownsample.Quarter;

    [Range(0, 6)]
    [Tooltip("H+V 高斯迭代轮数（每轮 2 次 Blit，0=不模糊；轮数越多越宽越糊）")]
    public int blurIterations = 5;

    [Range(0.5f, 2.0f)]
    [Tooltip("全局高斯模糊采样间距倍率（默认 1.3；加宽优先用迭代轮数与降采样档，>2 会出块状）")]
    public float blurStrength = 1.3f;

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
        pass.Setup(captureDownsample, blurDownsample, blurIterations, blurStrength, blurMaterial);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Cleanup();
        CoreUtils.Destroy(blurMaterial);
    }
}
