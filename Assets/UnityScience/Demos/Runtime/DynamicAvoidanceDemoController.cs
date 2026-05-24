using UnityEngine;

/// <summary>
/// 装配 AvoidanceManager + adapter 的 demo 宿主。挂在场景根 GameObject 上。
/// </summary>
public sealed class DynamicAvoidanceDemoController : MonoBehaviour
{
    [Header("引用")]
    public AvoidanceConfig Config;
    public EntityAgentAdapter AgentAdapter;
    [Tooltip("拖任意实现 IObstacleProvider 的 MonoBehaviour 组件（TilemapObstacleAdapter / SimpleObstacleListAdapter 等）")]
    public MonoBehaviour ObstacleAdapter;
    public GoalDispatcher GoalSource;
    public DebugRenderer Debugger;
    public Camera MainCamera;

    private AvoidanceManager manager;

    void Start()
    {
        manager = new AvoidanceManager(Config);
        manager.SetAgentProvider(AgentAdapter);
        // 通过接口注入：拖入的 MonoBehaviour 必须实现 IObstacleProvider
        var obstacleProvider = ObstacleAdapter as IObstacleProvider;
        if (obstacleProvider == null && ObstacleAdapter != null)
            Debug.LogError($"[DynamicAvoidance] {ObstacleAdapter.GetType().Name} 未实现 IObstacleProvider，将无视障碍跑流场。");
        manager.SetObstacleProvider(obstacleProvider);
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
