using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP 接入：在 AfterRenderingTransparents 阶段把全屏雨效（雨丝/水珠/折射/压暗/雷电）合成到 cameraColor。
/// 使用方式：打开 UniversalRendererData → Add Renderer Feature → RainWeatherRendererFeature。
/// 主 RainWeather Runtime 通过 RainWeatherRegistry 暴露活跃控制器与材质，不反向依赖此 asmdef。
/// 无活跃控制器时直接 return，零额外开销。
/// </summary>
public class RainWeatherRendererFeature : ScriptableRendererFeature
{
    [Tooltip("合成阶段。默认在透明物体之后，雨丝/水珠盖在所有场景内容之上。")]
    public RenderPassEvent renderEvent = RenderPassEvent.AfterRenderingTransparents;

    private RainWeatherComposePass pass;

    public override void Create()
    {
        pass = new RainWeatherComposePass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        // 无活跃控制器 / 无材质 → 零开销
        if (RainWeatherRegistry.Count == 0) return;
        if (RainWeatherRegistry.ActiveMaterial == null) return;
        // 晴天（强度≈0）跳过整个 Pass → 无 Blit、无 shader，零 GPU 开销
        if (RainWeatherRegistry.ActiveIntensity <= 0.001f) return;
        // 只在 Game 相机执行，避免 SceneView/Preview 视角错位
        if (renderingData.cameraData.cameraType != CameraType.Game) return;

        pass.renderPassEvent = renderEvent;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Cleanup();
    }
}
