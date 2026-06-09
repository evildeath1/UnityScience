using UnityEngine;

/// <summary>
/// 软体挤推：位置层的重叠解算，复刻土豆兄弟/Vampire Survivors 怪物作为物理体互相挤、贴着目标堆叠的手感。
/// 怪-怪重叠对（仅 j&gt;i 处理一次）沿连线各退一半重叠量。比分离力更硬，保证近似无穿插。
/// Far 档单位不入网格、不参与（LOD 省预算）。移动障碍（Boss/载具）的单向推开在 Phase 2 由
/// <see cref="ResolveMovingObstacle"/> 处理。grid 须已基于当前位置重建。
/// </summary>
internal static class CrowdSoftBody
{
    /// <summary>怪-怪重叠解算一次。maxRadius 用于估计查询范围，保证大小半径单位互查邻域不漏。</summary>
    public static void ResolvePairs(CrowdAgents a, CrowdGrid grid, float maxRadius)
    {
        int cap = a.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!a.Alive[i] || a.LodTier[i] == CrowdLodPolicy.Far) continue;

            Vector2 pi = a.Positions[i];
            float ri = a.Radii[i];
            float reach = ri + maxRadius;

            int count;
            int[] res = grid.Query(pi.x - reach, pi.y - reach, pi.x + reach, pi.y + reach, out count);
            for (int k = 0; k < count; k++)
            {
                int j = res[k];
                if (j <= i || !a.Alive[j]) continue;   // 每对只处理一次

                Vector2 d = pi - a.Positions[j];
                float sum = ri + a.Radii[j];
                float dd = d.magnitude;
                if (dd >= sum) continue;

                Vector2 n = dd > 1e-4f
                    ? d / dd
                    : new Vector2(((i + j) & 1) == 0 ? 1f : -1f, 0f); // 完全重合的确定性分离轴

                float half = (sum - dd) * 0.5f;
                pi += n * half;
                a.Positions[i] = pi;
                a.Positions[j] -= n * half;
            }
        }
    }

    /// <summary>
    /// 移动障碍（Boss/载具）单向推开：附近单位被完全推出障碍圆，障碍本身不被推（高优先级）。
    /// Phase 2 起在 CrowdManager 里对每个 <see cref="CrowdMovingObstacle"/> 调用。
    /// </summary>
    public static void ResolveMovingObstacle(CrowdAgents a, CrowdGrid grid, Vector2 center, float radius)
    {
        int count;
        int[] res = grid.Query(center.x - radius, center.y - radius, center.x + radius, center.y + radius, out count);
        for (int k = 0; k < count; k++)
        {
            int i = res[k];
            if (!a.Alive[i]) continue;
            Vector2 d = a.Positions[i] - center;
            float sum = a.Radii[i] + radius;
            float dd = d.magnitude;
            if (dd >= sum) continue;
            Vector2 n = dd > 1e-4f ? d / dd : new Vector2(1f, 0f);
            a.Positions[i] += n * (sum - dd);   // 单位被完全推出，障碍不动
        }
    }
}
