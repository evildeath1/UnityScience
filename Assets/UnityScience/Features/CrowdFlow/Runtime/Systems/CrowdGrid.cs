using UnityEngine;

/// <summary>
/// 均匀空间网格（宽相位）：把世界切成等大格子，零分配地"按 AABB 范围查询附近单位"，
/// 把分离力与软体推开的 O(n²) 降到接近 O(n)。
///
/// 实现风格刻意对齐仓库 SwarmChase/SwarmGrid 与 EntityFramework/UniformGrid，但本类是 CrowdFlow
/// 的独立副本——Feature 独立性硬规则要求 Runtime 不引用其他 Feature 程序集。
/// 共享查询缓冲单线程顺序使用，不可嵌套查询。
/// </summary>
internal sealed class CrowdGrid
{
    private readonly float cellSize;
    private readonly int cellCountX;
    private readonly int cellCountY;
    private readonly float worldMinX;
    private readonly float worldMinY;

    private readonly int[] cellCounts;     // 每格当前单位数
    private readonly int[][] cellItems;    // 每格单位索引列表
    private readonly int maxItemsPerCell;

    private readonly int[] queryResult;    // 预分配查询结果缓冲（共享）

    public CrowdGrid(float worldMinX, float worldMinY, float worldWidth, float worldHeight,
        float cellSize, int maxTotalItems)
    {
        this.cellSize = Mathf.Max(0.01f, cellSize);
        this.worldMinX = worldMinX;
        this.worldMinY = worldMinY;
        cellCountX = Mathf.Max(1, Mathf.CeilToInt(worldWidth / this.cellSize));
        cellCountY = Mathf.Max(1, Mathf.CeilToInt(worldHeight / this.cellSize));

        int totalCells = cellCountX * cellCountY;
        // 容量下限取大值：2000 单位全挤向同一目标时单格会高度堆积，过小会丢单位导致分离/软体漏查
        maxItemsPerCell = Mathf.Max(128, maxTotalItems / totalCells * 8);

        cellCounts = new int[totalCells];
        cellItems = new int[totalCells][];
        for (int i = 0; i < totalCells; i++)
            cellItems[i] = new int[maxItemsPerCell];

        queryResult = new int[Mathf.Max(1, maxTotalItems)];
    }

    public void Clear()
    {
        for (int i = 0; i < cellCounts.Length; i++)
            cellCounts[i] = 0;
    }

    private int WorldToCellX(float worldX)
        => Mathf.Clamp((int)((worldX - worldMinX) / cellSize), 0, cellCountX - 1);

    private int WorldToCellY(float worldY)
        => Mathf.Clamp((int)((worldY - worldMinY) / cellSize), 0, cellCountY - 1);

    public void Insert(int itemIndex, Vector2 position)
    {
        int cx = WorldToCellX(position.x);
        int cy = WorldToCellY(position.y);
        int cellIdx = cy * cellCountX + cx;

        int count = cellCounts[cellIdx];
        if (count < maxItemsPerCell)
        {
            cellItems[cellIdx][count] = itemIndex;
            cellCounts[cellIdx] = count + 1;
        }
    }

    /// <summary>
    /// 查询与 AABB [minX,minY]-[maxX,maxY] 相交格子内的所有单位索引。
    /// 返回共享缓冲，必须在下一次 Query 之前用完（单线程顺序使用，不可嵌套）。
    /// </summary>
    public int[] Query(float minX, float minY, float maxX, float maxY, out int count)
    {
        int cxMin = WorldToCellX(minX);
        int cyMin = WorldToCellY(minY);
        int cxMax = WorldToCellX(maxX);
        int cyMax = WorldToCellY(maxY);

        count = 0;
        for (int cy = cyMin; cy <= cyMax; cy++)
        {
            int rowBase = cy * cellCountX;
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                int cellIdx = rowBase + cx;
                int cellCount = cellCounts[cellIdx];
                int[] items = cellItems[cellIdx];
                for (int i = 0; i < cellCount; i++)
                {
                    if (count >= queryResult.Length) return queryResult;
                    queryResult[count++] = items[i];
                }
            }
        }
        return queryResult;
    }
}
