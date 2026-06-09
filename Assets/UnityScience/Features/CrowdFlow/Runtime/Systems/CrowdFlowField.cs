using UnityEngine;

/// <summary>
/// 一张整图流场（对应一个共享目标）。全图从目标做 8 邻接 Dijkstra 得积分代价场，再求方向场。
/// 2000 单位每帧只对它做 O(1) 双线性采样拿到 preferred velocity —— 这是流场撑海量单位的根本。
///
/// 整图（而非分块）保证跨多扇区绕大障碍的全局路径正确；动态地形/移动目标靠
/// <see cref="Dirty"/> + 帧预算 + 合并重烘驱动（见 CrowdFlowFieldBaker / CrowdManager）。
/// 所有数组构造期预分配，运行时零分配。
/// </summary>
internal sealed class CrowdFlowField
{
    public const int Unreached = int.MaxValue;

    public readonly CrowdGridSpace Space;
    public int GoalId;

    public bool Ready;             // 烘焙完成、可被 Sample
    public bool Dirty;             // 需要（重）烘焙
    public int BakedCostVersion;   // 上次烘焙时 CostField 的 Version
    public Vector2 BakedGoalPos;   // 上次烘焙时的目标世界坐标

    // ---- 烘焙结果 ----
    public readonly int[] Cost;       // ×10 定点积分代价（直邻 +10、对角 +14）；Unreached=未达
    public readonly float[] Dx;       // 单位方向向量 X（指向 cost 下降方向）
    public readonly float[] Dy;       // 单位方向向量 Y
    public readonly bool[] Reachable; // true=有路到目标

    public CrowdFlowField(CrowdGridSpace space, int goalId)
    {
        Space = space;
        GoalId = goalId;
        int n = space.CellCount;
        Cost = new int[n];
        Dx = new float[n];
        Dy = new float[n];
        Reachable = new bool[n];
        Ready = false;
        Dirty = true;
    }

    /// <summary>重置积分态，准备一次新烘焙。</summary>
    public void ResetForBake()
    {
        int n = Cost.Length;
        for (int i = 0; i < n; i++)
        {
            Cost[i] = Unreached;
            Reachable[i] = false;
        }
        Ready = false;
    }

    /// <summary>
    /// 双线性采样：取 worldPos 周围 4 cell 的方向向量按 t 混合。unreachable cell 视为零向量，避免把单位拉进墙。
    /// 返回零向量表示"此处无流场信息"（调用方应回退到直接 seek 目标）。
    /// </summary>
    public Vector2 Sample(Vector2 worldPos)
    {
        if (!Ready) return Vector2.zero;

        float fx = (worldPos.x - Space.OriginX) / Space.CellSize - 0.5f;
        float fy = (worldPos.y - Space.OriginY) / Space.CellSize - 0.5f;

        int w = Space.Width, h = Space.Height;
        if (fx < 0f) fx = 0f; else if (fx > w - 1f) fx = w - 1f;
        if (fy < 0f) fy = 0f; else if (fy > h - 1f) fy = h - 1f;

        int x0 = Mathf.FloorToInt(fx);
        int y0 = Mathf.FloorToInt(fy);
        int x1 = Mathf.Min(x0 + 1, w - 1);
        int y1 = Mathf.Min(y0 + 1, h - 1);
        float tx = fx - x0;
        float ty = fy - y0;

        int i00 = y0 * w + x0;
        int i10 = y0 * w + x1;
        int i01 = y1 * w + x0;
        int i11 = y1 * w + x1;

        float dx00 = Reachable[i00] ? Dx[i00] : 0f, dy00 = Reachable[i00] ? Dy[i00] : 0f;
        float dx10 = Reachable[i10] ? Dx[i10] : 0f, dy10 = Reachable[i10] ? Dy[i10] : 0f;
        float dx01 = Reachable[i01] ? Dx[i01] : 0f, dy01 = Reachable[i01] ? Dy[i01] : 0f;
        float dx11 = Reachable[i11] ? Dx[i11] : 0f, dy11 = Reachable[i11] ? Dy[i11] : 0f;

        float dxB = Mathf.Lerp(dx00, dx10, tx);
        float dyB = Mathf.Lerp(dy00, dy10, tx);
        float dxT = Mathf.Lerp(dx01, dx11, tx);
        float dyT = Mathf.Lerp(dy01, dy11, tx);
        return new Vector2(Mathf.Lerp(dxB, dxT, ty), Mathf.Lerp(dyB, dyT, ty));
    }
}
