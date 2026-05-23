// Assets/UnityScience/EntityLight2DOccluderAdapter.cs
// 装配代码：把 ECS 实体作为 Light2D 的遮挡数据源。
// 自维护 shadowCasterFlags / shadowShapeTypes 并行数组（不再污染 EntityManager）。
// 同时引用 EntityFramework（EntityManager）和 Light2D（IOccluderProvider/OccluderEdge/ShadowShapeType）。
using UnityEngine;

public class EntityLight2DOccluderAdapter : IOccluderProvider, System.IDisposable
{
    private readonly EntityManager em;
    private readonly bool[] shadowCasterFlags;
    private readonly ShadowShapeType[] shadowShapeTypes;
    private readonly int circleSegments;
    private bool warnedCustomShapeUnsupported;

    // 精确 worst-case：Circle = circleSegments（≤8），AABB 永远 4，每实体上限 = max(circleSegments, 4)。
    // 之前用 maxEdgesPerOccluder 直接相乘会按 12 等更大值过估，导致 shadowSystem 多分配 50% vertices/indices 缓冲。
    public int MaxEdges => em.Capacity * Mathf.Max(circleSegments, 4);

    public EntityLight2DOccluderAdapter(EntityManager em, int maxEdgesPerOccluder)
    {
        this.em = em;
        this.circleSegments = Mathf.Min(maxEdgesPerOccluder, 8);
        this.shadowCasterFlags = new bool[em.Capacity];
        this.shadowShapeTypes = new ShadowShapeType[em.Capacity];
        for (int i = 0; i < em.Capacity; i++)
            shadowShapeTypes[i] = ShadowShapeType.FromCollider;

        // 订阅 EntityManager 的生命周期回调：槽位 Spawn / Despawn 时必须重置自维护的阴影状态，
        // 否则 freeStack 复用旧槽位，新实体会继承旧实体的 ShadowCaster 标记，产生鬼影。
        em.EntitySpawned += ResetSlot;
        em.EntityDespawned += ResetSlot;
    }

    public void Dispose()
    {
        em.EntitySpawned -= ResetSlot;
        em.EntityDespawned -= ResetSlot;
    }

    private void ResetSlot(int idx)
    {
        shadowCasterFlags[idx] = false;
        shadowShapeTypes[idx] = ShadowShapeType.FromCollider;
    }

    /// <summary>
    /// 设置某实体是否参与阴影投射。Spawn 后默认不启用，需显式调用。
    /// 槽位被 Despawn 后会自动复位，无需手动 reset。
    /// </summary>
    public void SetShadowCaster(int entityIdx, bool enabled, ShadowShapeType shape = ShadowShapeType.FromCollider)
    {
        // 防御 Spawn 池耗尽返回 -1 被直接转发的情况；也兜底其他越界 idx，避免抛 IndexOutOfRangeException 掩盖 Spawn 失败语义。
        if ((uint)entityIdx >= (uint)shadowCasterFlags.Length)
        {
            Debug.LogWarning($"[EntityLight2DOccluderAdapter] SetShadowCaster 收到越界 entityIdx={entityIdx} (Capacity={shadowCasterFlags.Length})，已忽略。常见原因：EntityManager.Spawn 池耗尽返回 -1。");
            return;
        }
        if (shape == ShadowShapeType.Custom && !warnedCustomShapeUnsupported)
        {
            // ShadowShapeType.Custom 在本 adapter 没有实现：CollectEdges 会静默跳过该实体，
            // 一次性给出明确警告避免用户排查到死。如需 Custom 形状，请实现自定义 IOccluderProvider。
            Debug.LogWarning("[EntityLight2DOccluderAdapter] 该 adapter 不支持 ShadowShapeType.Custom，相关实体将不投影阴影。如需自定义形状，请实现 IOccluderProvider。");
            warnedCustomShapeUnsupported = true;
        }
        shadowCasterFlags[entityIdx] = enabled;
        shadowShapeTypes[entityIdx] = shape;
    }

    public int CollectEdges(OccluderEdge[] buffer, int writeOffset)
    {
        int written = 0;
        int bufferLen = buffer.Length;
        int cap = em.Capacity;
        var alive = em.AliveFlags;

        // 直接遍历 AliveFlags 做 O(Capacity) 扫描，不调 em.RebuildActiveIndices()。
        // 旧实现会修改 EntityManager 的共享 activeIndices 状态——副作用藏在 IOccluderProvider 实现里，
        // 多 system 共用 EntityManager 时会互相覆盖快照。本 adapter 仅需自己的快照，与全局解耦。
        for (int idx = 0; idx < cap; idx++)
        {
            if (!alive[idx]) continue;
            if (!shadowCasterFlags[idx]) continue;
            if (shadowShapeTypes[idx] != ShadowShapeType.FromCollider) continue;

            Vector2 pos = em.Positions[idx];
            byte colliderType = em.ColliderTypes[idx];
            Vector2 size = em.ColliderSizes[idx];

            int offset = writeOffset + written;
            if (colliderType == 0) // Circle
            {
                if (offset + circleSegments > bufferLen) break;
                AppendCircleEdges(buffer, offset, pos, size.x);
                written += circleSegments;
            }
            else // AABB
            {
                if (offset + 4 > bufferLen) break;
                AppendRectEdges(buffer, offset, pos, size.x, size.y);
                written += 4;
            }
        }
        return written;
    }

    private void AppendCircleEdges(OccluderEdge[] buffer, int offset, Vector2 center, float radius)
    {
        float angleStep = Mathf.PI * 2f / circleSegments;
        Vector2 prev = center + new Vector2(Mathf.Cos(0f) * radius, Mathf.Sin(0f) * radius);

        for (int i = 1; i <= circleSegments; i++)
        {
            float angle = i * angleStep;
            Vector2 curr = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            buffer[offset + i - 1] = new OccluderEdge { Start = prev, End = curr };
            prev = curr;
        }
    }

    private void AppendRectEdges(OccluderEdge[] buffer, int offset, Vector2 center, float halfW, float halfH)
    {
        Vector2 tl = center + new Vector2(-halfW, halfH);
        Vector2 tr = center + new Vector2(halfW, halfH);
        Vector2 br = center + new Vector2(halfW, -halfH);
        Vector2 bl = center + new Vector2(-halfW, -halfH);

        // CCW 绕序，使右垂直方向 (y,-x) 为外法线
        buffer[offset + 0] = new OccluderEdge { Start = tl, End = bl };
        buffer[offset + 1] = new OccluderEdge { Start = bl, End = br };
        buffer[offset + 2] = new OccluderEdge { Start = br, End = tr };
        buffer[offset + 3] = new OccluderEdge { Start = tr, End = tl };
    }
}
