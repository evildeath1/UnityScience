using System.Collections.Generic;

/// <summary>
/// Glass2DSurface 注册中介：让 URP 子 asmdef 的 RendererFeature 在不引用组件实现细节的前提下，
/// 判断"当前是否有活跃玻璃"（Count），从而决定是否抓屏。
/// 放在主 Runtime、不依赖 URP，保持 UnityScience.Glass2D 的 references 为空（Feature 独立性硬规则）。
/// Surface.OnEnable/OnDisable 自行 Register/Unregister。
/// </summary>
public static class Glass2DRegistry
{
    public static readonly List<Glass2DSurface> Surfaces = new List<Glass2DSurface>();

    public static int Count => Surfaces.Count;

    public static void Register(Glass2DSurface s)
    {
        if (s == null) return;
        if (!Surfaces.Contains(s)) Surfaces.Add(s);
    }

    public static void Unregister(Glass2DSurface s)
    {
        if (s == null) return;
        Surfaces.Remove(s);
    }
}
