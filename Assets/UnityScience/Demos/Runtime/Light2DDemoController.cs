using UnityEngine;

/// <summary>
/// Light2D 独立演示控制器
/// 不依赖 GameManager 和实体系统，自行驱动 Light2DManager
/// </summary>
public class Light2DDemoController : MonoBehaviour
{
    [Header("必需")]
    public Light2DManager lightManager;

    [Header("可选：关联实体系统")]
    public GameManager gameManager;

    [Header("光源设置")]
    public int lightCount = 3;
    public float lightRadius = 25f;
    public float lightIntensity = 1.5f;
    public float lightOrbitRadius = 15f;
    public float lightOrbitSpeed = 20f;

    [Header("遮挡物设置")]
    public int occluderRectCount = 8;
    public float occluderSpawnRange = 30f;

    private int[] lightIds;
    private float[] lightAngles;
    private bool initialized;
    private EntityLight2DOccluderAdapter entityOccluderAdapter;

    private void Start()
    {
        if (lightManager == null) return;

        // 可选：关联实体系统（通过装配适配器把实体作为遮挡数据源接入 Light2D）
        if (gameManager != null && gameManager.EntityManager != null)
        {
            entityOccluderAdapter = new EntityLight2DOccluderAdapter(
                gameManager.EntityManager, lightManager.config.maxEdgesPerOccluder);
            lightManager.AttachOccluderProvider(entityOccluderAdapter);
        }

        // 添加光源（围绕原点均匀分布）
        Color[] palette = { Color.red, Color.cyan, Color.yellow, Color.green, Color.magenta };
        lightIds = new int[lightCount];
        lightAngles = new float[lightCount];

        for (int i = 0; i < lightCount; i++)
        {
            float angle = i * (360f / lightCount);
            lightAngles[i] = angle;
            Vector2 pos = AngleToPos(angle, lightOrbitRadius);
            Color c = palette[i % palette.Length];
            lightIds[i] = lightManager.AddLight(pos, c, lightRadius, lightIntensity, 2f, 0.5f);
        }

        // 添加静态矩形遮挡物
        for (int i = 0; i < occluderRectCount; i++)
        {
            Vector2 center = new Vector2(
                Random.Range(-occluderSpawnRange, occluderSpawnRange),
                Random.Range(-occluderSpawnRange, occluderSpawnRange));
            Vector2 size = new Vector2(Random.Range(1f, 4f), Random.Range(1f, 4f));
            lightManager.AddOccluderRect(center, size);
        }

        initialized = true;
    }

    private void Update()
    {
        if (!initialized || lightManager == null) return;

        // 光源绕原点旋转
        for (int i = 0; i < lightIds.Length; i++)
        {
            lightAngles[i] += lightOrbitSpeed * Time.deltaTime;
            Vector2 pos = AngleToPos(lightAngles[i], lightOrbitRadius);
            lightManager.SetLightPosition(lightIds[i], pos);
        }

        // 仅在 standalone 模式下自己驱动 Light2DManager；
        // 若已关联 GameManager，则由 GameManager.Update 统一驱动，避免同帧双重渲染（光照翻倍）。
        if (gameManager == null)
            lightManager.UpdateAndRender();
    }

    private void OnDestroy()
    {
        // 解除 adapter 对 EntityManager 事件的订阅，防止 controller 销毁后悬挂引用
        if (entityOccluderAdapter != null)
        {
            if (lightManager != null)
                lightManager.DetachOccluderProvider(entityOccluderAdapter);
            entityOccluderAdapter.Dispose();
            entityOccluderAdapter = null;
        }
    }

    private static Vector2 AngleToPos(float angleDeg, float radius)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius);
    }
}
