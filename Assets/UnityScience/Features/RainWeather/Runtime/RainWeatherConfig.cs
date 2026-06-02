using UnityEngine;

/// <summary>
/// 2D 雨水天气全局配置，以 ScriptableObject 形式存储。
/// 覆盖：强度过渡、多层雨丝、镜头水珠折射、湿润压暗、雷电、地面涟漪/积水的全部可调参数。
/// 贴图由 Tools/UnityScience/RainWeather/Generate Textures 程序化生成并回填。
/// </summary>
[CreateAssetMenu(fileName = "RainWeatherConfig", menuName = "UnityScience/RainWeather/Config")]
public sealed class RainWeatherConfig : ScriptableObject
{
    [Header("贴图（程序化生成）")]
    [Tooltip("雨丝条纹图（竖向条纹，横向 Repeat，纵向滚动无缝）")]
    public Texture2D rainTex;

    [Tooltip("噪声图（tileable fBm，供雨丝横向抖动 + 地面湿润扰动）")]
    public Texture2D noiseTex;

    [Header("强度与过渡")]
    [Range(0f, 1f)]
    [Tooltip("起始强度：0=晴 1=暴雨")]
    public float defaultIntensity = 0.6f;

    [Tooltip("晴↔暴雨默认过渡时长（秒），也用于 SetWeather 未指定时长时")]
    public float transitionDuration = 3f;

    [Header("雨丝（三层叠加营造景深；xy=tiling, zw=speed）")]
    [Tooltip("近层：tiling 较小、速度较慢")]
    public Vector4 layer1 = new Vector4(1.0f, 6f, 0f, 1.2f);

    [Tooltip("中层")]
    public Vector4 layer2 = new Vector4(1.6f, 9f, 0f, 1.8f);

    [Tooltip("远层：tiling 较大、速度较快")]
    public Vector4 layer3 = new Vector4(2.4f, 13f, 0f, 2.6f);

    [Tooltip("风向倾角（雨丝斜率，正=向右倾）")]
    public float windTilt = 0.15f;

    [Tooltip("雨丝横向噪声抖动幅度")]
    public float windJitter = 0.06f;

    [Tooltip("雨丝叠加到画面的亮度")]
    public float rainBrightness = 0.28f;

    [Header("镜头水珠 + 折射")]
    [Tooltip("屏幕水珠网格密度（仅控制数量，大小由 dropletSize 决定）")]
    public float dropletDensity = 8f;

    [Tooltip("水珠屏幕空间半径（仅控制大小，与密度无关）")]
    public float dropletSize = 0.0375f;

    [Tooltip("纵向拉伸：1=正圆，>1=向下拉长的水滴形")]
    public float dropletStretch = 1f;

    [Range(0f, 0.95f)]
    [Tooltip("边缘软硬：0=锐利清晰水珠，趋近 1=柔和雾化")]
    public float dropletSoftness = 0.83f;

    [Tooltip("x=水珠下滑速度 y=拖尾长度（随 dropletSize 按比例缩放）")]
    public Vector2 dropFall = new Vector2(0.6f, 0.25f);

    [Tooltip("折射 UV 偏移强度（水珠/雨丝扰动背景）")]
    public float refractStrength = 0.025f;

    [Header("湿润压暗")]
    [Tooltip("rgb=冷色调（与场景相乘），a=压暗权重")]
    public Color wetTint = new Color(0.55f, 0.6f, 0.7f, 0.5f);

    [Header("雷电")]
    [Tooltip("随机触发间隔区间（秒）：x=最小 y=最大")]
    public Vector2 lightningInterval = new Vector2(6f, 14f);

    [Tooltip("闪白衰减速度（越大越短促）")]
    public float lightningDecay = 6f;

    [Header("地面涟漪 / 积水（RainGroundSurface 默认值）")]
    [Tooltip("世界坐标 → 涟漪格 uv 缩放")]
    public Vector2 rippleTiling = new Vector2(1f, 1f);

    [Tooltip("涟漪扩散速度")]
    public float rippleSpeed = 1.2f;

    [Tooltip("涟漪强度")]
    public float rippleStrength = 0.4f;

    [Tooltip("涟漪环频率（越大环越密）")]
    public float rippleFreq = 18f;

    [Tooltip("积水底色（rgb），a=最大不透明度（随强度淡入）")]
    public Color puddleTint = new Color(0.2f, 0.25f, 0.3f, 0.6f);

    [Tooltip("湿润反光强度")]
    public float wetGloss = 0.5f;
}
