using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// AfterRenderingOpaques 阶段执行：分配一张与 cameraColor 同 desc 的中转 RT（temp），
/// 让所有活跃 Light2DManager 把 lightRT/shadowRT 合成到 cameraColor。
/// Composite 两次 Blit：cameraColor → temp（应用 compositeMaterial）→ cameraColor，避免同 RT 同时读写。
///
/// 仅在「主屏 Game 相机」上合成：
/// - 跳过 SceneView / Preview Camera；
/// - 跳过 targetTexture != null 的 RT 相机（minimap / portal 等），它们的视角与 lightRT 不一致。
/// </summary>
public class Light2DRenderPass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle temp;
    private bool multiManagerWarned;

    public void SetTarget(RTHandle target)
    {
        cameraColor = target;
    }

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var desc = renderingData.cameraData.cameraTargetDescriptor;
        desc.depthBufferBits = 0;
        // MSAA RT 不能在 Composite shader 中 SAMPLE_TEXTURE2D 采样，强制单采样
        desc.msaaSamples = 1;
        RenderingUtils.ReAllocateIfNeeded(
            ref temp, desc,
            FilterMode.Bilinear, TextureWrapMode.Clamp,
            name: "_Light2DCompositeTemp");
        cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
        ConfigureTarget(cameraColor);
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType != CameraType.Game) return;
        // RT 相机（minimap / portal）视角与 LateUpdate 时基于 Camera.main 生成的 lightRT 不一致，跳过
        if (renderingData.cameraData.camera.targetTexture != null) return;
        if (Light2DRegistry.Managers.Count == 0) return;
        if (cameraColor == null || temp == null) return;

        // 当前 Composite 链对多 Manager 不是数学正确（每次 Blit 都把上一个 Manager 已合成的 cameraColor 再乘一次 lightRT，
        // 导致 src × lightRT0 × lightRT1，过度暗化）。常态使用是单 Manager 一场景；多 Manager 仅打一次警告并继续。
        if (Light2DRegistry.Managers.Count > 1 && !multiManagerWarned)
        {
            Debug.LogWarning("[Light2D] 检测到 " + Light2DRegistry.Managers.Count + " 个活跃 Light2DManager。" +
                "当前 Composite 路径仅安全支持单 Manager；多 Manager 重叠区域会过度暗化、shadowColor 顺序覆盖。" +
                "若需多 Manager 请合并到单 Manager + 多组 lightRT。");
            multiManagerWarned = true;
        }

        CommandBuffer cmd = CommandBufferPool.Get("Light2D Composite");
        for (int i = Light2DRegistry.Managers.Count - 1; i >= 0; i--)
        {
            var mgr = Light2DRegistry.Managers[i];
            // Unity fake-null：Manager 被 DestroyImmediate 但 OnDisable 未跑时，引用是 fake-null。
            // 用 Unity 重载的 `!mgr` 捕捉并就地清理，避免 RenderPass 持续访问 dangling refs。
            if (!mgr)
            {
                Light2DRegistry.Managers.RemoveAt(i);
                continue;
            }
            mgr.Composite(cmd, cameraColor.nameID, temp.nameID);
        }
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Cleanup()
    {
        temp?.Release();
        temp = null;
    }
}
