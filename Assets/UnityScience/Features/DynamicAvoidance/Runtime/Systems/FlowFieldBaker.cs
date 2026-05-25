using UnityEngine;

/// <summary>
/// 4 邻接 BFS 流场烘焙器。支持按毫秒预算分帧续算。
/// 每实例只服务一张 FlowFieldGrid 的烘焙；AvoidanceManager 会在多张流场间复用一个 baker（顺序执行）。
/// </summary>
internal sealed class FlowFieldBaker
{
    private FlowFieldGrid grid;
    private byte[]        obstacleMask;
    private bool          inProgress;
    private int           goalCellCached;
    private Vector2       goalWorldCached;

    private readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();

    /// <summary>启动一次烘焙：把 goal cell 放进队列，cost=0。</summary>
    public void StartBake(FlowFieldGrid grid, byte[] obstacleMask, Vector2 goalWorld)
    {
        this.grid = grid;
        this.obstacleMask = obstacleMask;
        inProgress = true;

        float originX = grid.ChunkCoord.x * grid.ChunkSize;
        float originY = grid.ChunkCoord.y * grid.ChunkSize;
        int gx = Mathf.Clamp((int)((goalWorld.x - originX) / grid.CellSize), 0, grid.CellsPerSide - 1);
        int gy = Mathf.Clamp((int)((goalWorld.y - originY) / grid.CellSize), 0, grid.CellsPerSide - 1);
        int goalCell = gy * grid.CellsPerSide + gx;
        goalCellCached  = goalCell;
        goalWorldCached = goalWorld;

        if (obstacleMask[goalCell] != 0)
        {
            // 目标本身在墙里，标记 Ready 但全 unreachable
            grid.Ready = true;
            inProgress = false;
            return;
        }

        grid.Cost[goalCell] = 0;
        grid.Reachable[goalCell] = true;
        grid.BakeQueue[0] = goalCell;
        grid.BakeQueueHead = 0;
        grid.BakeQueueTail = 1;
    }

    /// <summary>消耗最多 budgetMs 毫秒推进 BFS。Ready=true 表示已完成。</summary>
    public void ProcessBudgetMs(float budgetMs)
    {
        if (!inProgress || grid == null) return;

        int side = grid.CellsPerSide;
        sw.Restart();

        while (grid.BakeQueueHead < grid.BakeQueueTail)
        {
            if (sw.Elapsed.TotalMilliseconds >= budgetMs) return;

            int cur = grid.BakeQueue[grid.BakeQueueHead++];
            int cx = cur % side;
            int cy = cur / side;
            int curCost = grid.Cost[cur];

            // 4 邻接
            if (cx > 0) TryRelax(cur - 1, curCost + 1);
            if (cx < side - 1) TryRelax(cur + 1, curCost + 1);
            if (cy > 0) TryRelax(cur - side, curCost + 1);
            if (cy < side - 1) TryRelax(cur + side, curCost + 1);
        }

        // 队列空 = 完成；填充方向场
        FillDirections();
        grid.Ready = true;
        inProgress = false;
    }

    private void TryRelax(int next, int newCost)
    {
        if (obstacleMask[next] != 0) return;
        if (grid.Cost[next] <= newCost) return;
        grid.Cost[next] = newCost;
        grid.Reachable[next] = true;
        grid.BakeQueue[grid.BakeQueueTail++] = next;
    }

    private void FillDirections()
    {
        int side = grid.CellsPerSide;
        for (int cy = 0; cy < side; cy++)
        {
            for (int cx = 0; cx < side; cx++)
            {
                int idx = cy * side + cx;
                if (!grid.Reachable[idx]) continue;

                int bestNeighbor = -1;
                int bestCost = grid.Cost[idx];
                if (cx > 0 && grid.Cost[idx - 1] < bestCost)         { bestCost = grid.Cost[idx - 1]; bestNeighbor = idx - 1; }
                if (cx < side - 1 && grid.Cost[idx + 1] < bestCost)  { bestCost = grid.Cost[idx + 1]; bestNeighbor = idx + 1; }
                if (cy > 0 && grid.Cost[idx - side] < bestCost)      { bestCost = grid.Cost[idx - side]; bestNeighbor = idx - side; }
                if (cy < side - 1 && grid.Cost[idx + side] < bestCost){ bestCost = grid.Cost[idx + side]; bestNeighbor = idx + side; }

                if (bestNeighbor < 0)
                {
                    if (idx == goalCellCached)
                    {
                        // 目标 cell：方向指向 sub-cell 内的真实目标点，避免到达 cell 后流场退化为 (0,0)
                        float cxWorld = (cx + 0.5f) * grid.CellSize + grid.ChunkCoord.x * grid.ChunkSize;
                        float cyWorld = (cy + 0.5f) * grid.CellSize + grid.ChunkCoord.y * grid.ChunkSize;
                        grid.Dx[idx] = goalWorldCached.x - cxWorld;
                        grid.Dy[idx] = goalWorldCached.y - cyWorld;
                    }
                    else
                    {
                        grid.Dx[idx] = 0f;
                        grid.Dy[idx] = 0f;
                    }
                }
                else
                {
                    int nx = bestNeighbor % side;
                    int ny = bestNeighbor / side;
                    grid.Dx[idx] = nx - cx;
                    grid.Dy[idx] = ny - cy;
                }
            }
        }
    }

    public bool InProgress => inProgress;
}
