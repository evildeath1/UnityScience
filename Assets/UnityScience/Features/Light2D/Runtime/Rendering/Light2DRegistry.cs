using System.Collections.Generic;

/// <summary>
/// Light2DManager 注册中介：让 URP 子 asmdef 的 RendererFeature 能在不引用 Light2DManager 实现细节的情况下取到全部活跃 Manager。
/// 放在主 Light2D Runtime 里、不依赖 URP，从而保持 UnityScience.Light2D 的 asmdef references 为空（Feature 独立性硬规则）。
/// Manager.OnEnable/OnDisable 自行 Register/Unregister。
/// </summary>
public static class Light2DRegistry
{
    public static readonly List<Light2DManager> Managers = new List<Light2DManager>();

    public static void Register(Light2DManager m)
    {
        if (m == null) return;
        if (!Managers.Contains(m)) Managers.Add(m);
    }

    public static void Unregister(Light2DManager m)
    {
        if (m == null) return;
        Managers.Remove(m);
    }
}
