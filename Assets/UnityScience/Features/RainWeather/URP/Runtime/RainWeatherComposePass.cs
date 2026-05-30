using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 全屏雨效合成：分配与 cameraColor 同 desc 的中转 RT，两次 Blit
/// （cameraColor →(雨材质，含折射) temp → cameraColor），避免同一 RT 同时读写。
/// 雨材质的 _MainTex 由 cmd.Blit 的 source 侧自动绑定为场景颜色，可偏移 UV 折射。
/// 仅主屏 Game 相机执行；材质取自 RainWeatherRegistry.ActiveMaterial（无则跳过）。
/// </summary>
public class RainWeatherComposePass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle temp;

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var desc = renderingData.cameraData.cameraTargetDescriptor;
        desc.depthBufferBits = 0;
        // MSAA RT 不能在 shader 中 SAMPLE_TEXTURE2D 采样，强制单采样
        desc.msaaSamples = 1;
        RenderingUtils.ReAllocateIfNeeded(
            ref temp, desc,
            FilterMode.Bilinear, TextureWrapMode.Clamp,
            name: "_RainWeatherTemp");
        cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
        ConfigureTarget(cameraColor);
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType != CameraType.Game) return;
        // RT 相机（minimap / portal）视角不一致，跳过
        if (renderingData.cameraData.camera.targetTexture != null) return;
        var mat = RainWeatherRegistry.ActiveMaterial;
        if (mat == null || cameraColor == null || temp == null) return;

        CommandBuffer cmd = CommandBufferPool.Get("RainWeather Compose");
        // cameraColor →(雨材质，_MainTex=source，含折射) temp，再拷回 cameraColor
        cmd.Blit(cameraColor.nameID, temp.nameID, mat);
        cmd.Blit(temp.nameID, cameraColor.nameID);
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Cleanup()
    {
        temp?.Release();
        temp = null;
    }
}
