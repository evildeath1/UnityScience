using NUnit.Framework;
using UnityEngine;

/// <summary>
/// ScreenMirror EditMode 测试：降采样尺寸计算 + 注册表去重。
/// </summary>
public class ScreenMirrorTests
{
    [Test]
    public void CalcDownsampledSize_Full_ReturnsSameSize()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1920, 1080, ScreenMirrorDownsample.Full,
            out int w, out int h);
        Assert.AreEqual(1920, w);
        Assert.AreEqual(1080, h);
    }

    [Test]
    public void CalcDownsampledSize_Half_HalvesSize()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1920, 1080, ScreenMirrorDownsample.Half,
            out int w, out int h);
        Assert.AreEqual(960, w);
        Assert.AreEqual(540, h);
    }

    [Test]
    public void CalcDownsampledSize_Quarter_QuartersSize()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1920, 1080, ScreenMirrorDownsample.Quarter,
            out int w, out int h);
        Assert.AreEqual(480, w);
        Assert.AreEqual(270, h);
    }

    [Test]
    public void CalcDownsampledSize_NeverReturnsZero()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1, 1, ScreenMirrorDownsample.Quarter,
            out int w, out int h);
        Assert.AreEqual(1, w);
        Assert.AreEqual(1, h);
    }

    [SetUp]
    public void ClearRegistry()
    {
        ScreenMirrorRegistry.Surfaces.Clear();
    }

    [Test]
    public void Registry_RegisterNull_Ignored()
    {
        ScreenMirrorRegistry.Register(null);
        Assert.AreEqual(0, ScreenMirrorRegistry.Count);
    }

    [Test]
    public void Registry_StartsEmpty()
    {
        Assert.AreEqual(0, ScreenMirrorRegistry.Count);
    }

    [Test]
    public void Registry_ComponentRegistersOnEnable_AndDedupes()
    {
        var go = new GameObject("MirrorTest");
        var surface = go.AddComponent<ScreenMirrorSurface>(); // OnEnable 自动注册一次
        Assert.AreEqual(1, ScreenMirrorRegistry.Count);

        ScreenMirrorRegistry.Register(surface);               // 重复注册被去重
        Assert.AreEqual(1, ScreenMirrorRegistry.Count);

        ScreenMirrorRegistry.Unregister(surface);
        Assert.AreEqual(0, ScreenMirrorRegistry.Count);

        Object.DestroyImmediate(go);
    }
}
