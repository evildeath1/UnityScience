using UnityEngine;

/// <summary>
/// ScreenMirror 抓屏纹理降采样档。枚举值即"屏幕尺寸的除数"：Full=1、Half=2、Quarter=4。
/// </summary>
public enum ScreenMirrorDownsample
{
    Full = 1,
    Half = 2,
    Quarter = 4,
}

/// <summary>
/// ScreenMirror 与 URP 无关的纯逻辑工具，放在主 Runtime（references 为空），
/// 供 URP 子 asmdef 的抓屏 Pass 调用，同时可被 EditMode 测试覆盖。
/// </summary>
public static class ScreenMirrorUtil
{
    /// <summary>镜面 Shader 采样的全局抓屏纹理名。</summary>
    public const string GlobalTextureName = "_ScreenMirrorTex";

    /// <summary>镜面 Shader 用的全局 texel size 向量名（xy=1/宽高，zw=宽高）。</summary>
    public const string GlobalTexelSizeName = "_ScreenMirrorTexelSize";

    /// <summary>
    /// 镜面 Shader Pass 的自定义 LightMode 标签。URP 2D Renderer 的主光照 Pass 只识别
    /// "Universal2D"/"SRPDefaultUnlit"/"NormalsRendering"，故带此标签的镜面不会被主 Pass 绘制 ——
    /// 抓屏阶段拿到的是"无镜面的干净场景"，避免镜面自照反馈。镜面改由 ScreenMirrorDrawPass
    /// 在抓屏之后按此标签单独绘制。Shader 端 `Tags { "LightMode" = "ScreenMirror" }` 须与此一致。
    /// </summary>
    public const string LightModeTag = "ScreenMirror";

    /// <summary>
    /// 按降采样档计算抓屏 RT 的宽高。结果至少为 1，避免 0 尺寸 RT。
    /// </summary>
    public static void CalcDownsampledSize(int srcWidth, int srcHeight, ScreenMirrorDownsample mode,
        out int width, out int height)
    {
        int div = Mathf.Max(1, (int)mode);
        width = Mathf.Max(1, srcWidth / div);
        height = Mathf.Max(1, srcHeight / div);
    }
}
