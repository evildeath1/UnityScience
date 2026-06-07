using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Afterimage EditMode 测试：喷发判定 ShouldEmit + 淡出透明度 FadedAlpha。
/// </summary>
public class AfterimageTests
{
    // ---------- ShouldEmit ----------

    [Test]
    public void ShouldEmit_DistanceAndSpeedMet_ReturnsTrue()
    {
        // 逐帧位移 0.3（dt=0.1 → 速度 3 ≥ minSpeed）；自上次喷发位移 0.3 ≥ emitDistance 0.25
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.3f, 0f),
            0.1f, 0.25f, 0.5f, 5f, out bool teleport);
        Assert.IsTrue(emit);
        Assert.IsFalse(teleport);
    }

    [Test]
    public void ShouldEmit_DistanceTooSmall_ReturnsFalse()
    {
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.1f, 0f),
            0.1f, 0.25f, 0.5f, 5f, out _);
        Assert.IsFalse(emit);
    }

    [Test]
    public void ShouldEmit_SpeedTooLow_ReturnsFalse()
    {
        // 逐帧位移 0.3 但 dt=1 → 速度 0.3 < minSpeed 0.5；即便距离够也不喷
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.3f, 0f),
            1.0f, 0.25f, 0.5f, 5f, out _);
        Assert.IsFalse(emit);
    }

    [Test]
    public void ShouldEmit_Teleport_ReturnsFalseAndFlags()
    {
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 0f),
            0.1f, 0.25f, 0.5f, 5f, out bool teleport);
        Assert.IsFalse(emit);
        Assert.IsTrue(teleport);
    }

    [Test]
    public void ShouldEmit_ZeroDeltaTime_ReturnsFalse()
    {
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1f, 0f),
            0f, 0.25f, 0.5f, 5f, out _);
        Assert.IsFalse(emit);
    }

    // ---------- FadedAlpha ----------

    [Test]
    public void FadedAlpha_AtStart_ReturnsStartAlpha()
    {
        var curve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        float a = AfterimageUtil.FadedAlpha(0f, 0.5f, 0.6f, curve);
        Assert.AreEqual(0.6f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_AtEnd_ReturnsZero()
    {
        var curve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        float a = AfterimageUtil.FadedAlpha(0.5f, 0.5f, 0.6f, curve);
        Assert.AreEqual(0f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_BeyondLifetime_Clamped()
    {
        var curve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        float a = AfterimageUtil.FadedAlpha(10f, 0.5f, 0.6f, curve);
        Assert.AreEqual(0f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_NullCurve_UsesLinearFalloff()
    {
        // t=0.25/0.5=0.5 → (1-0.5)=0.5 → 0.6*0.5=0.3
        float a = AfterimageUtil.FadedAlpha(0.25f, 0.5f, 0.6f, null);
        Assert.AreEqual(0.3f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_ZeroLifetime_ReturnsZero()
    {
        float a = AfterimageUtil.FadedAlpha(0f, 0f, 0.6f, null);
        Assert.AreEqual(0f, a, 1e-4f);
    }
}
