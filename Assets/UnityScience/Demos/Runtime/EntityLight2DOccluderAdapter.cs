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
    private readonly int maxEdgesPerEntity;

    public int MaxEdges => em.Capacity * maxEdgesPerEntity;

    public EntityLight2DOccluderAdapter(EntityManager em, int maxEdgesPerOccluder)
    {
        this.em = em;
        this.maxEdgesPerEntity = maxEdgesPerOccluder;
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
        shadowCasterFlags[entityIdx] = enabled;
        shadowShapeTypes[entityIdx] = shape;
    }

    public int CollectEdges(OccluderEdge[] buffer, int writeOffset)
    {
        int written = 0;
        // 由 adapter 自行重建活跃索引：EntityManager 是被动数据容器，
        // 不依赖任何 system 在每帧驱动 RebuildActiveIndices——adapter 自包含。
        em.RebuildActiveIndices();
        int activeCount;
        int[] activeIndices = em.GetActiveIndices(out activeCount);
        int bufferLen = buffer.Length;

        for (int ai = 0; ai < activeCount; ai++)
        {
            int idx = activeIndices[ai];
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
