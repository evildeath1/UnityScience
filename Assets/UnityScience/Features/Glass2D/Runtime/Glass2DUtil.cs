using UnityEngine;

/// <summary>
/// Glass2D 抓屏纹理降采样档。枚举值即"屏幕尺寸的除数"：Full=1、Half=2、Quarter=4。
/// </summary>
public enum Glass2DDownsample
{
    Full = 2,
    Half = 4,
    Quarter = 8,
}

/// <summary>
/// Glass2D 与 URP 无关的纯逻辑工具，放在主 Runtime（references 为空），
/// 供 URP 子 asmdef 的抓屏/模糊 Pass 调用，同时可被 EditMode 测试覆盖。
/// </summary>
public static class Glass2DUtil
{
    /// <summary>玻璃 Shader 采样的全局锐抓屏纹理名（供折射/染色/裂纹）。</summary>
    public const string GlobalTextureName = "_Glass2DTex";
    /// <summary>锐抓屏纹理 texel size 全局向量名（xy=1/宽高，zw=宽高）。</summary>
    public const string GlobalTexelSizeName = "_Glass2DTexelSize";
    /// <summary>玻璃 Shader 采样的全局模糊纹理名（供毛玻璃）。</summary>
    public const string GlobalBlurTextureName = "_Glass2DBlurTex";
    /// <summary>模糊纹理 texel size 全局向量名。</summary>
    public const string GlobalBlurTexelSizeName = "_Glass2DBlurTexelSize";

    /// <summary>
    /// 按降采样档计算 RT 的宽高。结果至少为 1，避免 0 尺寸 RT。
    /// </summary>
    public static void CalcDownsampledSize(int srcWidth, int srcHeight, Glass2DDownsample mode,
        out int width, out int height)
    {
        int div = Mathf.Max(1, (int)mode);
        width = Mathf.Max(1, srcWidth / div);
        height = Mathf.Max(1, srcHeight / div);
    }
}
