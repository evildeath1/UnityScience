# Light2D Shadow System - Usage Manual

## Quick Start

### 1. Scene Setup

1. Create a `Light2DConfig` asset: `Assets > Create > UnityScience > Light2DConfig`
2. Add an空 GameObject, attach `Light2DManager` component
3. Assign the `Light2DConfig` asset to `config` field
4. Materials will auto-create from shader (or manually assign)

### 2. Inspector Configuration (Light2DConfig)

| Field | Default | Description |
|-------|---------|-------------|
| ambientColor | (0.1, 0.1, 0.15, 1) | 无光照区域的基底颜色 |
| maxLights | 32 | 最大光源数量 |
| maxOccluders | 256 | 最大遮挡物数量（不含 ECS 实体）|
| maxEdgesPerOccluder | 12 | 圆形近似最大边数 |
| shadowLength | 50 | 阴影投射最大距离 |
| downscale | Full | Light RT 降采样：Full / Half / Quarter |
| blurQuality | None | 软阴影模糊：None / Low(1 pass) / Medium(2 pass) |
| blurOffset | 1.5 | Kawase blur 偏移量 |

---

## Standalone Usage (No ECS)

最简单的使用方式，不依赖 EntityManager：

```csharp
public class MyLightController : MonoBehaviour
{
    public Light2DManager lightMgr;

    private int torchId;
    private int wallId;

    void Start()
    {
        // Add a point light
        // params: position, color, radius, intensity, falloff, softness
        torchId = lightMgr.AddLight(
            new Vector2(0f, 0f),    // position
            Color.yellow,            // color
            8f,                      // radius
            1.2f,                    // intensity
            2f,                      // falloff exponent (higher = sharper edge)
            0.05f                    // softness (0 = hard shadow, >0 = penumbra angle in radians)
        );

        // Add wall segments
        lightMgr.AddOccluderEdge(new Vector2(-5f, 2f), new Vector2(5f, 2f));
        lightMgr.AddOccluderEdge(new Vector2(5f, 2f), new Vector2(5f, -2f));

        // Add a rectangular occluder
        wallId = lightMgr.AddOccluderRect(
            new Vector2(3f, 0f),     // center
            new Vector2(1f, 2f)      // size (width, height)
        );
    }

    void Update()
    {
        // Move light dynamically
        lightMgr.SetLightPosition(torchId, transform.position);
    }

    void OnDestroy()
    {
        // Clean up
        lightMgr.RemoveLight(torchId);
        lightMgr.RemoveOccluder(wallId);
    }
}
```

---

## ECS Integration

与 EntityManager 实体系统集成，让 ECS 实体自动投射阴影：

```csharp
public class MyGameSetup : MonoBehaviour
{
    public GameManager gameManager;
    public Light2DManager lightMgr;

    void Start()
    {
        // Attach to entity system
        lightMgr.AttachToEntitySystem(gameManager.EntityManager);

        // Add a light
        lightMgr.AddLight(new Vector2(0f, 0f), Color.white, 15f, 1f, 2f, 0f);

        // Mark entities as shadow casters
        var em = gameManager.EntityManager;
        int entity = em.Spawn();
        em.Positions[entity] = new Vector2(5f, 0f);
        em.ColliderTypes[entity] = 1;                          // AABB
        em.ColliderSizes[entity] = new Vector2(1f, 1f);        // halfW, halfH
        em.ShadowCasterFlags[entity] = true;                   // enable shadow casting
        em.ShadowShapeTypes[entity] = ShadowShapeType.FromCollider; // use collider shape
        em.RebuildActiveIndices();

        // Can also add static walls alongside ECS entities
        lightMgr.AddOccluderEdge(new Vector2(-10f, 5f), new Vector2(10f, 5f));
    }
}
```

**Collider Type Mapping:**
| ColliderType | Shape | Shadow Result |
|---|---|---|
| 0 (Circle) | radius = ColliderSizes.x | 8-sided polygon |
| 1 (AABB) | halfW = ColliderSizes.x, halfH = ColliderSizes.y | 4-edge rectangle |

---

## GameManager Integration

如果使用 GameManager，在 Inspector 中将 `Light2DManager` 拖入 `light2DManager` 字段即可。GameManager 会在每帧自动调用 `UpdateAndRender()`。

如果**不使用** GameManager，需要自行调用：

```csharp
void LateUpdate()
{
    lightMgr.UpdateAndRender();
}
```

---

## Light API Reference

### AddLight
```csharp
int AddLight(Vector2 pos, Color color, float radius, float intensity, float falloff, float softness)
```
- `falloff`: 衰减指数。1 = 线性衰减，2 = 二次方（推荐），更高 = 中心更亮边缘更暗
- `softness`: 半影角度（弧度）。0 = 硬阴影，0.02~0.1 = 柔和阴影
- Returns: light ID, or -1 if full

### RemoveLight
```csharp
void RemoveLight(int lightId)
```

### SetLightPosition / SetLightColor
```csharp
void SetLightPosition(int lightId, Vector2 pos)
void SetLightColor(int lightId, Color color)
```

### SetLightEnabled
```csharp
void SetLightEnabled(int lightId, bool enabled)
```
临时禁用/启用光源，无需 Remove/Add。

---

## Occluder API Reference

### AddOccluderEdge
```csharp
int AddOccluderEdge(Vector2 start, Vector2 end)
```
添加单条线段遮挡物。Returns occluder ID。

**Edge winding matters:** right-perpendicular `(edgeDir.y, -edgeDir.x)` 为外法线方向。对于墙壁，确保从墙壁"内侧"看时，边的方向是逆时针的。

### AddOccluderRect
```csharp
int AddOccluderRect(Vector2 center, Vector2 size)
```
添加矩形遮挡物（自动生成 4 条 CCW 绕序边）。

### RemoveOccluder
```csharp
void RemoveOccluder(int occluderId)
```

---

## ECS API Reference

### AttachToEntitySystem / DetachFromEntitySystem
```csharp
void AttachToEntitySystem(EntityManager em)
void DetachFromEntitySystem()
```

Attach 后，Shadow2DAdapter 每帧自动读取 `ShadowCasterFlags == true` 的活跃实体，将碰撞体转换为遮挡边，与静态遮挡物合并。

### Entity Fields

| Field | Type | Description |
|---|---|---|
| `ShadowCasterFlags[id]` | `bool` | true = 该实体投射阴影 |
| `ShadowShapeTypes[id]` | `ShadowShapeType` | `FromCollider` = 使用碰撞体形状 |

---

## Performance Tuning

### Reducing CPU Load

| Approach | Config | Effect |
|---|---|---|
| 减少遮挡物 | maxOccluders | 直接降低 CPU 几何计算 |
| 降低圆形精度 | maxEdgesPerOccluder | 圆形近似用更少边数（默认8） |
| 缩短阴影距离 | shadowLength | 减少阴影几何延伸范围 |

### Reducing GPU Load

| Approach | Config | Effect |
|---|---|---|
| 降采样 RT | downscale = Half/Quarter | RT 分辨率减半/四分之一 |
| 关闭 blur | blurQuality = None | 省掉 1-2 个 blur pass |
| 减少光源 | maxLights | 每个光源 = 1 light pass + 1 shadow pass |

### WebGL / Mini-Game Tips

- 推荐 `downscale = Half`，在小屏设备上视觉差异不大
- `blurQuality = Low` (1 pass) 通常足够
- 光源数控制在 5 个以内效果最佳
- 遮挡物 100 个以内 CPU 无压力

---

## Visual Effect Guide

### Hard Shadow (硬阴影)
```csharp
lightMgr.AddLight(pos, color, radius, intensity, falloff, softness: 0f);
// blurQuality = None
```

### Soft Shadow (软阴影 - Penumbra)
```csharp
lightMgr.AddLight(pos, color, radius, intensity, falloff, softness: 0.05f);
// 半影通过几何扩展实现，无额外 GPU 开销
```

### Soft Shadow (软阴影 - Blur)
```csharp
// config.blurQuality = BlurQuality.Low;
// config.blurOffset = 1.5f;
lightMgr.AddLight(pos, color, radius, intensity, falloff, softness: 0f);
// 通过后处理 blur 实现，1-2 pass 额外开销
```

### Combined (推荐)
```csharp
// 半影 + 轻微 blur = 最佳视觉效果
// config.blurQuality = BlurQuality.Low;
lightMgr.AddLight(pos, color, radius, intensity, falloff, softness: 0.03f);
```

### Atmosphere (氛围光)
```csharp
// config.ambientColor = new Color(0.05f, 0.05f, 0.1f);  // 深蓝暗色
// 多个不同颜色/半径的光源营造层次感
lightMgr.AddLight(playerPos, new Color(1f, 0.9f, 0.7f), 12f, 1f, 2f, 0.05f);  // warm torch
lightMgr.AddLight(doorPos, new Color(0.5f, 0.5f, 1f), 6f, 0.5f, 3f, 0f);       // cool glow
```

---

## Troubleshooting

| Problem | Cause | Fix |
|---|---|---|
| No shadow visible | Occluder winding wrong | Ensure CCW winding for edges |
| Shadow on wrong side | Edge direction reversed | Swap start/end of the edge |
| Shadow too short | shadowLength too small | Increase `config.shadowLength` |
| Performance drop | Too many lights/occluders | Reduce counts, use downscale |
| Flickering shadows | Numerical precision | Increase edge length, avoid zero-length edges |
| No lighting effect | Light2DManager not called | Assign to GameManager or call UpdateAndRender() manually |
| Black screen | ambientColor too dark | Increase `config.ambientColor` brightness |

---

## Architecture Overview

```
Light2DManager (MonoBehaviour entry point)
  |
  +-- Light2DData          -- SoA arrays for lights + occluders
  +-- Shadow2DSystem        -- CPU shadow geometry generation (per-light)
  +-- Shadow2DAdapter       -- EntityManager -> OccluderEdge conversion
  +-- Light2DRenderer       -- RenderTexture pipeline
        |
        +-- Light RT (additive light + reverse-subtract shadow)
        +-- Optional Kawase blur
        +-- Multiply composite onto scene
```

**Per-frame flow:**
```
1. Shadow2DAdapter.Sync()        -- collect ECS edges + static edges
2. For each active light:
   a. Shadow2DSystem.GenerateForLight(lightIndex)  -- CPU geometry
   b. Draw light quad (Additive blend)
   c. Draw shadow mesh (ReverseSubtract blend)
3. Optional blur passes
4. Composite: lightRT * sceneColor (Multiply blend)
```
