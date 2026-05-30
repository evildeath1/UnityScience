using System.Collections.Generic;

/// <summary>
/// ScreenMirrorSurface 注册中介：让 URP 子 asmdef 的 RendererFeature 在不引用组件实现细节的前提下，
/// 判断"当前是否有活跃镜面"（Count），从而决定是否抓屏。
/// 放在主 Runtime、不依赖 URP，保持 UnityScience.ScreenMirror 的 references 为空（Feature 独立性硬规则）。
/// Surface.OnEnable/OnDisable 自行 Register/Unregister。
/// </summary>
public static class ScreenMirrorRegistry
{
    public static readonly List<ScreenMirrorSurface> Surfaces = new List<ScreenMirrorSurface>();

    public static int Count => Surfaces.Count;

    public static void Register(ScreenMirrorSurface s)
    {
        if (s == null) return;
        if (!Surfaces.Contains(s)) Surfaces.Add(s);
    }

    public static void Unregister(ScreenMirrorSurface s)
    {
        if (s == null) return;
        Surfaces.Remove(s);
    }
}
