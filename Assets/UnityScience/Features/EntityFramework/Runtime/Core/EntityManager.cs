using UnityEngine;

public class EntityManager
{
    // SoA 数据数组
    public Vector2[] Positions;
    public Vector2[] Velocities;
    public float[] Rotations;
    public Vector2[] Scales;
    public byte[] ColliderTypes;    // 0=Circle, 1=AABB
    public Vector2[] ColliderSizes; // Circle: x=radius, AABB: x=halfW, y=halfH
    public byte[] LayerMasks;
    public ushort[] SpriteIds;
    public Color32[] Colors;
    public bool[] AliveFlags;
    public ushort[] Tags;

    public float[] AnimTimes;
    public ushort[] AnimDataIds;
    public bool[] AnimEnabled;

    // 对象池
    public int Capacity { get; private set; }
    public int ActiveCount { get; private set; }

    private int[] freeStack;
    private int freeTop;

    // 紧凑活跃索引
    private int[] activeIndices;
    private int activeIndicesCount;

    // 生命周期事件：让外部 adapter（如 Light2D 阴影、SDF 帧动画）能在槽位复用时清理自己的并行数组，
    // 不污染 EntityManager 数据结构。回调在 Spawn/Despawn 写完内部状态后触发。
    public event System.Action<int> EntitySpawned;
    public event System.Action<int> EntityDespawned;

    public EntityManager(int capacity, int maxEvents)
    {
        Capacity = capacity;
        Positions = new Vector2[capacity];
        Velocities = new Vector2[capacity];
        Rotations = new float[capacity];
        Scales = new Vector2[capacity];
        ColliderTypes = new byte[capacity];
        ColliderSizes = new Vector2[capacity];
        LayerMasks = new byte[capacity];
        SpriteIds = new ushort[capacity];
        Colors = new Color32[capacity];
        AliveFlags = new bool[capacity];
        Tags = new ushort[capacity];

        AnimTimes = new float[capacity];
        AnimDataIds = new ushort[capacity];
        AnimEnabled = new bool[capacity];

        freeStack = new int[capacity];
        freeTop = capacity;
        for (int i = capacity - 1; i >= 0; i--)
        {
            freeStack[capacity - 1 - i] = i;
        }

        activeIndices = new int[capacity];
        activeIndicesCount = 0;
        ActiveCount = 0;
    }

    public int Spawn()
    {
        if (freeTop == 0) return -1;
        freeTop--;
        int idx = freeStack[freeTop];
        AliveFlags[idx] = true;
        Positions[idx] = Vector2.zero;
        Velocities[idx] = Vector2.zero;
        Rotations[idx] = 0f;
        Scales[idx] = Vector2.one;
        Colors[idx] = new Color32(255, 255, 255, 255);
        AnimTimes[idx] = 0f;
        AnimDataIds[idx] = 0;
        AnimEnabled[idx] = false;
        ActiveCount++;
        EntitySpawned?.Invoke(idx);
        return idx;
    }

    public void Despawn(int index)
    {
        if (!AliveFlags[index]) return;
        AliveFlags[index] = false;
        ActiveCount--;
        // 先 invoke 再 push freeStack：若订阅者在回调中重入 Spawn()，
        // 此时 freeStack 还未包含 index，新 Spawn 不会拿到正在退役的同一槽位，
        // 避免后续 Despawned 订阅者把刚 Spawn 实体的状态清掉的鬼影 bug。
        EntityDespawned?.Invoke(index);
        freeStack[freeTop] = index;
        freeTop++;
    }

    public void RebuildActiveIndices()
    {
        activeIndicesCount = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (AliveFlags[i])
            {
                activeIndices[activeIndicesCount] = i;
                activeIndicesCount++;
            }
        }
    }

    public int[] GetActiveIndices(out int count)
    {
        count = activeIndicesCount;
        return activeIndices;
    }
}
