using UnityEngine;

public struct CollisionEvent
{
    public int entityA;
    public int entityB;
    public byte type; // 0=Enter, 1=Stay, 2=Exit
}

public class CollisionSystem
{
    private readonly EntityManager em;
    private readonly CollisionConfig config;
    private readonly UniformGrid grid;

    // 碰撞事件输出
    private readonly CollisionEvent[] events;
    private int eventCount;

    // 碰撞对缓存（上一帧）—— 固定大小哈希表
    private readonly ulong[] pairKeys;
    private readonly bool[] pairActive;
    private readonly int pairCapacity;

    // 当前帧碰撞对
    private readonly ulong[] currentPairKeys;
    private readonly bool[] currentPairActive;

    // 溢出计数（用于诊断）
    private int pairOverflowCount;

    public CollisionSystem(EntityManager em, CollisionConfig config, float worldWidth, float worldHeight, int maxEvents = 10000)
    {
        this.em = em;
        this.config = config;
        this.grid = new UniformGrid(worldWidth, worldHeight, config.gridCellSize, em.Capacity);

        // 断言：gridCellSize 必须 >= 2 * 最大碰撞体半径，否则宽阶段会漏检
        Debug.Assert(config.gridCellSize >= 2f * config.maxColliderRadius,
            $"[CollisionSystem] gridCellSize ({config.gridCellSize}) must be >= 2x maxColliderRadius ({config.maxColliderRadius}).");

        events = new CollisionEvent[maxEvents];
        eventCount = 0;

        // 哈希表容量为实体容量的 2 倍，减少冲突
        pairCapacity = em.Capacity * 2;
        pairKeys = new ulong[pairCapacity];
        pairActive = new bool[pairCapacity];
        currentPairKeys = new ulong[pairCapacity];
        currentPairActive = new bool[pairCapacity];
    }

    public void Update(int frameCount)
    {
        eventCount = 0;
        pairOverflowCount = 0;

        // 清空当前帧碰撞对
        System.Array.Clear(currentPairActive, 0, pairCapacity);

        // 重建网格
        grid.Clear();
        for (int i = 0; i < em.Capacity; i++)
        {
            if (!em.AliveFlags[i]) continue;
            grid.Insert(i, em.Positions[i]);
        }

        // 宽阶段 + 窄阶段
        for (int cy = 0; cy < grid.CellCountY; cy++)
        {
            for (int cx = 0; cx < grid.CellCountX; cx++)
            {
                int[] cellA = grid.GetCellEntities(cx, cy, out int countA);
                if (countA == 0) continue;

                // 检查本格子内的碰撞对
                CheckCellPairs(cellA, countA, cellA, countA, true, frameCount);

                // 检查与相邻格子（只检查右、下、右下、左下，避免重复）
                if (cx + 1 < grid.CellCountX)
                {
                    int[] cellB = grid.GetCellEntities(cx + 1, cy, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
                if (cy + 1 < grid.CellCountY)
                {
                    int[] cellB = grid.GetCellEntities(cx, cy + 1, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
                if (cx + 1 < grid.CellCountX && cy + 1 < grid.CellCountY)
                {
                    int[] cellB = grid.GetCellEntities(cx + 1, cy + 1, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
                if (cx - 1 >= 0 && cy + 1 < grid.CellCountY)
                {
                    int[] cellB = grid.GetCellEntities(cx - 1, cy + 1, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
            }
        }

        // 生成 Exit 事件：上一帧存在但当前帧不存在的碰撞对
        // 注意：必须通过 key 查找而非槽位比较，因为开放地址哈希表的槽位跨帧不稳定
        // 当哈希表溢出时，currentPairActive 不完整，跳过 Exit 扫描避免误发事件
        if (pairOverflowCount == 0)
        {
            for (int i = 0; i < pairCapacity; i++)
            {
                if (!pairActive[i]) continue;
                ulong key = pairKeys[i];
                if (FindInTable(currentPairKeys, currentPairActive, key)) continue;
                // 上帧碰撞，本帧未碰撞 → Exit
                int ea = (int)(key >> 32);
                int eb = (int)(key & 0xFFFFFFFF);
                if (em.AliveFlags[ea] && em.AliveFlags[eb])
                {
                    AddEvent(ea, eb, 2); // Exit
                }
            }
        }

        if (pairOverflowCount > 0)
        {
            // 溢出时保留上一帧缓存不变，避免不完整快照导致下帧误发 Exit/Enter
            Debug.LogWarning($"[CollisionSystem] Pair hash table overflow: {pairOverflowCount} pairs dropped. Consider increasing entity capacity or reducing active collisions.");
        }
        else
        {
            // 仅在非溢出帧更新碰撞对缓存
            System.Array.Copy(currentPairKeys, pairKeys, pairCapacity);
            System.Array.Copy(currentPairActive, pairActive, pairCapacity);
        }
    }

    private void CheckCellPairs(int[] cellA, int countA, int[] cellB, int countB, bool sameCell, int frameCount)
    {
        for (int i = 0; i < countA; i++)
        {
            int ea = cellA[i];
            int startJ = sameCell ? i + 1 : 0;
            for (int j = startJ; j < countB; j++)
            {
                int eb = cellB[j];
                if (ea == eb) continue;

                int layerA = em.LayerMasks[ea];
                int layerB = em.LayerMasks[eb];

                // 碰撞层矩阵过滤
                if (!config.ShouldCheckThisFrame(layerA, layerB, frameCount)) continue;

                // 窄阶段检测
                if (!NarrowPhase(ea, eb)) continue;

                // 碰撞发生
                ulong key = MakePairKey(ea, eb);

                // 先查旧表判断 Enter/Stay（在溢出判断之前，避免 pairOverflowCount 污染）
                bool wasCollidingPrev = FindInTable(pairKeys, pairActive, key);

                int slot = FindOrInsertSlot(currentPairKeys, currentPairActive, key);
                if (slot < 0)
                {
                    pairOverflowCount++;
                    continue; // 哈希表已满，跳过
                }
                currentPairActive[slot] = true;
                currentPairKeys[slot] = key;

                AddEvent(ea, eb, wasCollidingPrev ? (byte)1 : (byte)0);
            }
        }
    }

    private bool NarrowPhase(int a, int b)
    {
        byte typeA = em.ColliderTypes[a];
        byte typeB = em.ColliderTypes[b];
        Vector2 posA = em.Positions[a];
        Vector2 posB = em.Positions[b];
        Vector2 sizeA = em.ColliderSizes[a];
        Vector2 sizeB = em.ColliderSizes[b];

        if (typeA == 0 && typeB == 0) return CircleVsCircle(posA, sizeA.x, posB, sizeB.x);
        if (typeA == 1 && typeB == 1) return AABBvsAABB(posA, sizeA, posB, sizeB);
        // Circle vs AABB
        if (typeA == 0 && typeB == 1) return CircleVsAABB(posA, sizeA.x, posB, sizeB);
        return CircleVsAABB(posB, sizeB.x, posA, sizeA);
    }

    private static bool CircleVsCircle(Vector2 posA, float rA, Vector2 posB, float rB)
    {
        float dx = posA.x - posB.x;
        float dy = posA.y - posB.y;
        float rSum = rA + rB;
        return (dx * dx + dy * dy) < (rSum * rSum);
    }

    private static bool AABBvsAABB(Vector2 posA, Vector2 halfA, Vector2 posB, Vector2 halfB)
    {
        float dx = Mathf.Abs(posA.x - posB.x);
        float dy = Mathf.Abs(posA.y - posB.y);
        return dx < (halfA.x + halfB.x) && dy < (halfA.y + halfB.y);
    }

    private static bool CircleVsAABB(Vector2 circlePos, float radius, Vector2 boxPos, Vector2 boxHalf)
    {
        float closestX = Mathf.Clamp(circlePos.x, boxPos.x - boxHalf.x, boxPos.x + boxHalf.x);
        float closestY = Mathf.Clamp(circlePos.y, boxPos.y - boxHalf.y, boxPos.y + boxHalf.y);
        float dx = circlePos.x - closestX;
        float dy = circlePos.y - closestY;
        return (dx * dx + dy * dy) < (radius * radius);
    }

    private void AddEvent(int a, int b, byte type)
    {
        if (eventCount >= events.Length) return;
        events[eventCount].entityA = a;
        events[eventCount].entityB = b;
        events[eventCount].type = type;
        eventCount++;
    }

    private static ulong MakePairKey(int a, int b)
    {
        int lo = a < b ? a : b;
        int hi = a < b ? b : a;
        return ((ulong)lo << 32) | (uint)hi;
    }

    private int FindOrInsertSlot(ulong[] keys, bool[] active, ulong key)
    {
        int slot = (int)(key % (ulong)pairCapacity);
        for (int probe = 0; probe < pairCapacity; probe++)
        {
            if (!active[slot] || keys[slot] == key) return slot;
            slot = (slot + 1) % pairCapacity;
        }
        return -1; // 哈希表已满
    }

    private bool FindInTable(ulong[] keys, bool[] active, ulong key)
    {
        int slot = (int)(key % (ulong)pairCapacity);
        for (int probe = 0; probe < pairCapacity; probe++)
        {
            if (!active[slot]) return false;
            if (keys[slot] == key) return true;
            slot = (slot + 1) % pairCapacity;
        }
        return false;
    }

    public CollisionEvent[] GetEvents(out int count)
    {
        count = eventCount;
        return events;
    }
}
