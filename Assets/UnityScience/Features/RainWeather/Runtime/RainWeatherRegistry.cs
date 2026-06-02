using UnityEngine;

/// <summary>
/// RainWeatherController 注册中介：让 URP 子 asmdef 的 RainWeatherComposePass 在不反向依赖的前提下，
/// 拿到「当前活跃天气控制器」及其全屏雨材质（ActiveMaterial）。
/// 放主 Runtime（references 为空，Feature 独立性硬规则）；Controller 的 OnEnable/OnDisable 自行注册/注销。
/// 全场景常态单个 Controller；后 enable 者覆盖（Active 取最后一个 enable 的）。
/// </summary>
public static class RainWeatherRegistry
{
    /// <summary>当前活跃的天气控制器；无则 null。</summary>
    public static RainWeatherController Active { get; private set; }

    /// <summary>有活跃控制器即 1，否则 0。RendererFeature 据此零开销跳过。</summary>
    public static int Count => Active != null ? 1 : 0;

    /// <summary>当前活跃控制器的全屏雨材质；无则 null。供 RenderPass 取用。</summary>
    public static Material ActiveMaterial => Active != null ? Active.RainMaterial : null;

    /// <summary>当前雨势强度（0=晴 1=暴雨）；无控制器则 0。RendererFeature 据此在晴天跳过整个 Pass。</summary>
    public static float ActiveIntensity => Active != null ? Active.CurrentIntensity : 0f;

    public static void Register(RainWeatherController c)
    {
        if (c != null) Active = c;
    }

    public static void Unregister(RainWeatherController c)
    {
        if (Active == c) Active = null;
    }
}
