using UnityEngine;

/// <summary>
/// 软体挤推：位置层的重叠解算，复刻《土豆兄弟》怪物作为物理体互相挤、贴着玩家堆叠的手感。
/// - 怪-怪：重叠对（仅 j&gt;i 处理一次）沿连线各退一半重叠量。
/// - 怪-玩家：怪不会穿过玩家圆，被完全推出；玩家按 playerPushBack 比例被反方向轻推。
/// 调用方需保证传入的 grid 已基于当前怪物位置重建。
/// </summary>
public static class SoftBodyResolver
{
    /// <summary>执行一次重叠解算（先怪-怪、再怪-玩家），返回本次"玩家应被推开"的位移（已乘 playerPushBack）。</summary>
    public static Vector2 Resolve(SwarmAgents a, SwarmGrid grid, SwarmChaseConfig cfg, Vector2 playerPos)
    {
        ResolveMonsterPairs(a, grid, cfg);
        return ResolvePlayerOverlap(a, cfg, playerPos);
    }

    /// <summary>怪-怪：重叠对（仅 j&gt;i 处理一次）沿连线各退一半重叠量。</summary>
    private static void ResolveMonsterPairs(SwarmAgents a, SwarmGrid grid, SwarmChaseConfig cfg)
    {
        int cap = a.Capacity;
        float maxR = cfg.MaxRadius;   // 用最大可能半径估计查询范围，保证大怪/小怪互查邻域不漏

        for (int i = 0; i < cap; i++)
        {
            if (!a.Alive[i]) continue;
            Vector2 pi = a.Positions[i];
            float ri = a.Radii[i];
            float reach = ri + maxR;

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

    /// <summary>怪-玩家：怪不会穿过玩家圆，被完全推出；返回玩家按 playerPushBack 比例被反向轻推的累计位移。</summary>
    private static Vector2 ResolvePlayerOverlap(SwarmAgents a, SwarmChaseConfig cfg, Vector2 playerPos)
    {
        Vector2 playerPush = Vector2.zero;
        int cap = a.Capacity;
        float pr = cfg.playerRadius;

        for (int i = 0; i < cap; i++)
        {
            if (!a.Alive[i]) continue;
            Vector2 d = a.Positions[i] - playerPos;
            float sum = a.Radii[i] + pr;
            float dd = d.magnitude;
            if (dd >= sum) continue;

            Vector2 n = dd > 1e-4f ? d / dd : new Vector2(1f, 0f);
            float overlap = sum - dd;
            a.Positions[i] += n * overlap;                      // 怪被完全推出玩家圆
            playerPush -= n * (overlap * cfg.playerPushBack);   // 玩家被反方向轻推
        }

        return playerPush;
    }
}
