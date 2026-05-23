# Demos

多 Feature 装配演示层。**这是仓库中唯一允许同时引用多个 Feature 的代码位置**。

## 程序集

- Runtime: `UnityScience.Demos`（references: 所有 Feature.Runtime）
- Editor: `UnityScience.Demos.Editor`（references: `UnityScience.Demos` + 所有 Feature.Runtime）

## 文件清单

### Runtime

| 文件 | 用途 |
|---|---|
| `GameManager.cs` | EntityFramework 主装配宿主，可选挂接 Light2DManager |
| `DemoSpawner.cs` | 在 EntityFramework 中生成示例实体（脚本化） |
| `Light2DDemoController.cs` | Light2D 独立演示，可选通过 Adapter 接入 ECS 实体 |
| `EntityLight2DOccluderAdapter.cs` | 实现 `IOccluderProvider`：把 ECS 实体作为光遮挡源 |
| `EntitySDFFrameOverride.cs` | 实现 `ISpriteFrameOverride`：把 `SDFFrameData[]` 接入 SpriteInstanceManager 批渲染 |
| `SceneInfoPrinter.cs` | 调试辅助 |

### Editor

| 文件 | 用途 |
|---|---|
| `SceneBuilder.cs` | `Tools > UnityScience > Scene Builder` 一键生成各功能演示场景 |

### Configs

所有 `ScriptableObject` 实例与材质：

- `EntityConfig.asset` / `CollisionConfig.asset` / `RenderConfig.asset`
- `Light2DConfig.asset`
- `PlaceholderAtlas.asset` / `Quad.asset`
- `SpriteInstancing_Mat.mat`

**注意**：这些 `.asset` 是 Demo 装配产物，而非 Feature 源代码。各 Feature 不带任何 `.asset`，需要时由 Demos 装配代码引用或动态创建。

## 装配示例：让 Light2D 看见 ECS 实体

```csharp
// GameManager.Awake
entityManager = new EntityManager(entityConfig.maxEntityCount, entityConfig.maxCollisionEvents);
// ... 其他系统初始化 ...

// Light2DDemoController.Start
if (gameManager != null && gameManager.EntityManager != null)
{
    entityOccluderAdapter = new EntityLight2DOccluderAdapter(
        gameManager.EntityManager, lightManager.config.maxEdgesPerOccluder);
    lightManager.AttachOccluderProvider(entityOccluderAdapter);
}

// 设置特定实体为投射阴影
entityOccluderAdapter.SetShadowCaster(entityIdx, true, ShadowShapeType.FromCollider);
```

## 装配示例：让 SpriteInstanceManager 渲染 SDF 帧动画

```csharp
SDFFrameData[] registry = /* 你的 SDFFrameData 资产数组 */;
Material sdfMaterial   = /* 用 SDFFrameBlend.shader 的材质 */;

var sdfOverride = new EntitySDFFrameOverride(registry, loop: true);
spriteInstanceManager.SetFrameOverride(sdfOverride, sdfMaterial, threshold: 0.5f, softness: 0.02f);

// 每个实体
em.AnimEnabled[idx]  = true;
em.AnimDataIds[idx]  = (ushort)indexInRegistry;
em.AnimTimes[idx]   += Time.deltaTime;
```

## SceneBuilder 菜单

`Tools > UnityScience > Scene Builder` 提供多个一键生成入口：

1. **实体系统** — 单独的 EntityFramework 演示
2. **Light2D** — 单独的 Light2D 演示（仅静态遮挡）
3. **Light2D + 实体** — Light2D + EntityFramework，挂 OccluderAdapter
4. **SDF 帧动画** — 单独的 SDFFrameBlend 演示
5. **Spine GPU 动画** — 单独的 SpineGPUAnimation 演示
