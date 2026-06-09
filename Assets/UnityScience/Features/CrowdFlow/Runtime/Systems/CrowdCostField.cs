using UnityEngine;

/// <summary>
/// 整图障碍代价场（CPU 权威）。每 cell 一个 byte：0 = 可走，非 0 = 阻挡（墙）。
/// 这是寻路的唯一真相源——宿主游戏逻辑用 <see cref="StampBoxWorld"/> / <see cref="SetBlocked"/> 在运行时高频改地形。
///
/// 任何实际改变都会自增 <see cref="Version"/>（流场据此判断是否需要重烘）并扩张脏矩形 DirtyMin/Max
/// （ClearanceField 据此做增量重算）。全 CPU、无 GPU 回读，因此高频地形变化不产生同步 stall。
/// </summary>
internal sealed class CrowdCostField
{
    public readonly CrowdGridSpace Space;
    public readonly byte[] Blocked;     // 0=可走 1=墙

    public int Version { get; private set; }

    // 脏矩形（cell 空间，闭区间）；DirtyMinX > DirtyMaxX 表示无脏区
    public int DirtyMinX, DirtyMinY, DirtyMaxX, DirtyMaxY;
    public bool HasDirty => DirtyMinX <= DirtyMaxX;

    public CrowdCostField(CrowdGridSpace space)
    {
        Space = space;
        Blocked = new byte[space.CellCount];
        ClearDirty();
    }

    public bool IsBlocked(int cx, int cy)
        => Space.InBounds(cx, cy) && Blocked[Space.Index(cx, cy)] != 0;

    public void ClearDirty()
    {
        DirtyMinX = int.MaxValue; DirtyMinY = int.MaxValue;
        DirtyMaxX = int.MinValue; DirtyMaxY = int.MinValue;
    }

    private void ExpandDirty(int cx, int cy)
    {
        if (cx < DirtyMinX) DirtyMinX = cx;
        if (cy < DirtyMinY) DirtyMinY = cy;
        if (cx > DirtyMaxX) DirtyMaxX = cx;
        if (cy > DirtyMaxY) DirtyMaxY = cy;
    }

    /// <summary>设置单个 cell 的阻挡状态；仅在值实际改变时自增 Version 并扩张脏矩形。</summary>
    public void SetBlocked(int cx, int cy, bool blocked)
    {
        if (!Space.InBounds(cx, cy)) return;
        byte v = (byte)(blocked ? 1 : 0);
        int idx = Space.Index(cx, cy);
        if (Blocked[idx] == v) return;
        Blocked[idx] = v;
        Version++;
        ExpandDirty(cx, cy);
    }

    /// <summary>按 cell 矩形批量设置（闭区间），自动钳制到界内。</summary>
    public void StampBoxCells(int cxMin, int cyMin, int cxMax, int cyMax, bool blocked)
    {
        cxMin = Mathf.Max(0, cxMin); cyMin = Mathf.Max(0, cyMin);
        cxMax = Mathf.Min(Space.Width - 1, cxMax); cyMax = Mathf.Min(Space.Height - 1, cyMax);
        for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
                SetBlocked(cx, cy, blocked);
    }

    /// <summary>按世界 AABB 批量设置阻挡（造墙/拆墙）。</summary>
    public void StampBoxWorld(Vector2 worldMin, Vector2 worldMax, bool blocked)
    {
        Space.TryWorldToCell(worldMin, out int cxMin, out int cyMin);
        Space.TryWorldToCell(worldMax, out int cxMax, out int cyMax);
        StampBoxCells(cxMin, cyMin, cxMax, cyMax, blocked);
    }

    /// <summary>按世界圆形批量设置阻挡（炸墙/造塔）。</summary>
    public void StampCircleWorld(Vector2 center, float radius, bool blocked)
    {
        Space.TryWorldToCell(new Vector2(center.x - radius, center.y - radius), out int cxMin, out int cyMin);
        Space.TryWorldToCell(new Vector2(center.x + radius, center.y + radius), out int cxMax, out int cyMax);
        cxMin = Mathf.Max(0, cxMin); cyMin = Mathf.Max(0, cyMin);
        cxMax = Mathf.Min(Space.Width - 1, cxMax); cyMax = Mathf.Min(Space.Height - 1, cyMax);
        float r2 = radius * radius;
        for (int cy = cyMin; cy <= cyMax; cy++)
        {
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                Vector2 c = Space.CellCenter(cx, cy);
                float dx = c.x - center.x, dy = c.y - center.y;
                if (dx * dx + dy * dy <= r2) SetBlocked(cx, cy, blocked);
            }
        }
    }

    /// <summary>从批量障碍源整图载入（初始关卡）。</summary>
    public void LoadFrom(ICrowdObstacleSource source)
    {
        if (source == null) return;
        for (int cy = 0; cy < Space.Height; cy++)
            for (int cx = 0; cx < Space.Width; cx++)
                SetBlocked(cx, cy, source.IsBlocked(cx, cy));
    }

    /// <summary>全部清空为可走。</summary>
    public void Fill(bool blocked)
        => StampBoxCells(0, 0, Space.Width - 1, Space.Height - 1, blocked);
}
