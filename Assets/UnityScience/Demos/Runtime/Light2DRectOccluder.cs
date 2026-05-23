using UnityEngine;

/// <summary>
/// 单个矩形遮挡的演示组件，挂在子物体上即可向 Light2DManager 注册一块矩形遮挡。
/// Transform.position 作为矩形中心，size 在 Inspector 调；运行时移动或改尺寸均会立即同步。
/// 通过 OnEnable/OnDisable 同步注册/注销 — 禁用 GO 或组件即移除遮挡。
/// </summary>
[DisallowMultipleComponent]
public class Light2DRectOccluder : MonoBehaviour
{
    [Header("Light2DManager（留空则自动查找场景中的）")]
    public Light2DManager lightManager;

    [Header("矩形遮挡尺寸")]
    public Vector2 size = new Vector2(2f, 2f);

    private int occluderId = -1;
    private Vector3 lastPosition;
    private Vector2 lastSize;

    // Start 跑过后才允许 OnEnable 主动注册；避免跨 MB 的 Awake 顺序竞争（Manager.data 尚未初始化时调 AddOccluderRect）。
    private bool started;

    private void Awake()
    {
        if (lightManager == null)
            lightManager = FindAnyObjectByType<Light2DManager>();
    }

    private void Start()
    {
        if (lightManager == null)
        {
            Debug.LogWarning($"[Light2DRectOccluder] {name} 未找到 Light2DManager，跳过注册。", this);
            return;
        }

        started = true;
        Register();
    }

    private void OnEnable()
    {
        if (started && occluderId < 0)
            Register();
    }

    private void OnDisable()
    {
        if (occluderId >= 0)
            Unregister();
    }

    private void OnDestroy()
    {
        if (occluderId >= 0)
            Unregister();
    }

    private void Register()
    {
        if (lightManager == null) return;

        Vector2 center = transform.position;
        occluderId = lightManager.AddOccluderRect(center, size);
        if (occluderId < 0)
        {
            Debug.LogWarning($"[Light2DRectOccluder] {name} 注册遮挡失败（容量已满？）。", this);
            return;
        }

        lastPosition = transform.position;
        lastSize = size;
    }

    private void Unregister()
    {
        if (lightManager != null)
            lightManager.RemoveOccluder(occluderId);
        occluderId = -1;
    }

    private void Update()
    {
        if (lightManager == null || occluderId < 0) return;

        bool posChanged = transform.position != lastPosition;
        bool sizeChanged = size != lastSize;
        if (posChanged || sizeChanged)
        {
            lightManager.SetOccluderRect(occluderId, transform.position, size);
            lastPosition = transform.position;
            lastSize = size;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(transform.position.x, transform.position.y, 0f),
            new Vector3(size.x, size.y, 0.01f));
    }
}
