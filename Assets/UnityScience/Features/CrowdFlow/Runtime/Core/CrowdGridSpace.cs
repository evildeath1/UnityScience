using UnityEngine;

/// <summary>
/// 群体寻路用的世界↔网格坐标系（不可变值类型）。
/// 网格以 <c>center</c> 为中心铺开，cell (0,0) 在左下角。被 CostField / FlowField / ClearanceField 共用，
/// 保证三者对"哪个 cell 对应哪块世界"完全一致。
/// </summary>
public readonly struct CrowdGridSpace
{
    public readonly int Width;        // 一行 cell 数
    public readonly int Height;       // 一列 cell 数
    public readonly float CellSize;   // 每 cell 世界尺寸（米）
    public readonly float OriginX;    // cell (0,0) 左下角的世界 X
    public readonly float OriginY;    // cell (0,0) 左下角的世界 Y

    public int CellCount => Width * Height;
    public float WorldWidth => Width * CellSize;
    public float WorldHeight => Height * CellSize;

    public CrowdGridSpace(int width, int height, float cellSize, Vector2 center)
    {
        Width = Mathf.Max(1, width);
        Height = Mathf.Max(1, height);
        CellSize = Mathf.Max(0.01f, cellSize);
        OriginX = center.x - Width * CellSize * 0.5f;
        OriginY = center.y - Height * CellSize * 0.5f;
    }

    /// <summary>cell (cx,cy) 的一维下标（不做边界检查，调用方保证在界内）。</summary>
    public int Index(int cx, int cy) => cy * Width + cx;

    public bool InBounds(int cx, int cy) => cx >= 0 && cx < Width && cy >= 0 && cy < Height;

    /// <summary>世界坐标 → cell 下标。落在界内返回 true，并钳制到 [0,Width)×[0,Height)。</summary>
    public bool TryWorldToCell(Vector2 world, out int cx, out int cy)
    {
        cx = Mathf.FloorToInt((world.x - OriginX) / CellSize);
        cy = Mathf.FloorToInt((world.y - OriginY) / CellSize);
        bool inside = cx >= 0 && cx < Width && cy >= 0 && cy < Height;
        cx = Mathf.Clamp(cx, 0, Width - 1);
        cy = Mathf.Clamp(cy, 0, Height - 1);
        return inside;
    }

    /// <summary>cell 中心的世界坐标。</summary>
    public Vector2 CellCenter(int cx, int cy)
        => new Vector2(OriginX + (cx + 0.5f) * CellSize, OriginY + (cy + 0.5f) * CellSize);

    /// <summary>把世界坐标钳制到网格的有效范围内（含半 cell 边距）。</summary>
    public Vector2 ClampToWorld(Vector2 world)
    {
        float minX = OriginX + CellSize * 0.5f;
        float minY = OriginY + CellSize * 0.5f;
        float maxX = OriginX + WorldWidth - CellSize * 0.5f;
        float maxY = OriginY + WorldHeight - CellSize * 0.5f;
        return new Vector2(Mathf.Clamp(world.x, minX, maxX), Mathf.Clamp(world.y, minY, maxY));
    }
}
