using UnityEngine;

/// <summary>
/// SwarmChase 运行时入口（挂在场景中的空物体上）。持有配置与追击目标，
/// 初始化怪物池、生成混合类型怪群，每帧驱动 <see cref="SwarmManager"/> 并同步渲染、施加玩家被推位移。
///
/// 自包含：无需 Demos 装配层即可使用——挂本组件、指定 config 与 target（带 <see cref="WasdMover"/> 的主角）即可进 PlayMode。
/// </summary>
public class SwarmChaseHost : MonoBehaviour
{
    [Header("配置")]
    [Tooltip("SwarmChase 参数；留空则运行时创建一份默认实例。")]
    public SwarmChaseConfig config;

    [Header("追击目标（主角）")]
    [Tooltip("怪群追击的目标 Transform；留空则尝试用带 WasdMover 的物体，再不行用本物体。")]
    public Transform target;

    [Header("初始生成数量（各类型）")]
    [Min(0)] public int chaserCount = 80;
    [Min(0)] public int chargerCount = 25;
    [Min(0)] public int orbiterCount = 25;
    [Min(0)] public int jitterCount = 20;

    [Header("生成范围")]
    [Tooltip("生成时与主角保持的最小距离（米），避免一开始就贴脸。")]
    [Min(0f)] public float spawnClearRadius = 8f;

    [Header("外观")]
    [Tooltip("怪物精灵；留空则运行时生成白色圆点（按类型染色）。")]
    public Sprite monsterSprite;

    /// <summary>底层管理器（Start 后可用）。供演示控制器读取存活数、触发重生等。</summary>
    public SwarmManager Manager { get; private set; }

    private SwarmRenderer swarmRenderer;

    // 四类型显示色：红=直扑 / 橙=蓄力冲锋 / 青=绕圈 / 紫=抖动斜插
    private static readonly Color[] TypeColors =
    {
        new Color(0.95f, 0.30f, 0.30f),
        new Color(0.98f, 0.62f, 0.20f),
        new Color(0.30f, 0.85f, 0.90f),
        new Color(0.75f, 0.45f, 0.95f),
    };

    private void Start()
    {
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<SwarmChaseConfig>();
            Debug.LogWarning("[SwarmChaseHost] 未指定 SwarmChaseConfig，已创建默认配置。");
        }

        if (target == null)
        {
            var mover = FindAnyObjectByType<WasdMover>();
            target = mover != null ? mover.transform : transform;
            Debug.LogWarning("[SwarmChaseHost] 未指定 target，已回退到 " + target.name + "。");
        }

        Manager = new SwarmManager(config);
        SpawnInitial();
        swarmRenderer = new SwarmRenderer(config.maxMonsters, transform, monsterSprite, config.monsterRadius, TypeColors);
    }

    private void Update()
    {
        if (Manager == null || target == null) return;

        Manager.TargetPosition = target.position;
        Manager.Tick(Time.deltaTime);

        // 玩家被怪群挤压时的轻推（playerPushBack=0 则完全不动）
        if (config.playerPushBack > 0f)
        {
            Vector2 d = Manager.PlayerPushDelta;
            if (d.sqrMagnitude > 0f)
                target.position += new Vector3(d.x, d.y, 0f);
        }

        swarmRenderer.Sync(Manager);
    }

    /// <summary>清空并按各类型数量重新生成怪群（供演示"重生"按钮调用）。</summary>
    public void SpawnInitial()
    {
        if (Manager == null) return;
        Manager.Clear();
        SpawnType(MonsterArchetype.Chaser, chaserCount);
        SpawnType(MonsterArchetype.Charger, chargerCount);
        SpawnType(MonsterArchetype.Orbiter, orbiterCount);
        SpawnType(MonsterArchetype.Jitter, jitterCount);
    }

    private void SpawnType(MonsterArchetype type, int n)
    {
        Vector2 center = target != null ? (Vector2)target.position : Vector2.zero;
        float hx = config.arenaSize.x * 0.5f - config.monsterRadius;
        float hy = config.arenaSize.y * 0.5f - config.monsterRadius;
        float clearSq = spawnClearRadius * spawnClearRadius;

        for (int k = 0; k < n; k++)
        {
            Vector2 p = Vector2.zero;
            for (int tries = 0; tries < 16; tries++)
            {
                p = new Vector2(Random.Range(-hx, hx), Random.Range(-hy, hy));
                if ((p - center).sqrMagnitude >= clearSq) break;
            }
            if (Manager.Spawn(p, type) < 0) return; // 池满，停止
        }
    }
}
