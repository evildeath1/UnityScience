using UnityEngine;

/// <summary>
/// 单个 2D 点光源的演示组件，挂在子物体上即可向 Light2DManager 注册一盏光。
/// 支持运行时调 Inspector 字段立即生效，以及独立的轨道动画参数。
/// 通过 OnEnable/OnDisable 同步注册/注销 — 禁用 GO 或组件即关灯。
/// </summary>
[DisallowMultipleComponent]
public class Light2DSource : MonoBehaviour
{
    [Header("Light2DManager（留空则自动查找场景中的）")]
    public Light2DManager lightManager;

    [Header("光源参数")]
    public Color color = Color.white;
    [Min(0f)] public float radius = 25f;
    [Min(0f)] public float intensity = 1.5f;
    [Tooltip("衰减指数，仅在初始化时生效（运行时改动需重进 Play）")]
    [Min(0f)] public float falloff = 2f;
    [Range(0f, 5f)] public float softness = 0.5f;
    [Tooltip("该灯的阴影绝对覆盖色：Composite 阶段 lerp 到此色，alpha=0 时退化为纯黑可视化")]
    public Color shadowColor = Color.black;

    [Header("轨道动画（可选）")]
    public bool useOrbit = false;
    [Tooltip("轨道中心；留空则绕世界原点")]
    public Transform orbitCenter;
    [Min(0f)] public float orbitRadius = 15f;
    public float orbitSpeedDegPerSec = 20f;
    public float initialAngleDeg = 0f;

    private int lightId = -1;
    private float currentAngleDeg;
    private Vector3 lastPosition;

    // 上一帧 Inspector 值，用于变化检测
    private Color lastColor;
    private float lastRadius;
    private float lastIntensity;
    private float lastSoftness;
    private Color lastShadowColor;

    // Start 跑过后才允许 OnEnable 主动注册；避免跨 MB 的 Awake 顺序竞争（Manager.data 尚未初始化时调 AddLight）。
    private bool started;

    private void Awake()
    {
        if (lightManager == null)
            lightManager = FindAnyObjectByType<Light2DManager>();
        currentAngleDeg = initialAngleDeg;
    }

    private void Start()
    {
        if (lightManager == null)
        {
            Debug.LogWarning($"[Light2DSource] {name} 未找到 Light2DManager，跳过注册。", this);
            return;
        }

        started = true;
        // 首帧的 OnEnable 在 Start 之前跑，那时 started=false 已跳过，这里补做首次注册
        Register();
    }

    private void OnEnable()
    {
        // 仅在 Start 已跑过的二次/N 次启用时执行；首次启用走 Start 的注册路径，
        // 避免 Light2DManager.Awake 未跑完时调 AddLight。
        if (started && lightId < 0)
            Register();
    }

    private void OnDisable()
    {
        if (lightId >= 0)
            Unregister();
    }

    private void OnDestroy()
    {
        // 兜底：Application 退出等场景下 OnDisable 不保证一定先跑
        if (lightId >= 0)
            Unregister();
    }

    private void Register()
    {
        if (lightManager == null) return;

        Vector2 startPos;
        if (useOrbit)
        {
            startPos = ComputeOrbitPosition(currentAngleDeg);
            transform.position = new Vector3(startPos.x, startPos.y, transform.position.z);
        }
        else
        {
            startPos = transform.position;
        }

        lightId = lightManager.AddLight(startPos, color, radius, intensity, falloff, softness, shadowColor);
        if (lightId < 0)
        {
            Debug.LogWarning($"[Light2DSource] {name} 注册光源失败（容量已满？）。", this);
            return;
        }

        lastPosition = transform.position;
        lastColor = color;
        lastRadius = radius;
        lastIntensity = intensity;
        lastSoftness = softness;
        lastShadowColor = shadowColor;
    }

    private void Unregister()
    {
        if (lightManager != null)
            lightManager.RemoveLight(lightId);
        lightId = -1;
    }

    private void Update()
    {
        if (lightManager == null || lightId < 0) return;

        // 位置：轨道动画 or 手动拖动
        if (useOrbit)
        {
            currentAngleDeg += orbitSpeedDegPerSec * Time.deltaTime;
            Vector2 pos = ComputeOrbitPosition(currentAngleDeg);
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
            lightManager.SetLightPosition(lightId, pos);
            lastPosition = transform.position;
        }
        else if (transform.position != lastPosition)
        {
            Vector2 pos = transform.position;
            lightManager.SetLightPosition(lightId, pos);
            lastPosition = transform.position;
        }

        // 参数变化检测：让 Inspector 实时调参生效
        if (color != lastColor)
        {
            lightManager.SetLightColor(lightId, color);
            lastColor = color;
        }
        if (!Mathf.Approximately(radius, lastRadius))
        {
            lightManager.SetLightRadius(lightId, radius);
            lastRadius = radius;
        }
        if (!Mathf.Approximately(intensity, lastIntensity))
        {
            lightManager.SetLightIntensity(lightId, intensity);
            lastIntensity = intensity;
        }
        if (!Mathf.Approximately(softness, lastSoftness))
        {
            lightManager.SetLightSoftness(lightId, softness);
            lastSoftness = softness;
        }
        if (shadowColor != lastShadowColor)
        {
            lightManager.SetShadowColor(lightId, shadowColor);
            lastShadowColor = shadowColor;
        }
    }

    private Vector2 ComputeOrbitPosition(float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        Vector2 center = orbitCenter != null ? (Vector2)orbitCenter.position : Vector2.zero;
        return center + new Vector2(Mathf.Cos(rad) * orbitRadius, Mathf.Sin(rad) * orbitRadius);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(color.r, color.g, color.b, 0.6f);
        // 在 XY 平面画半径圆环
        const int seg = 48;
        Vector3 prev = transform.position + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= seg; i++)
        {
            float a = (i / (float)seg) * Mathf.PI * 2f;
            Vector3 cur = transform.position + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
            Gizmos.DrawLine(prev, cur);
            prev = cur;
        }

        // useOrbit 时画出轨道
        if (useOrbit)
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
            Vector3 oc = orbitCenter != null ? orbitCenter.position : Vector3.zero;
            prev = oc + new Vector3(orbitRadius, 0f, 0f);
            for (int i = 1; i <= seg; i++)
            {
                float a = (i / (float)seg) * Mathf.PI * 2f;
                Vector3 cur = oc + new Vector3(Mathf.Cos(a) * orbitRadius, Mathf.Sin(a) * orbitRadius, 0f);
                Gizmos.DrawLine(prev, cur);
                prev = cur;
            }
        }
    }
}
