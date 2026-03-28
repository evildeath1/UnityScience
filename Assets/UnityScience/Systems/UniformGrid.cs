using UnityEngine;

public class UniformGrid
{
    private readonly float cellSize;
    private readonly int cellCountX;
    private readonly int cellCountY;
    private readonly float worldMinX;
    private readonly float worldMinY;
    private readonly float worldMaxX;
    private readonly float worldMaxY;

    // 每个格子的实体列表：cells[cellIndex] 的实体存储在 cellEntities 中
    // cellStart[cellIndex] = 该格子在 cellEntities 中的起始索引
    // cellCount[cellIndex] = 该格子当前实体数量
    private readonly int[] cellEntityCounts;
    private readonly int[][] cellEntities;
    private readonly int maxEntitiesPerCell;

    public int TotalInserted { get; private set; }

    // 查询结果缓冲区（预分配）
    private readonly int[] queryResult;

    public UniformGrid(float worldWidth, float worldHeight, float cellSize, int maxTotalEntities)
    {
        this.cellSize = cellSize;
        this.cellCountX = Mathf.CeilToInt(worldWidth / cellSize);
        this.cellCountY = Mathf.CeilToInt(worldHeight / cellSize);
        this.worldMinX = -worldWidth / 2f;
        this.worldMinY = -worldHeight / 2f;
        this.worldMaxX = worldWidth / 2f;
        this.worldMaxY = worldHeight / 2f;

        int totalCells = cellCountX * cellCountY;
        maxEntitiesPerCell = Mathf.Max(32, maxTotalEntities / totalCells * 4);

        cellEntityCounts = new int[totalCells];
        cellEntities = new int[totalCells][];
        for (int i = 0; i < totalCells; i++)
        {
            cellEntities[i] = new int[maxEntitiesPerCell];
        }

        queryResult = new int[maxTotalEntities];
        TotalInserted = 0;
    }

    public void Clear()
    {
        for (int i = 0; i < cellEntityCounts.Length; i++)
        {
            cellEntityCounts[i] = 0;
        }
        TotalInserted = 0;
    }

    public int WorldToCellX(float worldX)
    {
        int cx = (int)((worldX - worldMinX) / cellSize);
        return Mathf.Clamp(cx, 0, cellCountX - 1);
    }

    public int WorldToCellY(float worldY)
    {
        int cy = (int)((worldY - worldMinY) / cellSize);
        return Mathf.Clamp(cy, 0, cellCountY - 1);
    }

    public void Insert(int entityIndex, Vector2 position)
    {
        int cx = WorldToCellX(position.x);
        int cy = WorldToCellY(position.y);
        int cellIdx = cy * cellCountX + cx;

        int count = cellEntityCounts[cellIdx];
        if (count < maxEntitiesPerCell)
        {
            cellEntities[cellIdx][count] = entityIndex;
            cellEntityCounts[cellIdx] = count + 1;
            TotalInserted++;
        }
    }

    public int[] GetCellEntities(int cellX, int cellY, out int count)
    {
        int cellIdx = cellY * cellCountX + cellX;
        count = cellEntityCounts[cellIdx];
        return cellEntities[cellIdx];
    }

    /// <summary>
    /// 查询指定 AABB 范围内的所有实体索引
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

    public int CellCountX => cellCountX;
    public int CellCountY => cellCountY;
}
