using UnityEngine;

/// <summary>
/// 视野跟随揭示组件：每帧把自身 transform 周围圆形半径内的格子标记为"在视野内"，
/// 由 FogOfWarManager 在 LateUpdate 中做差集，自动启动新进格的正向溶解与退出格的反向回云。
///
/// 多 Viewer 可同时挂在不同 Transform 上，重叠区域只在所有 Viewer 都离开后才回云。
/// 演示场景直接挂在 SceneBuilder 生成的黄色方块上；enableInput 打开后用 WASD/方向键驱动。
/// </summary>
[DisallowMultipleComponent]
public sealed class FogOfWarViewer : MonoBehaviour
{
    // visionRadius<=0 且 Config.defaultVisionRadius<=0 时的最终兜底半径（米）
    private const float DefaultFallbackRadius = 6f;

    [Header("引用")]
    [Tooltip("迷雾管理器；留空时 Awake 自动 FindAnyObjectByType<FogOfWarManager>()")]
    public FogOfWarManager fog;

    [Header("视野")]
    [Tooltip("视野半径（米）；<=0 时回退到 Config.defaultVisionRadius")]
    [Min(0f)]
    public float visionRadius = 0f;

    [Tooltip("OnEnable 时若 Manager 已初始化则立即揭示一圈，避免首帧出现一闪而过的全黑")]
    public bool revealOnEnable = true;

    [Header("WASD 控制（演示用）")]
    [Tooltip("启用时每帧读取键盘 Horizontal/Vertical 轴，平移本 Transform")]
    public bool enableInput = true;

    [Tooltip("WASD 移动速度（米/秒）")]
    [Min(0f)]
    public float moveSpeed = 8f;

    private void Awake()
    {
        if (fog == null)
        {
            fog = FindAnyObjectByType<FogOfWarManager>();
        }
    }

    private void OnEnable()
    {
        // Awake 顺序不定：若此时 Manager 还未 Initialize，跳过，Update 第一帧自然会处理
        if (revealOnEnable && fog != null && fog.IsInitialized)
        {
            fog.RevealCircle(transform.position, GetEffectiveRadius());
        }
    }

    private void Update()
    {
        if (fog == null || !fog.IsInitialized) return;

        if (enableInput && moveSpeed > 0f)
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            if (h != 0f || v != 0f)
            {
                Vector3 delta = new Vector3(h, v, 0f);
                if (delta.sqrMagnitude > 1f) delta.Normalize();
                transform.position += delta * (moveSpeed * Time.deltaTime);
            }
        }

        fog.RevealCircle(transform.position, GetEffectiveRadius());
    }

    private float GetEffectiveRadius()
    {
        if (visionRadius > 0f) return visionRadius;
        if (fog != null && fog.config != null && fog.config.defaultVisionRadius > 0f)
        {
            return fog.config.defaultVisionRadius;
        }
        return DefaultFallbackRadius;
    }

    private void OnDrawGizmosSelected()
    {
        float r = GetEffectiveRadius();
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.85f);

        // 画 XY 平面上的圆环
        const int seg = 48;
        Vector3 prev = transform.position + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= seg; i++)
        {
            float ang = (i / (float)seg) * Mathf.PI * 2f;
            Vector3 cur = transform.position + new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f);
            Gizmos.DrawLine(prev, cur);
            prev = cur;
        }
    }
}
