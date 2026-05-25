using UnityEngine;

/// <summary>
/// 多 cell 并行溶解计时器（双向）。
/// Forward 方向把 B 通道从 0 推到 255（用于解锁/进入视野）；
/// Backward 方向把 B 通道从 255 推回 0（用于离开视野后回云）。
/// 同一 cell 在反向重入时按当前进度做无缝衔接，B 值不跳变。
/// 运行时零分配：空闲槽位由 freeStack 复用。
/// </summary>
internal sealed class DissolveTimer
{
    // 防 0 除：duration 实际为 0 时退化到瞬间完成（避免 NaN）
    private const float MinDuration = 0.0001f;

    /// <summary>
    /// 溶解方向：Forward = 解锁淡入（云退散），Backward = 离开淡出（云覆盖回来）。
    /// </summary>
    public enum Direction : byte
    {
        Forward = 0,
        Backward = 1,
    }

    private struct Slot
    {
        public int cellIdx;
        public float elapsed;
        public Direction dir;
        public bool active;
    }

    private readonly Slot[] slots;
    private readonly int[] freeStack;
    private int freeTop;

    public DissolveTimer(int capacity)
    {
        if (capacity <= 0) capacity = 64;
        slots = new Slot[capacity];
        freeStack = new int[capacity];
        for (int i = 0; i < capacity; i++)
        {
            freeStack[i] = capacity - 1 - i;
        }
        freeTop = capacity;
    }

    /// <summary>
    /// 启动指定 cell 的溶解。规则：
    /// - 若同 cell 已 active 且方向相同 → 忽略，避免动画重置造成观感跳动；
    /// - 若同 cell 已 active 但方向相反 → 复用 slot 并反转方向，按当前 t 计算无缝衔接的 elapsed；
    /// - 否则从 freeStack 申请新 slot。
    /// </summary>
    public void Start(int cellIdx, Direction dir, float forwardDuration, float backwardDuration)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].active || slots[i].cellIdx != cellIdx) continue;

            if (slots[i].dir == dir)
            {
                // 同向重入：忽略
                return;
            }

            // 反向重入：无缝衔接
            // SmoothStep(0,1,x) 满足 SmoothStep(0,1,1-x) = 1 - SmoothStep(0,1,x)，
            // 所以希望切换后 B 值连续：新 t' 满足 t' = 1 - 当前 t
            float oldDur = Mathf.Max(MinDuration, slots[i].dir == Direction.Forward ? forwardDuration : backwardDuration);
            float tOld = Mathf.Clamp01(slots[i].elapsed / oldDur);
            float newDur = Mathf.Max(MinDuration, dir == Direction.Forward ? forwardDuration : backwardDuration);
            slots[i].dir = dir;
            slots[i].elapsed = newDur * (1f - tOld);
            return;
        }

        if (freeTop <= 0)
        {
            return;
        }

        int slotIdx = freeStack[--freeTop];
        slots[slotIdx].cellIdx = cellIdx;
        slots[slotIdx].elapsed = 0f;
        slots[slotIdx].dir = dir;
        slots[slotIdx].active = true;
    }

    /// <summary>
    /// 每帧推进所有活跃 slot，把缓动后的进度写到 grid 的 B 通道。
    /// 正向：B = SmoothStep(0,1,t) * 255；反向：B = (1 - SmoothStep(0,1,t)) * 255。
    /// </summary>
    public void Tick(float dt, FogGrid grid, float forwardDuration, float backwardDuration)
    {
        forwardDuration = Mathf.Max(MinDuration, forwardDuration);
        backwardDuration = Mathf.Max(MinDuration, backwardDuration);

        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].active) continue;

            slots[i].elapsed += dt;
            float dur = slots[i].dir == Direction.Forward ? forwardDuration : backwardDuration;
            float t = Mathf.Clamp01(slots[i].elapsed / dur);
            float s = Mathf.SmoothStep(0f, 1f, t);
            byte b = slots[i].dir == Direction.Forward
                ? (byte)(s * 255f)
                : (byte)((1f - s) * 255f);
            grid.WriteB(slots[i].cellIdx, b);

            if (t >= 1f)
            {
                slots[i].active = false;
                if (freeTop < freeStack.Length)
                {
                    freeStack[freeTop++] = i;
                }
            }
        }
    }

    public void Clear()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].active = false;
            freeStack[i] = slots.Length - 1 - i;
        }
        freeTop = slots.Length;
    }
}
