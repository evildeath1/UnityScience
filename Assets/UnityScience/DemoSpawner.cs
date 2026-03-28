using UnityEngine;

/// <summary>
/// 演示用生成器：启动时生成大量实体，验证渲染和碰撞系统
/// 挂载到与 GameManager 同一个 GameObject 上
/// </summary>
public class DemoSpawner : MonoBehaviour
{
    public GameManager gameManager;

    [Header("生成设置")]
    public int spawnCount = 10000;
    public float spawnAreaWidth = 80f;
    public float spawnAreaHeight = 80f;
    public float minSpeed = 1f;
    public float maxSpeed = 5f;
    public float colliderRadius = 0.3f;

    [Header("碰撞层")]
    [Tooltip("0=玩家, 1=敌人, 2=玩家子弹, 3=敌人子弹")]
    public byte defaultLayer = 1;

    private bool spawned;

    private void Start()
    {
        if (gameManager == null)
            gameManager = GetComponent<GameManager>();
    }

    private void Update()
    {
        if (spawned) return;
        if (gameManager == null || gameManager.EntityManager == null) return;

        spawned = true;
        var em = gameManager.EntityManager;

        for (int i = 0; i < spawnCount; i++)
        {
            int idx = em.Spawn();
            if (idx < 0) break;

            em.Positions[idx] = new Vector2(
                Random.Range(-spawnAreaWidth / 2f, spawnAreaWidth / 2f),
                Random.Range(-spawnAreaHeight / 2f, spawnAreaHeight / 2f)
            );

            float angle = Random.Range(0f, 360f);
            float speed = Random.Range(minSpeed, maxSpeed);
            em.Velocities[idx] = new Vector2(
                Mathf.Cos(angle * Mathf.Deg2Rad) * speed,
                Mathf.Sin(angle * Mathf.Deg2Rad) * speed
            );

            em.ColliderTypes[idx] = 0; // Circle
            em.ColliderSizes[idx] = new Vector2(colliderRadius, 0f);
            em.LayerMasks[idx] = defaultLayer;
            em.Scales[idx] = Vector2.one * 0.5f;
        }

        Debug.Log($"[DemoSpawner] Spawned {em.ActiveCount} entities");
    }

    private void LateUpdate()
    {
        if (!spawned) return;

        // 简单的碰撞事件统计
        var events = gameManager.CollisionSystem.GetEvents(out int count);
        if (count > 0 && Time.frameCount % 60 == 0)
        {
            Debug.Log($"[DemoSpawner] Frame {Time.frameCount}: {count} collision events");
        }
    }
}
