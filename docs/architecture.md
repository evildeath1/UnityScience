# UnityScience 架构

## 设计原则

**Feature 是仓库的一等公民。** 每个 Feature 是一个可独立从仓库取走、放进任意 Unity 项目即可工作的子模块。Feature 之间不允许有运行时依赖。当两个 Feature 需要协作时，由"装配层"（`Demos/`）通过接口适配器把它们粘合在一起。

## 三层架构

```
┌──────────────────────────────────────────────────────────┐
│  Demos （装配层）                                          │
│  唯一允许同时引用多个 Feature。                              │
│  Adapter 实现各 Feature 的对外接口，把 Feature A 的数据      │
│  喂给 Feature B。                                         │
└──────────────────────────────────────────────────────────┘
                          ↑ 实现 + 引用
┌──────────────────────────────────────────────────────────┐
│  Features （功能层，6 个相互独立的模块）                       │
│  每个 Feature.Runtime 的 asmdef references 为空。           │
│  Feature 内部定义自己对外的接口（如果需要外部数据），不直接依赖    │
│  任何其他 Feature。                                       │
└──────────────────────────────────────────────────────────┘
                          ↑ 仅由 Unity / URP / 标准库依赖
┌──────────────────────────────────────────────────────────┐
│  Engine + URP                                            │
└──────────────────────────────────────────────────────────┘
```

## Feature 矩阵

| Feature | 是否依赖其他 Feature | 对外接口 | 是否纯 Editor |
|---|---|---|---|
| EntityFramework | 否 | `ISpriteFrameOverride` | 否 |
| Light2D | 否 | `IOccluderProvider` | 否 |
| SpineGPUAnimation | 否（Editor 依赖 `spine-unity`） | — | 否 |
| SDFFrameBlend | 否 | — | 否 |
| SDFGenerator | 否 | — | 是 |
| ParticleToSpriteSheet | Editor 依赖 `SDFGenerator.Editor` | — | 是 |

## 接口解耦模式

当 Feature A 需要从 Feature B 取数据时：

1. **Feature A** 在自己的 Runtime 下定义接口（如 `IOccluderProvider`），表示"我需要这样形态的数据"。
2. **Feature B** 自身不 reference Feature A，也不实现该接口。
3. **Demos** 写一个 Adapter 同时引用 A 和 B，从 B 的数据结构里读，按 A 的接口写。
4. **Demos** 在装配时把 Adapter 注入 A。

具体到本仓库：

### Light2D ↔ EntityFramework

```
Light2D 定义:        IOccluderProvider   (Features/Light2D/Runtime/Adapter/)
Demos 实现:          EntityLight2DOccluderAdapter   (Demos/Runtime/)
                     ↑ 读 EntityManager 的 SoA 数组
                     ↑ 按 IOccluderProvider 接口输出 OccluderEdge[]
装配:                lightManager.AttachOccluderProvider(adapter);
```

`EntityManager` **不再** 内嵌 `ShadowCasterFlags[]` / `ShadowShapeTypes[]`（这些原本是 Light2D 特定字段）。新的设计：Adapter 自维护并行数组，通过 `SetShadowCaster(idx, ...)` API 控制。

### SpriteInstanceManager ↔ SDFFrameBlend

```
EntityFramework 定义:  ISpriteFrameOverride   (Features/EntityFramework/Runtime/Rendering/)
Demos 实现:           EntitySDFFrameOverride   (Demos/Runtime/)
                      ↑ 持有 SDFFrameData[] 注册表
                      ↑ 按 ISpriteFrameOverride 接口输出帧 UV + 插值
装配:                 spriteInstanceManager.SetFrameOverride(override, material, ...);
```

## 程序集依赖图

```
spine-unity ──┐
              ├─→ UnityScience.SpineGPUAnimation.Editor
              │     └─→ UnityScience.SpineGPUAnimation （Runtime）

UnityScience.SDFGenerator.Editor
              ↑
UnityScience.ParticleToSpriteSheet.Editor

UnityScience.EntityFramework （Runtime） ──┐
UnityScience.Light2D （Runtime）           │
UnityScience.SpineGPUAnimation （Runtime） ┼─→ UnityScience.Demos
UnityScience.SDFFrameBlend （Runtime）     ┘     ↑
                                                UnityScience.Demos.Editor
```

无任何 Runtime → Runtime 的横向依赖。

## 取走单个 Feature 的步骤

例：把 Light2D 单独搬到其他项目。

1. 把 `Assets/UnityScience/Features/Light2D/` 整个文件夹复制过去。
2. 该 Feature 的 `Runtime/`、`Editor/`、`Tests/` 各自带 asmdef，互不依赖外部 Feature。
3. 如果需要让 Light2D 看到目标项目里的某些动态遮挡，自己实现 `IOccluderProvider` 接口即可。
4. 完成。

## 校验 Feature 独立性

```bash
# Runtime asmdef references 必须为空
for f in Assets/UnityScience/Features/*/Runtime/*.asmdef; do
  refs=$(python3 -c "import json; print(json.load(open('$f'))['references'])")
  [ "$refs" != "[]" ] && echo "FAIL: $f -> $refs"
done

# 单 Feature 编译性测试（最严格）：临时把其他 Feature 移出 Assets/ 后，
# 目标 Feature 应仍能在 Unity 中通过编译。
```
