using UnityEngine;

/// <summary>
/// 装配 AvoidanceManager + adapter 的 demo 宿主。挂在场景根 GameObject 上。
/// </summary>
public sealed class DynamicAvoidanceDemoController : MonoBehaviour
{
    [Header("引用")]
    public AvoidanceConfig Config;
    public EntityAgentAdapter AgentAdapter;
    public TilemapObstacleAdapter ObstacleAdapter;
    public GoalDispatcher GoalSource;
    public DebugRenderer Debugger;
    public Camera MainCamera;

    private AvoidanceManager manager;

    void Start()
    {
        manager = new AvoidanceManager(Config);
        manager.SetAgentProvider(AgentAdapter);
        manager.SetObstacleProvider(ObstacleAdapter);
        manager.SetGoalSource(GoalSource);
        if (Debugger != null) Debugger.Manager = manager;
    }

    void Update()
    {
        if (manager == null) return;
        Vector2 cameraCenter = MainCamera != null
            ? (Vector2)MainCamera.transform.position
            : Vector2.zero;
        manager.Tick(Time.deltaTime, cameraCenter);
    }
}
