using NUnit.Framework;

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
}
