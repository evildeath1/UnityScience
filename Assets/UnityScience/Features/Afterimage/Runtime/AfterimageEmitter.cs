using UnityEngine;

/// <summary>
/// 通用残影发射器：挂在任意带 SpriteRenderer 的物体上，移动时自动在身后喷发逐渐淡出的残影拷贝；
/// 也可手动调 EmitBurst() 在冲刺/技能瞬间强制喷发。管线无关、运行时零分配、WebGL 兼容。
/// </summary>
[AddComponentMenu("UnityScience/Afterimage/Afterimage Emitter")]
public class AfterimageEmitter : MonoBehaviour
{
    [Header("源")]
    [Tooltip("残影采样的源 SpriteRenderer；留空则自动取同物体上的。")]
    public SpriteRenderer source;

    [Header("喷发")]
    [Tooltip("每移动多少世界单位喷一个残影。")]
    public float emitDistance = 0.25f;
    [Tooltip("低于此速度（世界单位/秒）不自动喷发。")]
    public float minSpeed = 0.5f;
    [Tooltip("单帧移动超过此值视为瞬移，跳过喷发以免刷一长串。")]
    public float maxStepDistance = 5f;

    [Header("外观")]
    [Tooltip("单个残影存活秒数。")]
    public float lifetime = 0.5f;
    [Tooltip("残影起始透明度。")]
    [Range(0f, 1f)] public float startAlpha = 0.6f;
    [Tooltip("透明度随归一化寿命（0→1）的衰减曲线。")]
    public AnimationCurve fadeCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
    [Tooltip("染色色。")]
    public Color tintColor = new Color(0.6f, 0.9f, 1f, 1f);
    [Tooltip("染色强度：0=保留原色，1=完全染成染色色。")]
    [Range(0f, 1f)] public float tintStrength = 0.5f;
    [Tooltip("混合模式：Alpha 常规半透明 / Additive 加色发光。")]
    public AfterimageBlendMode blendMode = AfterimageBlendMode.Alpha;
    [Tooltip("残影排序序相对源的偏移（负数=渲染在源身后）。")]
    public int sortingOrderOffset = -1;

    private Vector2 lastEmitPos;
    private Vector2 prevFramePos;

    private void Reset()
    {
        source = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        Vector2 p = transform.position;
        lastEmitPos = p;
        prevFramePos = p;
    }

    private void LateUpdate()
    {
        Vector2 cur = transform.position;
        if (AfterimageUtil.ShouldEmit(lastEmitPos, prevFramePos, cur, Time.deltaTime,
                emitDistance, minSpeed, maxStepDistance, out bool teleport))
        {
            Emit();
            lastEmitPos = cur;
        }
        else if (teleport)
        {
            lastEmitPos = cur; // 瞬移：重置基准，不喷
        }
        prevFramePos = cur;
    }

    /// <summary>无视距离/速度门限，立即强制喷发一个残影（供冲刺/技能调用）。</summary>
    public void EmitBurst()
    {
        Emit();
        lastEmitPos = transform.position;
    }

    private void Emit()
    {
        if (source == null || source.sprite == null || !source.enabled) return;

        var t = source.transform;
        var snap = new GhostSnapshot
        {
            sprite = source.sprite,
            position = t.position,
            rotation = t.rotation,
            scale = t.lossyScale,
            flipX = source.flipX,
            flipY = source.flipY,
            sortingLayerID = source.sortingLayerID,
            sortingOrder = source.sortingOrder + sortingOrderOffset,
            baseColor = source.color,
            lifetime = lifetime,
            startAlpha = startAlpha,
            tintColor = tintColor,
            tintStrength = tintStrength,
            blendMode = blendMode,
            fadeCurve = fadeCurve,
        };
        AfterimagePool.Instance.Spawn(snap);
    }
}
