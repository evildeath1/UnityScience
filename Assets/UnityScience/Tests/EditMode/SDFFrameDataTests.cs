using NUnit.Framework;
using UnityEngine;

public class SDFFrameDataTests
{
    private SDFFrameData CreateTestData(int frameCount, float fps)
    {
        var data = ScriptableObject.CreateInstance<SDFFrameData>();
        data.frameCount = frameCount;
        data.fps = fps;
        data.sdfMaxDistance = 16f;
        data.frameUVs = new Vector4[frameCount];
        for (int i = 0; i < frameCount; i++)
            data.frameUVs[i] = new Vector4(i * 0.25f, 0f, 0.25f, 1f);
        return data;
    }

    [Test]
    public void GetFrameInterpolation_TimeZero_ReturnsFirstFrame()
    {
        var data = CreateTestData(10, 10f);
        data.GetFrameInterpolation(0f, false, out int frameA, out int frameB, out float t);
        Assert.AreEqual(0, frameA);
        Assert.AreEqual(1, frameB);
        Assert.AreEqual(0f, t, 0.001f);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_MidFrame_ReturnsCorrectLerp()
    {
        var data = CreateTestData(10, 10f);
        data.GetFrameInterpolation(0.15f, false, out int frameA, out int frameB, out float t);
        Assert.AreEqual(1, frameA);
        Assert.AreEqual(2, frameB);
        Assert.AreEqual(0.5f, t, 0.001f);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_EndOfAnimation_ClampsNonLoop()
    {
        var data = CreateTestData(10, 10f);
        data.GetFrameInterpolation(5f, false, out int frameA, out int frameB, out float t);
        Assert.AreEqual(9, frameA);
        Assert.AreEqual(9, frameB);
        Assert.AreEqual(0f, t, 0.001f);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_Loop_Wraps()
    {
        var data = CreateTestData(10, 10f); // loop duration = 10/10 = 1.0s
        data.GetFrameInterpolation(1.15f, true, out int frameA, out int frameB, out float t);
        // 1.15 mod 1.0 = 0.15, frameFloat = 1.5
        Assert.AreEqual(1, frameA);
        Assert.AreEqual(2, frameB);
        Assert.AreEqual(0.5f, t, 0.02f);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_Loop_LastFrameWrapsToFirst()
    {
        var data = CreateTestData(4, 10f);
        data.GetFrameInterpolation(0.29f, true, out int frameA, out int frameB, out float t);
        Assert.AreEqual(2, frameA);
        Assert.AreEqual(3, frameB);
        Assert.AreEqual(0.9f, t, 0.02f);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_SingleFrame_ReturnsZero()
    {
        var data = CreateTestData(1, 10f);
        data.GetFrameInterpolation(0.5f, false, out int frameA, out int frameB, out float t);
        Assert.AreEqual(0, frameA);
        Assert.AreEqual(0, frameB);
        Assert.AreEqual(0f, t, 0.001f);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_ZeroFps_ReturnsZero()
    {
        var data = CreateTestData(10, 0f);
        data.GetFrameInterpolation(0.5f, false, out int frameA, out int frameB, out float t);
        Assert.AreEqual(0, frameA);
        Assert.AreEqual(0, frameB);
        Assert.AreEqual(0f, t, 0.001f);
        Object.DestroyImmediate(data);
    }
}
