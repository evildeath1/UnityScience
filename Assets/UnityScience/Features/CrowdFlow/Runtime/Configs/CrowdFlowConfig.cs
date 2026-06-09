using UnityEngine;

/// <summary>
/// CrowdFlow 群体寻路避障的全局配置（ScriptableObject）。
/// 涵盖容量、世界网格、流场烘焙、LOD、廉价局部避障、到达、近墙排斥、移动障碍等全部可调参数。
/// 设计目标：WebGL 纯 CPU 单线程下约 2000 单位共享少数目标 + 动态障碍，运行时零分配。
/// </summary>
[CreateAssetMenu(fileName = "CrowdFlowConfig", menuName = "UnityScience/CrowdFlow/Config")]
public sealed class CrowdFlowConfig : ScriptableObject
{
    [Header("容量")]
    [Tooltip("同屏单位上限；超过会被池截断")]
    public int maxAgents = 2048;

    [Tooltip("共享目标数量上限（每个目标一张全图流场）")]
    public int maxGoals = 4;

    [Tooltip("单位默认碰撞半径（米）；Spawn 时可逐个覆盖")]
    public float defaultAgentRadius = 0.35f;

    [Tooltip("单位默认最大速度（米/秒）；Spawn 时可逐个覆盖")]
    public float defaultMaxSpeed = 5f;

    [Header("世界网格（有界地图）")]
    [Tooltip("网格一行的 cell 数")]
    public int gridWidth = 128;

    [Tooltip("网格一列的 cell 数")]
    public int gridHeight = 128;

    [Tooltip("每 cell 的世界尺寸（米）。世界范围 = gridWidth*cellSize × gridHeight*cellSize")]
    public float cellSize = 0.5f;

    [Tooltip("网格中心的世界坐标（网格以此为中心铺开）")]
    public Vector2 worldCenter = Vector2.zero;

    [Header("流场烘焙")]
    [Tooltip("每帧烘焙时间预算（毫秒）。整图 BFS 跨帧断点续算，超预算的部分顺延")]
    public float bakeBudgetMsPerFrame = 1.0f;

    [Tooltip("目标移动超过此距离（米）才触发该目标流场重烘，避免每微小移动都重烘")]
    public float goalMoveRebakeThreshold = 0.5f;

    [Tooltip("8 邻接对角移动的代价（直邻为 1）。√2 ≈ 1.4142 让路径接近欧氏最短")]
    public float diagonalCost = 1.41421356f;

    [Header("LOD（按相机距离分级）")]
    [Tooltip("距相机 ≤ 此距离为 Near：完整分离 + 软体推开")]
    public float lodNearRadius = 20f;

    [Tooltip("距相机 ≤ 此距离为 Mid：分离 + 时间切片软体")]
    public float lodMidRadius = 60f;

    [Tooltip("Mid 档软体推开时间切片帧数：每 T 帧轮一次")]
    public int midTimeSliceFrames = 2;

    [Header("局部避障（廉价 separation + 软体推开）")]
    [Tooltip("分离力邻居查询半径（米）")]
    public float separationRadius = 1.2f;

    [Tooltip("分离力强度")]
    public float separationStrength = 8f;

    [Tooltip("期望速度逼近的加速度（米/秒²），用于速度平滑")]
    public float steeringAccel = 40f;

    [Tooltip("软体重叠推开迭代次数（1~2 足够）")]
    public int softPushIterations = 2;

    [Header("到达")]
    [Tooltip("距真实目标点 ≤ 此距离视为已到达：停下但仍作为障碍让后到者环形堆积")]
    public float arrivalRadius = 0.8f;

    [Header("近墙排斥（基于 ClearanceField 距离场）")]
    [Tooltip("是否启用近墙排斥（关闭可省去距离场重算开销）")]
    public bool enableWallRepulsion = true;

    [Tooltip("距最近墙 ≤ 此距离开始受排斥力（米）")]
    public float wallRepelDistance = 1.0f;

    [Tooltip("近墙排斥强度")]
    public float wallRepelStrength = 6f;

    [Header("移动障碍（Boss / 载具，不进流场）")]
    [Tooltip("同时存在的移动障碍上限")]
    public int maxMovingObstacles = 16;

    [Tooltip("在障碍半径之外多远（米）开始主动绕行排斥")]
    public float movingObstacleAvoidMargin = 1.0f;

    [Tooltip("移动障碍主动绕行排斥强度")]
    public float movingObstacleAvoidStrength = 10f;

    // ---- 派生工具 ----
    /// <summary>构造该配置对应的网格坐标系。</summary>
    public CrowdGridSpace BuildGridSpace()
        => new CrowdGridSpace(
            Mathf.Max(1, gridWidth),
            Mathf.Max(1, gridHeight),
            Mathf.Max(0.01f, cellSize),
            worldCenter);
}
