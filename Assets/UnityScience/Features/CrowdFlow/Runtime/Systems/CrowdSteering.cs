using UnityEngine;

/// <summary>
/// 廉价局部避障的"分离力(boid separation)"部分：把单位推离 separationRadius 内的邻居，按贴近程度加权。
/// 替代 ORCA —— 在 2000 单位 / WebGL 单线程 / 全员挤同目标的高密度下，分离力不死锁、不抖、可零分配，
/// 正是 Vampire Survivors / Brotato / 土豆兄弟式怪海的做法。preferred velocity 由流场提供（在 CrowdManager 里合成）。
/// </summary>
internal static class CrowdSteering
{
    /// <summary>计算单位 i 受到的分离斥力（已乘强度）。grid 须已基于当前位置重建。</summary>
    public static Vector2 Separation(CrowdAgents a, int i, Vector2 pos, CrowdFlowConfig cfg, CrowdGrid grid)
    {
        float R = cfg.separationRadius;
        if (R <= 0f || cfg.separationStrength <= 0f) return Vector2.zero;

        int count;
        int[] res = grid.Query(pos.x - R, pos.y - R, pos.x + R, pos.y + R, out count);

        Vector2 push = Vector2.zero;
        for (int k = 0; k < count; k++)
        {
            int j = res[k];
            if (j == i || !a.Alive[j]) continue;

            Vector2 d = pos - a.Positions[j];
            float dd = d.magnitude;
            if (dd < 1e-4f)
            {
                // 完全重合：给确定性小偏移，避免除零/卡死
                push += new Vector2(((i + j) & 1) == 0 ? 1f : -1f,
                                    ((i * 3 + j) & 1) == 0 ? 1f : -1f) * 0.5f;
            }
            else if (dd < R)
            {
                push += (d / dd) * (1f - dd / R);
            }
        }
        return push * cfg.separationStrength;
    }
}
