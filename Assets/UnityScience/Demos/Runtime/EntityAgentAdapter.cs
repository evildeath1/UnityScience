using UnityEngine;

/// <summary>
/// 把 EntityFramework.EntityManager 里的实体映射成 DynamicAvoidance 看得到的 agent。
/// 注意：本 Adapter 自己维护"哪些实体是 agent"的并行映射（agentToEntity 索引数组），
/// 避免污染 EntityManager 的核心数据结构。
///
/// 执行顺序提前到 -100，确保本帧 Update 先于 DynamicAvoidanceDemoController.Update→AvoidanceManager.Tick
/// 完成 agent 列表重建，避免读到 stale 映射。
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class EntityAgentAdapter : MonoBehaviour, IAgentProvider
{
    [Header("引用")]
    public GameManager GameManager;         // 持有 EntityManager 的宿主
    [Tooltip("Layer 值视作 agent，例如 1 = 敌人")]
    public byte AgentLayer = 1;

    [Header("默认参数")]
    public float DefaultMaxSpeed = 2f;
    public int   DefaultGoalId   = 0;
    [Tooltip("勾选后按 spawn 时的 X 正负一次性分配 goalId 0/1（多目标演示用）；不勾选则全部使用 DefaultGoalId")]
    public bool  SplitByX        = false;

    // 与 EntityManager.Capacity 同步的并行数组（首次 Update 时按需扩容）
    private int[]  entityToAgentIndex;
    private int[]  agentToEntityIndex;
    // 每个 entity slot 缓存的 goalId（spawn 边沿一次性写入，运行中不变，避免 goal flapping）
    private int[]  entityGoalId;
    // 上一帧该 slot 是否被 layer-match 实体占用，用于检测 spawn 边沿
    private bool[] entityWasAlive;
    private int    agentCount;

    public int AgentCount => agentCount;

    void Update()
    {
        if (GameManager == null) { agentCount = 0; return; }
        var em = GameManager.EntityManager;
        if (em == null) { agentCount = 0; return; }

        // 按 EntityManager.Capacity 延迟分配/扩容，避免硬编码 cap 导致越界
        int cap = em.Capacity;
        if (entityToAgentIndex == null || entityToAgentIndex.Length < cap)
        {
            entityToAgentIndex = new int[cap];
            agentToEntityIndex = new int[cap];
            entityGoalId       = new int[cap];
            entityWasAlive     = new bool[cap];
        }

        agentCount = 0;
        for (int i = 0; i < cap; i++)
        {
            bool alive = em.AliveFlags[i] && em.LayerMasks[i] == AgentLayer;
            if (alive)
            {
                if (!entityWasAlive[i])
                {
                    // spawn 边沿：按当前位置一次性分配 goalId，之后不再变（避免 x 跨 0 时反复切换）
                    entityGoalId[i] = SplitByX
                        ? (em.Positions[i].x < 0f ? 0 : 1)
                        : DefaultGoalId;
                }
                agentToEntityIndex[agentCount] = i;
                entityToAgentIndex[i] = agentCount;
                agentCount++;
            }
            entityWasAlive[i] = alive;
        }
    }

    public void PullSnapshot(AgentSnapshotWriter writer)
    {
        var em = GameManager.EntityManager;
        for (int a = 0; a < writer.Count; a++)
        {
            int e = agentToEntityIndex[a];
            writer.Pos[a]      = em.Positions[e];
            writer.PrefVel[a]  = em.Velocities[e];
            writer.Radius[a]   = em.ColliderTypes[e] == 0 ? em.ColliderSizes[e].x : Mathf.Max(em.ColliderSizes[e].x, em.ColliderSizes[e].y);
            writer.MaxSpeed[a] = DefaultMaxSpeed;
            writer.GoalId[a]   = entityGoalId[e];
        }
    }

    public void PushResults(AgentResultReader reader)
    {
        var em = GameManager.EntityManager;
        for (int a = 0; a < reader.Count; a++)
        {
            int e = agentToEntityIndex[a];
            em.Velocities[e] = reader.NewVel[a];
        }
    }
}
