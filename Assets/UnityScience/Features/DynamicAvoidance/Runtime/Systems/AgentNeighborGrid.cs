using UnityEngine;

/// <summary>
/// 本 Feature 内部的固定大小空间分区网格。
/// 复刻自 EntityFramework.UniformGrid（仓库硬规则禁止跨 Runtime 引用）。
/// 用法：每帧 Clear → Insert 所有 agent → QueryCircle。
/// </summary>
internal sealed class AgentNeighborGrid
{
    private readonly float cellSize;
    private readonly int cellCountX;
    private readonly int cellCountY;
    private readonly float worldMinX;
    private readonly float worldMinY;

    private readonly int[] cellEntityCounts;
    private readonly int[][] cellEntities;
    private readonly int maxEntitiesPerCell;
    private readonly int[] queryResult;

    public AgentNeighborGrid(float worldWidth, float worldHeight, float cellSize, int maxTotalEntities)
    {
        this.cellSize = cellSize;
        cellCountX = Mathf.Max(1, Mathf.CeilToInt(worldWidth / cellSize));
        cellCountY = Mathf.Max(1, Mathf.CeilToInt(worldHeight / cellSize));
        worldMinX = -worldWidth / 2f;
        worldMinY = -worldHeight / 2f;

        int totalCells = cellCountX * cellCountY;
        maxEntitiesPerCell = Mathf.Max(32, maxTotalEntities / totalCells * 4);

        cellEntityCounts = new int[totalCells];
        cellEntities = new int[totalCells][];
        for (int i = 0; i < totalCells; i++)
            cellEntities[i] = new int[maxEntitiesPerCell];

        queryResult = new int[maxTotalEntities];
    }

    public void Clear()
    {
        for (int i = 0; i < cellEntityCounts.Length; i++)
            cellEntityCounts[i] = 0;
    }

    public void Insert(int agentIndex, Vector2 position)
    {
        int cx = Mathf.Clamp((int)((position.x - worldMinX) / cellSize), 0, cellCountX - 1);
        int cy = Mathf.Clamp((int)((position.y - worldMinY) / cellSize), 0, cellCountY - 1);
        int cellIdx = cy * cellCountX + cx;

        int count = cellEntityCounts[cellIdx];
        if (count < maxEntitiesPerCell)
        {
            cellEntities[cellIdx][count] = agentIndex;
            cellEntityCounts[cellIdx] = count + 1;
        }
        // 超出 cell 容量直接丢弃（这是配置不当的征兆）
    }

    /// <summary>
    /// 查询以 center 为圆心、半径 radius 的圆内的 agent 索引候选（cell 级粗筛，调用方需自行精细比较距离）。
    /// </summary>
    public int[] QueryCircle(Vector2 center, float radius, out int count)
    {
        int cxMin = Mathf.Clamp((int)((center.x - radius - worldMinX) / cellSize), 0, cellCountX - 1);
        int cyMin = Mathf.Clamp((int)((center.y - radius - worldMinY) / cellSize), 0, cellCountY - 1);
        int cxMax = Mathf.Clamp((int)((center.x + radius - worldMinX) / cellSize), 0, cellCountX - 1);
        int cyMax = Mathf.Clamp((int)((center.y + radius - worldMinY) / cellSize), 0, cellCountY - 1);

        count = 0;
        for (int cy = cyMin; cy <= cyMax; cy++)
        {
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                int cellIdx = cy * cellCountX + cx;
                int cellCount = cellEntityCounts[cellIdx];
                int[] entities = cellEntities[cellIdx];
                for (int i = 0; i < cellCount; i++)
                {
                    queryResult[count] = entities[i];
                    count++;
                }
            }
        }
        return queryResult;
    }
}
