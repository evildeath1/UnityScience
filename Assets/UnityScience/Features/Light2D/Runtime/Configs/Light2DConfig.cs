// Assets/UnityScience/Core/Light2DConfig.cs
using UnityEngine;

public enum ShadowShapeType : byte
{
    FromCollider = 0,
    Custom = 1
}

public enum LightRTDownscale : int
{
    Full = 1,
    Half = 2,
    Quarter = 4
}

public enum BlurQuality : int
{
    None = 0,
    Low = 1,
    Medium = 2
}

[CreateAssetMenu(fileName = "Light2DConfig", menuName = "UnityScience/Light2DConfig")]
public class Light2DConfig : ScriptableObject
{
    [Header("环境光")]
    [Tooltip("场景环境光颜色，无光照区域的基底颜色")]
    public Color ambientColor = new Color(0.1f, 0.1f, 0.15f, 1f);

    [Header("容量")]
    [Tooltip("最大光源数量")]
    public int maxLights = 32;

    [Tooltip("最大遮挡物数量（不含 ECS 实体）")]
    public int maxOccluders = 256;

    [Tooltip("每个遮挡物最大边数（圆形近似精度）")]
    public int maxEdgesPerOccluder = 12;

    [Header("阴影")]
    [Tooltip("阴影投射最大距离")]
    public float shadowLength = 50f;

    [Header("渲染")]
    [Tooltip("Light RT 降采样倍率")]
    public LightRTDownscale downscale = LightRTDownscale.Full;

    [Tooltip("软阴影模糊质量")]
    public BlurQuality blurQuality = BlurQuality.None;

    [Tooltip("Kawase blur 偏移量")]
    public float blurOffset = 1.5f;
}
