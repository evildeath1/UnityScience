using UnityEngine;

/// <summary>
/// 单例风格的"多 cell 并行溶解计时器"。
/// 文章思路要点 7：点击解锁瞬间立即提交 R 通道；B 通道由本计时器以缓动方式从 0 推到 1，
/// 不同 cell 之间互不影响。运行时零分配：空闲槽位用 freeStack 复用。
/// </summary>
internal sealed class DissolveTimer
{
    private struct Slot
    {
        public int cellIdx;
        public float elapsed;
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
    /// 启动指定 cell 的溶解。若同一 cell 已 active 则忽略，避免动画重置造成观感跳动。
    /// </summary>
    public void Start(int cellIdx)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].active && slots[i].cellIdx == cellIdx)
            {
                return;
            }
        }

        if (freeTop <= 0)
        {
            return;
        }

        int slotIdx = freeStack[--freeTop];
        slots[slotIdx].cellIdx = cellIdx;
        slots[slotIdx].elapsed = 0f;
        slots[slotIdx].active = true;
    }

    /// <summary>
    /// 每帧推进所有活跃 slot，把缓动后的进度写到 grid 的 B 通道。
    /// </summary>
    public void Tick(float dt, FogGrid grid, float duration)
    {
        if (duration <= 0f) duration = 0.0001f;

        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].active) continue;

            slots[i].elapsed += dt;
            float t = Mathf.Clamp01(slots[i].elapsed / duration);
            byte b = (byte)(Mathf.SmoothStep(0f, 1f, t) * 255f);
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
