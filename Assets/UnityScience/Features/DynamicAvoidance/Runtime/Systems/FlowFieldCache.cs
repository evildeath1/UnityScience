using UnityEngine;

/// <summary>
/// (goalId, chunkCoord) → FlowFieldGrid 的 LRU 缓存。容量在构造时固定。
/// 所有 FlowFieldGrid 实例都在 ctor 中预分配，运行时只在槽位间复用，不再 new。
/// </summary>
internal sealed class FlowFieldCache
{
    private readonly FlowFieldGrid[] slots;
    private readonly int             capacity;
    public int Count { get; private set; }

    public FlowFieldCache(int capacity, int cellsPerSide, float cellSize)
    {
        this.capacity = capacity;
        slots = new FlowFieldGrid[capacity];
        for (int i = 0; i < capacity; i++)
        {
            slots[i] = new FlowFieldGrid(cellsPerSide, cellSize);
        }
        Count = 0;
    }

    /// <summary>
    /// 查找并 touch。命中返回流场实例（无视 Ready 状态——调用方需要自己检查 Ready）；
    /// 未命中返回 null。
    /// </summary>
    public FlowFieldGrid TryGet(Vector2Int chunkCoord, int goalId, int goalVersion, int frame)
    {
        for (int i = 0; i < Count; i++)
        {
            var slot = slots[i];
            if (slot.ChunkCoord == chunkCoord &&
                slot.GoalId == goalId &&
                slot.GoalVersion == goalVersion)
            {
                slot.LastTouchedFrame = frame;
                return slot;
            }
        }
        return null;
    }

    /// <summary>
    /// 为 (chunkCoord, goalId, goalVersion) 取一个空槽（未 Ready），如有同 key 旧槽则重用，
    /// 否则淘汰 LRU。调用方拿到后须 ResetForBake + StartBake。
    /// </summary>
    public FlowFieldGrid Acquire(Vector2Int chunkCoord, int goalId, int goalVersion, int frame)
    {
        // 如已存在 (同 chunkCoord, 同 goalId) 直接重置该槽
        for (int i = 0; i < Count; i++)
        {
            var slot = slots[i];
            if (slot.ChunkCoord == chunkCoord && slot.GoalId == goalId)
            {
                slot.ResetForBake(chunkCoord, goalId, goalVersion);
                slot.LastTouchedFrame = frame;
                return slot;
            }
        }

        FlowFieldGrid target;
        if (Count < capacity)
        {
            target = slots[Count];
            Count++;
        }
        else
        {
            // 找 LastTouchedFrame 最小的槽
            int lruIdx = 0;
            int lruFrame = slots[0].LastTouchedFrame;
            for (int i = 1; i < Count; i++)
            {
                if (slots[i].LastTouchedFrame < lruFrame)
                {
                    lruFrame = slots[i].LastTouchedFrame;
                    lruIdx = i;
                }
            }
            target = slots[lruIdx];
        }

        target.ResetForBake(chunkCoord, goalId, goalVersion);
        target.LastTouchedFrame = frame;
        return target;
    }

    public void InvalidateGoal(int goalId)
    {
        // 把 slots[0..Count) 内所有 GoalId==goalId 的槽搬到末尾，然后 Count 缩减
        int writeIdx = 0;
        for (int readIdx = 0; readIdx < Count; readIdx++)
        {
            if (slots[readIdx].GoalId != goalId)
            {
                if (readIdx != writeIdx)
                {
                    var tmp = slots[writeIdx];
                    slots[writeIdx] = slots[readIdx];
                    slots[readIdx] = tmp;
                }
                writeIdx++;
            }
            else
            {
                slots[readIdx].Ready = false;
            }
        }
        Count = writeIdx;
    }
}
