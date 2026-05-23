# Light2D

2D 点光源 + 软阴影系统。基于 CPU 阴影几何生成 + 单 RT 累积合成，**全程无 Compute Shader / MRT，WebGL 兼容**。可完全独立于 ECS 使用。

## 程序集

- Runtime: `UnityScience.Light2D`（references: 空）
- Tests: `UnityScience.Light2D.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `Light2DManager` | `Runtime/Systems/` | MonoBehaviour 入口，提供光源/遮挡/Provider API |
| `Light2DData` | `Runtime/Core/` | SoA 光源 + 静态遮挡边数据 |
| `OccluderEdge` | `Runtime/Core/` | 遮挡边结构（Start, End） |
| `Shadow2DSystem` | `Runtime/Systems/` | 按光源生成阴影梯形几何 + 可选半影 |
| `Light2DRenderer` | `Runtime/Systems/` | 光照 RT 累积 + Kawase 模糊 + 合成 |
| `Light2DConfig` | `Runtime/Configs/` | 容量/外观/性能配置 ScriptableObject |
| `ShadowShapeType`, `LightRTDownscale`, `BlurQuality` | `Runtime/Configs/` | 配置枚举 |
| `IOccluderProvider` | `Runtime/Adapter/` | 外部遮挡数据源接口 |

## 快速上手

### 1. 配置

`Assets > Create > UnityScience > Light2DConfig` 创建配置资产。

| 字段 | 默认 | 说明 |
|---|---|---|
| `ambientColor` | (0.1, 0.1, 0.15, 1) | 无光照区域基底色 |
| `maxLights` | 32 | 最大光源数 |
| `maxOccluders` | 256 | 最大静态遮挡物数（不含 provider） |
| `maxEdgesPerOccluder` | 12 | 圆形近似最大边数 |
| `shadowLength` | 50 | 阴影投射最大距离 |
| `downscale` | Full | Light RT 降采样：Full / Half / Quarter |
| `blurQuality` | None | 软阴影模糊：None / Low(1 pass) / Medium(2 pass) |
| `blurOffset` | 1.5 | Kawase blur 偏移量 |

### 2. 场景搭建

1. 添加 GameObject，挂 `Light2DManager`。
2. 将 `Light2DConfig` 资产赋给 `config` 字段。
3. 四个材质留空——`Light2DManager.Awake` 会按 Shader 名自动创建。

### 3. 添加光源与遮挡物

```csharp
var mgr = GetComponent<Light2DManager>();

int lightId = mgr.AddLight(
    pos:        new Vector2(0, 0),
    color:      Color.yellow,
    radius:     20f,
    intensity:  1.5f,
    falloff:    2f,        // 光照衰减指数
    softness:   0.3f);     // 半影角度（rad）

// 静态遮挡
int wallId = mgr.AddOccluderRect(new Vector2(5, 0), new Vector2(2, 4));
int edgeId = mgr.AddOccluderEdge(new Vector2(0, 0), new Vector2(10, 0));

// 删除
mgr.RemoveLight(lightId);
mgr.RemoveOccluder(wallId);

// 调整光源
mgr.SetLightPosition(lightId, newPos);
mgr.SetLightColor(lightId, Color.red);
mgr.SetLightEnabled(lightId, false);
```

### 4. 每帧调用

```csharp
mgr.UpdateAndRender();   // 在 Update 中调用
// OnRenderObject 中自动完成 Composite
```

## 接入外部遮挡数据源

通过 `IOccluderProvider` 接口接入任何动态遮挡数据（ECS 实体、瓦片地图、自定义系统）：

```csharp
public class MyOccluderSource : IOccluderProvider
{
    public int MaxEdges => 256;  // 单帧最多输出多少边

    public int CollectEdges(OccluderEdge[] buffer, int writeOffset)
    {
        int written = 0;
        // 把动态遮挡边写入 buffer[writeOffset..]
        return written;
    }
}

mgr.AttachOccluderProvider(new MyOccluderSource());
// 解除
mgr.DetachOccluderProvider(source);
```

本仓库提供了一个 ECS 实体的实现示例：`Demos/Runtime/EntityLight2DOccluderAdapter.cs`。Light2D 自身不感知数据来源，从而与 EntityFramework 完全解耦。

## 渲染管线

```
UpdateAndRender():
  1. 合并 data.StaticEdges + 所有 provider.CollectEdges → mergedEdges
  2. shadowSystem.SetMergedEdges(mergedEdges, count)
  3. Light2DRenderer.RenderLights(camera):
     - 清空 lightRT 为 ambientColor
     - 逐光源：DrawMesh light quad（加法）+ shadowSystem.GenerateForLight(li) → DrawMesh shadow（反减）
     - 可选 Kawase blur
  4. OnRenderObject → Composite()：lightRT 全屏 multiply 到 backbuffer
```

## Shader 列表

| Shader 名 | 路径 | 用途 |
|---|---|---|
| `UnityScience/Light2D` | `Runtime/Shaders/Light2D.shader` | 光照四边形（加法） |
| `UnityScience/Light2DShadow` | `Runtime/Shaders/Light2DShadow.shader` | 阴影网格（反减） |
| `UnityScience/Light2DComposite` | `Runtime/Shaders/Light2DComposite.shader` | 最终乘法合成 |
| `UnityScience/Light2DBlur` | `Runtime/Shaders/Light2DBlur.shader` | Kawase 模糊 |
| `Runtime/Shaders/Light2DInput.hlsl` | — | 共享衰减函数 |

## 设计要点

- **每光源独立 shadow mesh**：`Shadow2DSystem.GenerateForLight(li)` 重置缓冲并只为该光源生成阴影，避免全光源批量阴影中跨光交叉。
- **背面剔除**：边的右垂直方向（CCW 绕序）为外法线，朝向光源即可见的"前面"被跳过。
- **半影三角形**（可选）：当 `light.softness > 0` 时，按指定弧度向两侧延伸半影三角形，alpha 渐变实现羽化阴影。
- **零运行时分配**：所有 vertex/index 缓冲区在构造时预分配；合并边的缓冲区在 Provider 附加时按 `MaxEdges` 之和扩容。

## 测试

`Tests/UnityScience.Light2D.Tests.asmdef` 已就位，测试代码待补。
