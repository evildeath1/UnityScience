using UnityEngine;

/// <summary>
/// 整图流场烘焙器：从目标 cell 做 8 邻接 Dijkstra 得积分代价场，再求方向场。支持按毫秒预算分帧续算。
///
/// 为什么用 Dijkstra 而非 FIFO BFS：8 邻接对角代价 √2(定点 14)≠ 直邻(10)，FIFO 顺序不再是有效最短路序，
/// 必须按代价递增出队。这里用预分配的<b>索引二叉最小堆(支持 decrease-key)</b>——堆内容 + pos[] + field.Cost[]
/// 三者就是断点续算的全部状态，无需任何运行时分配。每实例一次只烘一张流场(顺序复用)。
///
/// 对角不切角(no corner cutting)：对角移动要求两侧正交 cell 均可走，避免单位从墙缝斜穿。
/// </summary>
internal sealed class CrowdFlowFieldBaker
{
    private const int StraightCost = 10;
    private const int DiagCost     = 14;   // ≈ √2 × 10

    private const int NotInHeap = -1;
    private const int Finalized = -2;

    private readonly int[] heap;   // 堆内 cell 下标，按 field.Cost 升序
    private readonly int[] pos;     // pos[cell] = 堆下标 / NotInHeap / Finalized
    private int heapCount;

    private CrowdFlowField field;
    private CrowdCostField cost;
    private int goalCell;
    private Vector2 goalPos;
    private bool inProgress;

    private readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();

    public bool InProgress => inProgress;

    public CrowdFlowFieldBaker(int cellCount)
    {
        heap = new int[cellCount];
        pos  = new int[cellCount];
    }

    /// <summary>启动一次烘焙：把目标 cell 入堆，cost=0。目标落在墙里则直接标记完成且全不可达。</summary>
    public void StartBake(CrowdFlowField field, CrowdCostField cost, Vector2 goalPos)
    {
        this.field = field;
        this.cost = cost;
        this.goalPos = goalPos;

        field.ResetForBake();
        for (int i = 0; i < pos.Length; i++) pos[i] = NotInHeap;
        heapCount = 0;

        var space = field.Space;
        space.TryWorldToCell(goalPos, out int gx, out int gy);
        goalCell = space.Index(gx, gy);

        if (cost.Blocked[goalCell] != 0)
        {
            // 目标在墙里：无路，标记完成（全不可达），让上层回退到直接 seek
            field.Ready = true;
            field.Dirty = false;
            inProgress = false;
            return;
        }

        field.Cost[goalCell] = 0;
        HeapPush(goalCell);
        inProgress = true;
    }

    /// <summary>消耗最多 budgetMs 毫秒推进 Dijkstra。完成时填方向场并置 Ready=true。</summary>
    public void ProcessBudgetMs(float budgetMs)
    {
        if (!inProgress || field == null) return;

        int w = field.Space.Width;
        int h = field.Space.Height;
        int[] fcost = field.Cost;
        byte[] blocked = cost.Blocked;

        sw.Restart();
        int checkCounter = 0;

        while (heapCount > 0)
        {
            // 每 256 次出队检查一次预算，摊薄 Stopwatch 读取开销
            if ((checkCounter++ & 0xFF) == 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) return;

            int u = HeapPopMin();
            pos[u] = Finalized;
            field.Reachable[u] = true;

            int cx = u % w;
            int cy = u / w;
            int cu = fcost[u];

            bool freeL = cx > 0        && blocked[u - 1] == 0;
            bool freeR = cx < w - 1    && blocked[u + 1] == 0;
            bool freeD = cy > 0        && blocked[u - w] == 0;
            bool freeU = cy < h - 1    && blocked[u + w] == 0;

            // 4 正交
            if (freeL) Relax(u - 1, cu + StraightCost);
            if (freeR) Relax(u + 1, cu + StraightCost);
            if (freeD) Relax(u - w, cu + StraightCost);
            if (freeU) Relax(u + w, cu + StraightCost);

            // 4 对角（不切角：要求相邻两正交 cell 均可走）
            if (freeL && freeD && blocked[u - w - 1] == 0) Relax(u - w - 1, cu + DiagCost);
            if (freeR && freeD && blocked[u - w + 1] == 0) Relax(u - w + 1, cu + DiagCost);
            if (freeL && freeU && blocked[u + w - 1] == 0) Relax(u + w - 1, cu + DiagCost);
            if (freeR && freeU && blocked[u + w + 1] == 0) Relax(u + w + 1, cu + DiagCost);
        }

        FillDirections();
        field.Ready = true;
        field.Dirty = false;
        inProgress = false;
    }

    private void Relax(int n, int newCost)
    {
        if (pos[n] == Finalized) return;
        if (newCost >= field.Cost[n]) return;
        field.Cost[n] = newCost;
        if (pos[n] == NotInHeap) HeapPush(n);
        else SiftUp(pos[n]);   // decrease-key
    }

    // ---- 索引二叉最小堆（key = field.Cost[cell]）----
    private void HeapPush(int cell)
    {
        int i = heapCount++;
        heap[i] = cell;
        pos[cell] = i;
        SiftUp(i);
    }

    private int HeapPopMin()
    {
        int root = heap[0];
        int last = --heapCount;
        if (last > 0)
        {
            heap[0] = heap[last];
            pos[heap[0]] = 0;
            SiftDown(0);
        }
        return root;
    }

    private void SiftUp(int i)
    {
        int[] fcost = field.Cost;
        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (fcost[heap[i]] >= fcost[heap[parent]]) break;
            Swap(i, parent);
            i = parent;
        }
    }

    private void SiftDown(int i)
    {
        int[] fcost = field.Cost;
        while (true)
        {
            int l = 2 * i + 1;
            int r = 2 * i + 2;
            int smallest = i;
            if (l < heapCount && fcost[heap[l]] < fcost[heap[smallest]]) smallest = l;
            if (r < heapCount && fcost[heap[r]] < fcost[heap[smallest]]) smallest = r;
            if (smallest == i) break;
            Swap(i, smallest);
            i = smallest;
        }
    }

    private void Swap(int a, int b)
    {
        int ca = heap[a], cb = heap[b];
        heap[a] = cb; heap[b] = ca;
        pos[cb] = a;  pos[ca] = b;
    }

    /// <summary>由积分代价场求方向场：每 reachable cell 指向 8 邻中代价最小者；目标 cell 指向 sub-cell 真实目标点。</summary>
    private void FillDirections()
    {
        var space = field.Space;
        int w = space.Width, h = space.Height;
        int[] fcost = field.Cost;
        bool[] reach = field.Reachable;
        byte[] blocked = cost.Blocked;

        for (int cy = 0; cy < h; cy++)
        {
            for (int cx = 0; cx < w; cx++)
            {
                int idx = cy * w + cx;
                if (!reach[idx]) { field.Dx[idx] = 0f; field.Dy[idx] = 0f; continue; }

                int bestCost = fcost[idx];
                int bnx = 0, bny = 0;
                bool found = false;

                bool freeL = cx > 0     && blocked[idx - 1] == 0;
                bool freeR = cx < w - 1 && blocked[idx + 1] == 0;
                bool freeD = cy > 0     && blocked[idx - w] == 0;
                bool freeU = cy < h - 1 && blocked[idx + w] == 0;

                if (freeL) Consider(fcost, reach, idx - 1, -1, 0, ref bestCost, ref bnx, ref bny, ref found);
                if (freeR) Consider(fcost, reach, idx + 1,  1, 0, ref bestCost, ref bnx, ref bny, ref found);
                if (freeD) Consider(fcost, reach, idx - w,  0,-1, ref bestCost, ref bnx, ref bny, ref found);
                if (freeU) Consider(fcost, reach, idx + w,  0, 1, ref bestCost, ref bnx, ref bny, ref found);
                if (freeL && freeD && blocked[idx - w - 1] == 0) Consider(fcost, reach, idx - w - 1, -1,-1, ref bestCost, ref bnx, ref bny, ref found);
                if (freeR && freeD && blocked[idx - w + 1] == 0) Consider(fcost, reach, idx - w + 1,  1,-1, ref bestCost, ref bnx, ref bny, ref found);
                if (freeL && freeU && blocked[idx + w - 1] == 0) Consider(fcost, reach, idx + w - 1, -1, 1, ref bestCost, ref bnx, ref bny, ref found);
                if (freeR && freeU && blocked[idx + w + 1] == 0) Consider(fcost, reach, idx + w + 1,  1, 1, ref bestCost, ref bnx, ref bny, ref found);

                if (found)
                {
                    float inv = 1f / Mathf.Sqrt(bnx * bnx + bny * bny);
                    field.Dx[idx] = bnx * inv;
                    field.Dy[idx] = bny * inv;
                }
                else if (idx == goalCell)
                {
                    // 目标 cell：指向 sub-cell 内真实目标点，避免到达后流场退化为 0
                    Vector2 c = space.CellCenter(cx, cy);
                    Vector2 d = goalPos - c;
                    float m = d.magnitude;
                    if (m > 1e-5f) { field.Dx[idx] = d.x / m; field.Dy[idx] = d.y / m; }
                    else { field.Dx[idx] = 0f; field.Dy[idx] = 0f; }
                }
                else
                {
                    field.Dx[idx] = 0f; field.Dy[idx] = 0f;
                }
            }
        }
    }

    private static void Consider(int[] fcost, bool[] reach, int n, int ox, int oy,
        ref int bestCost, ref int bnx, ref int bny, ref bool found)
    {
        if (!reach[n]) return;
        if (fcost[n] < bestCost)
        {
            bestCost = fcost[n];
            bnx = ox; bny = oy;
            found = true;
        }
    }
}
