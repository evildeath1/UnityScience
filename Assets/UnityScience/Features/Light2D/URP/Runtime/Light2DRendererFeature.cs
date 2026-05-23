using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP 接入：在 AfterRenderingOpaques 阶段把 Light2D 的 lightRT/shadowRT 合成到 cameraColor，
/// 让透明物体（粒子、UI）可以正确叠加在光照之上。
/// 使用方式：打开 UniversalRendererData → Add Renderer Feature → Light2DRendererFeature。
/// 主 Light2D Runtime 通过 Light2DRegistry 暴露 Manager 列表，不直接依赖此 asmdef。
/// </summary>
public class Light2DRendererFeature : ScriptableRendererFeature
{
    private Light2DRenderPass pass;

    public override void Create()
    {
        pass = new Light2DRenderPass
        {
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (Light2DRegistry.Managers.Count == 0) return;
        // 只在 Game 相机走 Composite，避免 SceneView/Preview Camera 拿 game 视角 RT 合成产生错位
        if (renderingData.cameraData.cameraType != CameraType.Game) return;
        //pass.SetTarget(renderer.cameraColorTargetHandle);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Cleanup();
    }
}
