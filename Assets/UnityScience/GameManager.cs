using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("配置")]
    public EntityConfig entityConfig;
    public CollisionConfig collisionConfig;
    public RenderConfig renderConfig;

    [Header("光影（可选）")]
    public Light2DManager light2DManager;

    [Header("世界设置")]
    public float worldWidth = 100f;
    public float worldHeight = 100f;

    // 系统
    private EntityManager entityManager;
    private MovementSystem movementSystem;
    private CollisionSystem collisionSystem;
    private SpriteInstanceManager spriteInstanceManager;

    private int frameCount;

    // 公开访问，供游戏逻辑层使用
    public EntityManager EntityManager => entityManager;
    public CollisionSystem CollisionSystem => collisionSystem;
    public Light2DManager Light2DManager => light2DManager;

    private void Awake()
    {
        entityManager = new EntityManager(entityConfig.maxEntityCount, entityConfig.maxCollisionEvents);
        movementSystem = new MovementSystem(entityManager);
        collisionSystem = new CollisionSystem(entityManager, collisionConfig, worldWidth, worldHeight, entityConfig.maxCollisionEvents);
        spriteInstanceManager = new SpriteInstanceManager(entityManager, renderConfig);
        frameCount = 0;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // 1. 运动更新
        movementSystem.Update(dt);

        // 2. 碰撞检测
        collisionSystem.Update(frameCount);

        // 3. 渲染
        spriteInstanceManager.Render();

        // 4. 光影渲染（可选）
        if (light2DManager != null)
            light2DManager.UpdateAndRender();

        frameCount++;
    }
}
