using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在抓屏之后，把带自定义 LightMode "ScreenMirror" 的镜面物体单独绘制到相机颜色（含深度测试）。
///
/// 为什么需要这个 Pass：URP 2D Renderer 把整个场景（不透明 + 透明）塞在同一个 Render2DLightingPass
/// 里一次画完，没有"不透明已画、透明未画"的中间时点，无法靠 RenderPassEvent 切出"无镜面的场景"。
/// 镜面 Shader 的 Pass 改用主 2D Pass 不识别的 LightMode（见 ScreenMirrorUtil.LightModeTag），
/// 于是主 2D Pass 跳过镜面 → 抓屏纹理干净无镜面 → 无自照反馈；再由本 Pass 在抓屏之后绘制镜面。
///
/// 复用相机 cullResults（镜面在相机剔除遮罩内，照常被剔除收集），按 LightMode 过滤绘制。
/// 该方案与渲染内容无关（3D mesh / 精灵均可），对 3D Universal Renderer 同样成立。
/// </summary>
public class ScreenMirrorDrawPass : ScriptableRenderPass
{
    private static readonly ShaderTagId k_MirrorTag = new ShaderTagId(ScreenMirrorUtil.LightModeTag);

    private RTHandle colorTarget;
    private RTHandle depthTarget;

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var renderer = renderingData.cameraData.renderer;
        colorTarget = renderer.cameraColorTargetHandle;
        depthTarget = renderer.cameraDepthTargetHandle;
        // 绑定相机 color + depth：镜面透明（ZWrite Off）但需与场景深度做遮挡测试。
        ConfigureTarget(colorTarget, depthTarget);
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        // 相机适配性与活跃镜面判断已由 RendererFeature 裁决，此处只做空安全。
        if (colorTarget == null) return;

        // 按自定义 LightMode 过滤，仅绘制镜面 Pass；back-to-front 排序符合透明绘制。
        var drawSettings = CreateDrawingSettings(k_MirrorTag, ref renderingData, SortingCriteria.CommonTransparent);
        var filterSettings = new FilteringSettings(RenderQueueRange.all);
        context.DrawRenderers(renderingData.cullResults, ref drawSettings, ref filterSettings);
    }
}
