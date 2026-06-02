using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Glass2D EditMode 测试：降采样尺寸计算 + 注册表去重。
/// </summary>
public class Glass2DTests
{
    [Test]
    public void CalcDownsampledSize_Full_ReturnsSameSize()
    {
        Glass2DUtil.CalcDownsampledSize(1920, 1080, Glass2DDownsample.Full, out int w, out int h);
        Assert.AreEqual(1920, w);
        Assert.AreEqual(1080, h);
    }

    [Test]
    public void CalcDownsampledSize_Half_HalvesSize()
    {
        Glass2DUtil.CalcDownsampledSize(1920, 1080, Glass2DDownsample.Half, out int w, out int h);
        Assert.AreEqual(960, w);
        Assert.AreEqual(540, h);
    }

    [Test]
    public void CalcDownsampledSize_Quarter_QuartersSize()
    {
        Glass2DUtil.CalcDownsampledSize(1920, 1080, Glass2DDownsample.Quarter, out int w, out int h);
        Assert.AreEqual(480, w);
        Assert.AreEqual(270, h);
    }

    [Test]
    public void CalcDownsampledSize_NeverReturnsZero()
    {
        Glass2DUtil.CalcDownsampledSize(1, 1, Glass2DDownsample.Quarter, out int w, out int h);
        Assert.AreEqual(1, w);
        Assert.AreEqual(1, h);
    }

    [SetUp]
    public void ClearRegistry()
    {
        Glass2DRegistry.Surfaces.Clear();
    }

    [Test]
    public void Registry_RegisterNull_Ignored()
    {
        Glass2DRegistry.Register(null);
        Assert.AreEqual(0, Glass2DRegistry.Count);
    }

    [Test]
    public void Registry_StartsEmpty()
    {
        Assert.AreEqual(0, Glass2DRegistry.Count);
    }

    [Test]
    public void Registry_ComponentRegistersOnEnable_AndDedupes()
    {
        var go = new GameObject("GlassTest");
        var surface = go.AddComponent<Glass2DSurface>(); // OnEnable 自动注册一次
        Assert.AreEqual(1, Glass2DRegistry.Count);

        Glass2DRegistry.Register(surface);               // 重复注册被去重
        Assert.AreEqual(1, Glass2DRegistry.Count);

        Glass2DRegistry.Unregister(surface);
        Assert.AreEqual(0, Glass2DRegistry.Count);

        Object.DestroyImmediate(go);
    }
}
