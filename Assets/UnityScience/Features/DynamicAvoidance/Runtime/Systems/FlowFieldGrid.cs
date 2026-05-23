using UnityEngine;

/// <summary>
/// 一张 chunk 范围的流场（dx, dy 方向 + reachable 标志）。
/// 由 FlowFieldBaker 烘焙；由 AvoidanceManager 按帧 Sample。
/// </summary>
internal sealed class FlowFieldGrid
{
    public readonly int CellsPerSide;       // 例如 64
    public readonly float CellSize;
    public readonly float ChunkSize;        // CellsPerSide * CellSize

    public Vector2Int ChunkCoord;           // 该流场所属 chunk 的整数坐标
    public int GoalId;                      // 该流场对应的目标 id
    public int GoalVersion;                 // 烘焙时记录的 goal version
    public int LastTouchedFrame;            // LRU 用：上次被 Sample/Touch 的帧号
    public bool Ready;                      // 烘焙完成才为 true

    // ---- 烘焙结果 ----
    // Dx[i] / Dy[i]：cell i 指向目标的归一化方向（已归一化为单位向量）
    // Reachable[i]：true=有路；false=BFS 不到（包括障碍 cell 本身）
    public readonly float[] Dx;
    public readonly float[] Dy;
    public readonly bool[]  Reachable;

    // ---- 烘焙中间态（断点续算用） ----
    public readonly int[]   Cost;
    public int              BakeQueueHead;
    public int              BakeQueueTail;
    public readonly int[]   BakeQueue;

    public FlowFieldGrid(int cellsPerSide, float cellSize)
    {
        CellsPerSide = cellsPerSide;
        CellSize = cellSize;
        ChunkSize = cellsPerSide * cellSize;

        int total = cellsPerSide * cellsPerSide;
        Dx = new float[total];
        Dy = new float[total];
        Reachable = new bool[total];
        Cost = new int[total];
        BakeQueue = new int[total];

        Ready = false;
    }

    public void ResetForBake(Vector2Int chunkCoord, int goalId, int goalVersion)
    {
        ChunkCoord = chunkCoord;
        GoalId = goalId;
        GoalVersion = goalVersion;
        Ready = false;

        int total = Dx.Length;
        for (int i = 0; i < total; i++)
        {
            Dx[i] = 0f;
            Dy[i] = 0f;
            Reachable[i] = false;
            Cost[i] = int.MaxValue;
        }
        BakeQueueHead = 0;
        BakeQueueTail = 0;
    }

    /// <summary>
    /// 双线性采样：根据 worldPos 与本 chunk 原点的偏移找到所在 cell，混合 4 邻方向。
    /// worldPos 不在本 chunk 范围内时返回零向量（调用方应保证落在范围内）。
    /// </summary>
    public Vector2 Sample(Vector2 worldPos)
    {
        if (!Ready) return Vector2.zero;

        float originX = ChunkCoord.x * ChunkSize;
        float originY = ChunkCoord.y * ChunkSize;
        float fx = (worldPos.x - originX) / CellSize - 0.5f;
        float fy = (worldPos.y - originY) / CellSize - 0.5f;

        if (fx < 0f || fy < 0f || fx > CellsPerSide - 1f || fy > CellsPerSide - 1f)
            return Vector2.zero;

        int x0 = Mathf.FloorToInt(fx);
        int y0 = Mathf.FloorToInt(fy);
        int x1 = Mathf.Min(x0 + 1, CellsPerSide - 1);
        int y1 = Mathf.Min(y0 + 1, CellsPerSide - 1);
        float tx = fx - x0;
        float ty = fy - y0;

        int i00 = y0 * CellsPerSide + x0;
        int i10 = y0 * CellsPerSide + x1;
        int i01 = y1 * CellsPerSide + x0;
        int i11 = y1 * CellsPerSide + x1;

        // unreachable 视为 zero，避免把 agent 拉向墙
        float dx00 = Reachable[i00] ? Dx[i00] : 0f, dy00 = Reachable[i00] ? Dy[i00] : 0f;
        float dx10 = Reachable[i10] ? Dx[i10] : 0f, dy10 = Reachable[i10] ? Dy[i10] : 0f;
        float dx01 = Reachable[i01] ? Dx[i01] : 0f, dy01 = Reachable[i01] ? Dy[i01] : 0f;
        float dx11 = Reachable[i11] ? Dx[i11] : 0f, dy11 = Reachable[i11] ? Dy[i11] : 0f;

        float dxBottom = Mathf.Lerp(dx00, dx10, tx);
        float dyBottom = Mathf.Lerp(dy00, dy10, tx);
        float dxTop    = Mathf.Lerp(dx01, dx11, tx);
        float dyTop    = Mathf.Lerp(dy01, dy11, tx);
        float dx = Mathf.Lerp(dxBottom, dxTop, ty);
        float dy = Mathf.Lerp(dyBottom, dyTop, ty);

        return new Vector2(dx, dy);
    }
}
