using UnityEngine;

/// <summary>
/// 整图"离最近墙距离场"（CPU，8SSEDT 算法，思路取自仓库 SDFGenerator，搬到 Runtime 并改为零分配 in-place）。
/// 每 cell 存一个指向最近墙的向量 (WallDX, WallDY)（单位：cell），由此同时得到：
///   · 距离 = |vec| × cellSize       → 判断是否进入近墙排斥带
///   · 排斥方向 = -vec / |vec|        → 把单位推离墙体，避免贴墙挤穿
///
/// 与 CostField 共享同一 CrowdGridSpace。地形变化时按 CostField.Version 变化整图重算（8SSEDT 非天然可续算；
/// 128² 整图重算约 0.3~0.5ms 单线程，且重算频率受合并控制）。全 CPU、无 GPU 回读。
/// 注意：这里只算"绕不绕墙无关"的欧氏距离场（用于排斥/clearance），不是绕墙的寻路积分场——后者是 FlowField 的职责。
/// </summary>
internal sealed class CrowdClearanceField
{
    private const float Large = 1e9f;

    public readonly CrowdGridSpace Space;
    public readonly float[] WallDX;   // 指向最近墙的向量 X（cell 单位）
    public readonly float[] WallDY;   // 指向最近墙的向量 Y（cell 单位）

    public int BuiltVersion = -1;     // 上次重算时的 CostField.Version；-1 = 从未构建

    public CrowdClearanceField(CrowdGridSpace space)
    {
        Space = space;
        WallDX = new float[space.CellCount];
        WallDY = new float[space.CellCount];
    }

    /// <summary>按当前障碍重算整图距离场（in-place 8SSEDT，零分配）。</summary>
    public void Rebuild(CrowdCostField cost)
    {
        int w = Space.Width, h = Space.Height;
        byte[] blocked = cost.Blocked;

        // 初始化：墙 cell 距离 0，其余 LARGE
        for (int i = 0; i < WallDX.Length; i++)
        {
            if (blocked[i] != 0) { WallDX[i] = 0f; WallDY[i] = 0f; }
            else { WallDX[i] = Large; WallDY[i] = Large; }
        }

        // Forward pass：上→下、左→右
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                Compare(w, h, x, y, i, -1,  0);
                Compare(w, h, x, y, i, -1, -1);
                Compare(w, h, x, y, i,  0, -1);
                Compare(w, h, x, y, i,  1, -1);
            }
            for (int x = w - 1; x >= 0; x--)
            {
                int i = y * w + x;
                Compare(w, h, x, y, i, 1, 0);
            }
        }

        // Backward pass：下→上、右→左
        for (int y = h - 1; y >= 0; y--)
        {
            for (int x = w - 1; x >= 0; x--)
            {
                int i = y * w + x;
                Compare(w, h, x, y, i,  1, 0);
                Compare(w, h, x, y, i,  1, 1);
                Compare(w, h, x, y, i,  0, 1);
                Compare(w, h, x, y, i, -1, 1);
            }
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                Compare(w, h, x, y, i, -1, 0);
            }
        }

        BuiltVersion = cost.Version;
    }

    private void Compare(int w, int h, int x, int y, int i, int ox, int oy)
    {
        int nx = x + ox, ny = y + oy;
        if (nx < 0 || nx >= w || ny < 0 || ny >= h) return;
        int ni = ny * w + nx;
        float newDx = WallDX[ni] + ox;
        float newDy = WallDY[ni] + oy;
        if (newDx * newDx + newDy * newDy < WallDX[i] * WallDX[i] + WallDY[i] * WallDY[i])
        {
            WallDX[i] = newDx;
            WallDY[i] = newDy;
        }
    }

    /// <summary>
    /// 采样近墙排斥力：单位距最近墙 &lt; repelDist 时返回指向远离墙的力，强度随贴近程度增长。否则零。
    /// </summary>
    public Vector2 SampleRepel(Vector2 worldPos, float repelDist, float strength)
    {
        if (repelDist <= 0f || strength <= 0f) return Vector2.zero;
        Space.TryWorldToCell(worldPos, out int cx, out int cy);
        int idx = Space.Index(cx, cy);

        float vx = WallDX[idx], vy = WallDY[idx];
        float lenCells = Mathf.Sqrt(vx * vx + vy * vy);
        if (lenCells < 1e-4f || lenCells >= Large * 0.5f) return Vector2.zero; // 在墙上 / 无墙

        float distWorld = lenCells * Space.CellSize;
        if (distWorld >= repelDist) return Vector2.zero;

        // 远离墙 = 指向墙向量的反方向
        float inv = 1f / lenCells;
        float t = 1f - distWorld / repelDist;          // 越近越强
        return new Vector2(-vx * inv, -vy * inv) * (strength * t);
    }
}
