using UnityEngine;

/// <summary>
/// 2D 雨水天气统一控制器（一个场景挂一个）。
/// 维护当前/目标强度（线性过渡）与雷电随机触发；每帧（LateUpdate）把参数推到「全屏雨材质」，
/// 并用 Shader.SetGlobalFloat 推 _GlobalRainIntensity 给地面材质（RainGround）。
/// 通过 RainWeatherRegistry 暴露材质给 URP 的 RainWeatherComposePass。
/// 注：默认仅 PlayMode 生效（无 ExecuteAlways）；编辑器下不预览雨效。
/// </summary>
[DisallowMultipleComponent]
public sealed class RainWeatherController : MonoBehaviour
{
    /// <summary>画质档：控制水珠邻域采样数/层数与雨丝噪声采样，按平台权衡性能与表现。</summary>
    public enum RainQuality { High, Medium, Low }

    [Header("配置")]
    [Tooltip("RainWeatherConfig：全部可调参数")]
    public RainWeatherConfig config;

    [Tooltip("画质档：High=桌面满质量(3x3+双层水珠)；Medium=2x2 邻域；Low=2x2+单层水珠(WebGL/移动)。运行时可切。")]
    public RainQuality quality = RainQuality.High;

    /// <summary>全屏雨后处理材质（运行时实例），供 RainWeatherComposePass 取用。</summary>
    public Material RainMaterial { get; private set; }

    /// <summary>当前强度（每帧向目标过渡，0=晴 1=暴雨）。</summary>
    public float CurrentIntensity => currentIntensity;

    private float currentIntensity;
    private float targetIntensity;
    private float transitionSpeed = 1f;
    private float lightningFlash;
    private float nextLightningTime;
    private bool warnedMissingTex;   // 贴图缺失只警告一次，避免每帧刷屏
    private RainQuality lastQuality = (RainQuality)(-1);  // 强制首帧应用关键字

    // 画质档 shader 关键字（与 RainWeather.shader 的 multi_compile_local 对应）
    private const string KwMedium = "RAIN_QUALITY_MEDIUM";
    private const string KwLow = "RAIN_QUALITY_LOW";

    // Shader 属性 ID 缓存（避免每帧字符串查找）
    private static readonly int IdRainTex = Shader.PropertyToID("_RainTex");
    private static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
    private static readonly int IdIntensity = Shader.PropertyToID("_RainIntensity");
    private static readonly int IdWindTilt = Shader.PropertyToID("_WindTilt");
    private static readonly int IdLayer1 = Shader.PropertyToID("_Layer1");
    private static readonly int IdLayer2 = Shader.PropertyToID("_Layer2");
    private static readonly int IdLayer3 = Shader.PropertyToID("_Layer3");
    private static readonly int IdRainBrightness = Shader.PropertyToID("_RainBrightness");
    private static readonly int IdDropletDensity = Shader.PropertyToID("_DropletDensity");
    private static readonly int IdDropletSize = Shader.PropertyToID("_DropletSize");
    private static readonly int IdDropletStretch = Shader.PropertyToID("_DropletStretch");
    private static readonly int IdDropletSoftness = Shader.PropertyToID("_DropletSoftness");
    private static readonly int IdDropFall = Shader.PropertyToID("_DropFall");
    private static readonly int IdRefract = Shader.PropertyToID("_RefractStrength");
    private static readonly int IdWetTint = Shader.PropertyToID("_WetTint");
    private static readonly int IdFlash = Shader.PropertyToID("_LightningFlash");
    private static readonly int IdGlobalIntensity = Shader.PropertyToID("_GlobalRainIntensity");

    private void OnEnable()
    {
        EnsureMaterial();
        if (config != null)
        {
            currentIntensity = targetIntensity = Mathf.Clamp01(config.defaultIntensity);
            transitionSpeed = config.transitionDuration > 0.001f ? 1f / config.transitionDuration : 1000f;
            ScheduleNextLightning();
        }
        // 材质创建失败（shader 缺失）则不注册，避免 Registry.Count=1 但 ActiveMaterial=null 的误导态
        if (RainMaterial != null)
        {
            ApplyQuality();
            RainWeatherRegistry.Register(this);
        }
    }

    /// <summary>按 quality 切换 shader 关键字（仅档位变化时调用，避免每帧 keyword churn）。</summary>
    private void ApplyQuality()
    {
        if (RainMaterial == null || quality == lastQuality) return;
        RainMaterial.DisableKeyword(KwMedium);
        RainMaterial.DisableKeyword(KwLow);
        if (quality == RainQuality.Medium) RainMaterial.EnableKeyword(KwMedium);
        else if (quality == RainQuality.Low) RainMaterial.EnableKeyword(KwLow);
        lastQuality = quality;
    }

    private void OnDisable()
    {
        RainWeatherRegistry.Unregister(this);
        // 复位全局强度，避免禁用后地面材质（RainGround）仍显示湿润/积水残留
        Shader.SetGlobalFloat(IdGlobalIntensity, 0f);
    }

    private void OnDestroy()
    {
        if (RainMaterial != null)
        {
            if (Application.isPlaying) Destroy(RainMaterial);
            else DestroyImmediate(RainMaterial);
            RainMaterial = null;
        }
    }

    private void EnsureMaterial()
    {
        if (RainMaterial != null) return;
        var sh = Shader.Find("UnityScience/RainWeather");
        if (sh == null)
        {
            // 不 disable 组件（避免 OnEnable 期间触发 OnDisable 重入）；LateUpdate 会因 RainMaterial==null 跳过。
            Debug.LogError("[RainWeather] 找不到 Shader \"UnityScience/RainWeather\"，请确认 RainWeather Feature 已导入。");
            return;
        }
        RainMaterial = new Material(sh) { name = "RainWeather (Runtime)" };
    }

    /// <summary>在 duration 秒内把雨势过渡到 intensity（0=晴 1=暴雨）。</summary>
    public void SetWeather(float intensity, float duration)
    {
        targetIntensity = Mathf.Clamp01(intensity);
        transitionSpeed = duration > 0.001f ? 1f / duration : 1000f;
    }

    /// <summary>立即触发一次雷电闪白。</summary>
    public void TriggerLightning()
    {
        lightningFlash = 1f;
    }

    private void LateUpdate()
    {
        if (config == null || RainMaterial == null) return;

        ApplyQuality();   // 仅 quality 变化时实际切关键字
        currentIntensity = StepIntensity(currentIntensity, targetIntensity, transitionSpeed, Time.deltaTime);

        // 雷电：到点按当前强度概率触发并重排下一次；闪白线性衰减
        if (Time.time >= nextLightningTime)
        {
            if (currentIntensity > 0.05f && Random.value < currentIntensity)
                TriggerLightning();
            ScheduleNextLightning();
        }
        lightningFlash = Mathf.MoveTowards(lightningFlash, 0f, config.lightningDecay * Time.deltaTime);

        PushParams();
    }

    private void ScheduleNextLightning()
    {
        float min = Mathf.Min(config.lightningInterval.x, config.lightningInterval.y);
        float max = Mathf.Max(config.lightningInterval.x, config.lightningInterval.y);
        nextLightningTime = Time.time + Random.Range(min, max);
    }

    /// <summary>每帧把参数推到全屏雨材质，并用 SetGlobalFloat 把强度共享给地面材质。</summary>
    private void PushParams()
    {
        // 缺贴图时雨丝会回退为黑（无雨丝），水珠/折射/压暗/雷电仍工作；只警告一次
        if ((config.rainTex == null || config.noiseTex == null) && !warnedMissingTex)
        {
            Debug.LogWarning("[RainWeather] config.rainTex / noiseTex 未设置，雨丝不显示；请运行 Tools/UnityScience/RainWeather/Generate Textures。");
            warnedMissingTex = true;
        }

        RainMaterial.SetTexture(IdRainTex, config.rainTex);
        RainMaterial.SetTexture(IdNoiseTex, config.noiseTex);
        RainMaterial.SetFloat(IdIntensity, currentIntensity);
        RainMaterial.SetVector(IdWindTilt, new Vector4(config.windTilt, config.windJitter, 0f, 0f));
        RainMaterial.SetVector(IdLayer1, config.layer1);
        RainMaterial.SetVector(IdLayer2, config.layer2);
        RainMaterial.SetVector(IdLayer3, config.layer3);
        RainMaterial.SetFloat(IdRainBrightness, config.rainBrightness);
        RainMaterial.SetFloat(IdDropletDensity, config.dropletDensity);
        RainMaterial.SetFloat(IdDropletSize, config.dropletSize);
        RainMaterial.SetFloat(IdDropletStretch, config.dropletStretch);
        RainMaterial.SetFloat(IdDropletSoftness, config.dropletSoftness);
        RainMaterial.SetVector(IdDropFall, new Vector4(config.dropFall.x, config.dropFall.y, 0f, 0f));
        RainMaterial.SetFloat(IdRefract, config.refractStrength);
        RainMaterial.SetColor(IdWetTint, config.wetTint);
        RainMaterial.SetFloat(IdFlash, lightningFlash);

        // 地面材质共享强度（全局名与全屏材质属性区分，避免互相污染）
        Shader.SetGlobalFloat(IdGlobalIntensity, currentIntensity);
    }

    /// <summary>纯函数：强度朝目标线性逼近并 clamp 到 [0,1]（可单测，不依赖 Update 时序）。</summary>
    public static float StepIntensity(float current, float target, float speed, float dt)
    {
        return Mathf.Clamp01(Mathf.MoveTowards(current, target, speed * dt));
    }
}
