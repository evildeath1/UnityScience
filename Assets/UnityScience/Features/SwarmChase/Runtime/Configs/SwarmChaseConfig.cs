using UnityEngine;

/// <summary>
/// SwarmChase（土豆兄弟式追击）全部可调参数。运行时由 <see cref="SwarmManager"/> 读取；
/// 演示中可由 OnGUI 滑条实时修改字段（无需重建场景）。
/// </summary>
[CreateAssetMenu(fileName = "SwarmChaseConfig", menuName = "UnityScience/SwarmChase Config")]
public class SwarmChaseConfig : ScriptableObject
{
    [Header("场地与容量")]
    [Tooltip("活动场地尺寸（米，居中于原点）。怪物与玩家被限制在此矩形内。")]
    public Vector2 arenaSize = new Vector2(60f, 40f);

    [Tooltip("怪物池上限（预分配）。对标 Brotato 同屏约 100，留余量到 300。")]
    [Min(1)]
    public int maxMonsters = 300;

    [Header("怪物体积（按类型，米）")]
    [Tooltip("直扑 Chaser 的碰撞半径（米）。")]
    [Min(0.01f)]
    public float chaserRadius = 0.45f;

    [Tooltip("冲锋 Charger 的碰撞半径（米）。")]
    [Min(0.01f)]
    public float chargerRadius = 0.70f;

    [Tooltip("绕圈 Orbiter 的碰撞半径（米）。")]
    [Min(0.01f)]
    public float orbiterRadius = 0.35f;

    [Tooltip("抖动 Jitter 的碰撞半径（米）。")]
    [Min(0.01f)]
    public float jitterRadius = 0.40f;

    /// <summary>返回指定类型的碰撞半径（米）。</summary>
    public float RadiusFor(MonsterArchetype type)
    {
        switch (type)
        {
            case MonsterArchetype.Charger: return chargerRadius;
            case MonsterArchetype.Orbiter: return orbiterRadius;
            case MonsterArchetype.Jitter:  return jitterRadius;
            default:                        return chaserRadius;   // Chaser
        }
    }

    /// <summary>四种类型中的最大半径（米），供网格 cell 与挤推查询估计"最大可能邻居"。</summary>
    public float MaxRadius => Mathf.Max(Mathf.Max(chaserRadius, chargerRadius), Mathf.Max(orbiterRadius, jitterRadius));

    [Header("分离力（boid flock push）")]
    [Tooltip("分离检测半径（米）：此半径内的同类怪物会互相推开，避免完全叠成一点。")]
    [Min(0.01f)]
    public float separationRadius = 1.2f;

    [Tooltip("分离力强度：越大怪群越松散、互相推搡越明显。")]
    [Min(0f)]
    public float separationStrength = 8f;

    [Header("转向")]
    [Tooltip("速度逼近期望速度的加速度（米/秒²）。越大越跟手（接近瞬时设速度，更像 Brotato）；越小越有惯性。")]
    [Min(0f)]
    public float steeringAccel = 50f;

    [Header("软体挤推（位置层重叠解算）")]
    [Tooltip("每帧重叠解算迭代次数：越多怪群越不容易互相穿插，开销略增。")]
    [Range(1, 4)]
    public int softPushIterations = 1;

    [Tooltip("玩家碰撞半径（米）：怪物不会穿过此圆，会贴着玩家堆叠。")]
    [Min(0.01f)]
    public float playerRadius = 0.5f;

    [Tooltip("玩家被怪群挤压时被推开的比例（0=玩家完全不被推，1=完全让位）。给一点能营造被围压迫感。")]
    [Range(0f, 1f)]
    public float playerPushBack = 0.3f;

    [Header("基础追击者 Chaser")]
    [Tooltip("直线追击速度（米/秒）。")]
    [Min(0f)]
    public float chaserSpeed = 5f;

    [Header("冲锋者 Charger")]
    [Tooltip("接近/恢复阶段的移动速度（米/秒）。")]
    [Min(0f)]
    public float chargerSpeed = 4.5f;

    [Tooltip("进入蓄力的触发距离（米）：靠近玩家到此距离且冷却完毕即开始蓄力。")]
    [Min(0f)]
    public float chargeTriggerRange = 7f;

    [Tooltip("蓄力时长（秒）：原地预兆，越长越好躲。")]
    [Min(0f)]
    public float windupTime = 0.4f;

    [Tooltip("猛冲时长（秒）。")]
    [Min(0f)]
    public float lungeTime = 0.4f;

    [Tooltip("猛冲速度（米/秒），明显高于普通速度。")]
    [Min(0f)]
    public float lungeSpeed = 14f;

    [Tooltip("猛冲后的恢复（冷却）时长（秒）。")]
    [Min(0f)]
    public float recoverTime = 1.0f;

    [Header("绕圈者 Orbiter")]
    [Tooltip("绕圈移动速度（米/秒）。")]
    [Min(0f)]
    public float orbiterSpeed = 5.5f;

    [Tooltip("绕圈保持的目标半径（米）：距玩家约此距离时开始切向绕行。")]
    [Min(0f)]
    public float orbitRange = 5f;

    [Tooltip("绕圈半径的容差带（米）：在 [orbitRange±band] 内做纯切向绕行，超出则接近/后退。")]
    [Min(0.01f)]
    public float orbitBand = 1.2f;

    [Header("抖动 / 斜插 Jitter")]
    [Tooltip("抖动逼近的前进速度（米/秒）。")]
    [Min(0f)]
    public float jitterSpeed = 5f;

    [Tooltip("左右摇摆频率（弧度/秒）。")]
    [Min(0f)]
    public float jitterFreq = 7f;

    [Tooltip("左右摇摆幅度（米/秒）：叠加在前进方向的垂直分量上。")]
    [Min(0f)]
    public float jitterAmplitude = 3f;
}
