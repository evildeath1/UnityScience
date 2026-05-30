using NUnit.Framework;
using UnityEngine;

/// <summary>
/// RainWeather EditMode 冒烟测试：不依赖 URP 渲染，验证 Registry 注册/注销
/// 与强度过渡纯函数 StepIntensity 的数学正确性。
/// </summary>
public class RainWeatherTests
{
    [SetUp]
    public void ClearRegistry()
    {
        // 每个用例前清空 Registry，避免相互污染
        while (RainWeatherRegistry.Count > 0)
            RainWeatherRegistry.Unregister(RainWeatherRegistry.Active);
    }

    [Test]
    public void Registry_StartsEmpty()
    {
        Assert.AreEqual(0, RainWeatherRegistry.Count);
        Assert.IsNull(RainWeatherRegistry.ActiveMaterial);
    }

    [Test]
    public void Register_Null_Ignored()
    {
        RainWeatherRegistry.Register(null);
        Assert.AreEqual(0, RainWeatherRegistry.Count);
    }

    [Test]
    public void Controller_Registers_On_Enable_And_Unregisters_On_Destroy()
    {
        var go = new GameObject("rain");
        go.AddComponent<RainWeatherController>(); // OnEnable 注册
        Assert.AreEqual(1, RainWeatherRegistry.Count);

        Object.DestroyImmediate(go);              // OnDisable 注销
        Assert.AreEqual(0, RainWeatherRegistry.Count);
    }

    [Test]
    public void Config_CreateInstance_NotNull()
    {
        var cfg = ScriptableObject.CreateInstance<RainWeatherConfig>();
        Assert.IsNotNull(cfg);
        Object.DestroyImmediate(cfg);
    }

    [Test]
    public void StepIntensity_Approaches_Target_Without_Overshoot()
    {
        // speed=1（1 秒过渡 1.0），dt=0.5 → 一步走 0.5
        float v = RainWeatherController.StepIntensity(0f, 1f, 1f, 0.5f);
        Assert.AreEqual(0.5f, v, 1e-5f);

        // 再走一步到达且不过冲
        v = RainWeatherController.StepIntensity(v, 1f, 1f, 0.5f);
        Assert.AreEqual(1.0f, v, 1e-5f);

        // 已到达后保持
        v = RainWeatherController.StepIntensity(v, 1f, 1f, 0.5f);
        Assert.AreEqual(1.0f, v, 1e-5f);
    }

    [Test]
    public void StepIntensity_Clamped_To_Unit_Range()
    {
        // 即使目标/步长越界，结果仍 clamp 到 [0,1]
        float v = RainWeatherController.StepIntensity(0.9f, 5f, 100f, 1f);
        Assert.AreEqual(1.0f, v, 1e-5f);

        v = RainWeatherController.StepIntensity(0.1f, -5f, 100f, 1f);
        Assert.AreEqual(0.0f, v, 1e-5f);
    }
}
