using UnityEngine;

/// <summary>
/// 把 EntityFramework.EntityManager 里的实体映射成 DynamicAvoidance 看得到的 agent。
/// 注意：本 Adapter 自己维护"哪些实体是 agent"的并行映射（agentToEntity 索引数组），
/// 避免污染 EntityManager 的核心数据结构。
/// </summary>
public sealed class EntityAgentAdapter : MonoBehaviour, IAgentProvider
{
    [Header("引用")]
    public GameManager GameManager;         // 持有 EntityManager 的宿主
    [Tooltip("Layer 值视作 agent，例如 1 = 敌人")]
    public byte AgentLayer = 1;

    [Header("默认参数")]
    public float DefaultMaxSpeed = 2f;
    public int   DefaultGoalId   = 0;

    private int[] entityToAgentIndex;
    private int   agentCount;
    private int[] agentToEntityIndex;

    public int AgentCount => agentCount;

    void Awake()
    {
        int cap = 2048;
        entityToAgentIndex = new int[cap];
        agentToEntityIndex = new int[cap];
        agentCount = 0;
    }

    void Update()
    {
        var em = GameManager.EntityManager;
        agentCount = 0;
        int capacity = em.Capacity;
        for (int i = 0; i < capacity && agentCount < agentToEntityIndex.Length; i++)
        {
            if (em.AliveFlags[i] && em.LayerMasks[i] == AgentLayer)
            {
                agentToEntityIndex[agentCount] = i;
                entityToAgentIndex[i] = agentCount;
                agentCount++;
            }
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
            writer.GoalId[a]   = DefaultGoalId;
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
