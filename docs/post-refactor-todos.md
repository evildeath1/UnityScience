# 重构后续待办

本次重构（`refactor/feature-modular` 分支）已完成代码与目录的功能化拆分，但有几项后续工作需要在合并主干前/后陆续推进。

## P0：必做（合并主干前完成）

### 1. Unity 端首次打开验证

重构在 Unity 关闭状态下完成，首次打开时需要确认：

- **重新导入触发**：Unity 会扫描 `Assets/` 全量重建 `Library/`，过程可能耗时数分钟。
- **新文件 .meta 生成**：以下 4 个文件由本次重构新增，无 .meta，Unity 会自动生成新 GUID（不会破坏任何引用，因为没人引用它们）：
  - `Features/Light2D/Runtime/Adapter/IOccluderProvider.cs`
  - `Features/EntityFramework/Runtime/Rendering/ISpriteFrameOverride.cs`
  - `Demos/Runtime/EntityLight2DOccluderAdapter.cs`
  - `Demos/Runtime/EntitySDFFrameOverride.cs`
- **Console 必须 0 compile error**。如有报错优先排查 namespace / asmdef references。
- **4 个 Demo 场景逐个打开检查**：
  - `EntitySystemDemo.unity`
  - `Light2DDemo.unity`
  - `SDFFrameDemo.unity`
  - `GPUSpine.unity`

  每个场景 Hierarchy 中应无 "Missing (Mono Script)" 黄色标记；Inspector 中所有 `[SerializeField]` 引用未丢。

- **Play 模式回归**：
  - `EntitySystemDemo`：5000+ 实体在屏幕中运动。
  - `Light2DDemo`：旋转的彩色光源 + 矩形阴影。
  - `SDFFrameDemo`：粒子帧 SDF 混合动画。
  - `GPUSpine`：Spine 骨骼动画播放。

### 2. MSBuild 编译验证

```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" \
  UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```

预期：`0 个错误`。

### 3. asmdef references 静态校验

```bash
for f in Assets/UnityScience/Features/*/Runtime/*.asmdef; do
  refs=$(python3 -c "import json; print(json.load(open('$f'))['references'])")
  [ "$refs" != "[]" ] && echo "FAIL: $f -> $refs"
done
```

预期：无输出。本次重构后已校验通过；后续若有人为 Runtime asmdef 加 references，该脚本会捕获。

### 4. SceneBuilder 路径回归

`Demos/Editor/SceneBuilder.cs` 中 `ConfigDir` 已更新为 `Assets/UnityScience/Demos/Configs`。打开 `Tools > UnityScience > Scene Builder` 菜单逐项跑一遍生成流程，确认 `.asset` 引用都落到新路径。

## P1：推荐（合并主干后近期推进）

### 5. 测试代码补全

当前每个 Feature 的 `Tests/` 目录下只有 asmdef 占位。建议优先写各 Feature 的最小冒烟测试：

| Feature | 推荐冒烟测试 |
|---|---|
| EntityFramework | `EntityManager.Spawn` 返回有效索引、`UniformGrid` 哈希正确、`MovementSystem` 单步位置更新 |
| Light2D | `Light2DData.AddLight/RemoveLight` 容量边界、`Shadow2DSystem` 单光源单边几何输出 |
| SpineGPUAnimation | `GPUAnimationData` 字段非空、`GPUSpineAnimator.GetBoneMatrix` 范围合法 |
| SDFFrameBlend | `SDFFrameData.GetFrameInterpolation` 循环/非循环边界 |
| SDFGenerator | 单像素源图生成的 SDF 中心值合理 |

每个 Feature 写 2-3 个冒烟测试足以验证 Tests asmdef 装配正确。后续按需扩展。

### 6. 顶层 README

仓库根目录当前无 `README.md`。建议增加一份，指向 `CLAUDE.md`、`docs/architecture.md`、`docs/adding-a-feature.md`，并附 6 个 Feature 的一句话介绍 + 各自 README 链接。这是给"第一次访问仓库的人"的导览。

### 7. CI 静态校验

把 P0.3 的 asmdef references 脚本加入 CI（GitHub Actions 或 pre-commit hook），防止后续 PR 误加跨 Feature reference。

示例 GitHub Actions step：

```yaml
- name: Verify Feature independence
  run: |
    for f in Assets/UnityScience/Features/*/Runtime/*.asmdef; do
      refs=$(python3 -c "import json; print(json.load(open('$f'))['references'])")
      if [ "$refs" != "[]" ]; then
        echo "::error::Runtime asmdef $f has references: $refs"
        exit 1
      fi
    done
```

## P2：可选（待时机推进）

### 8. 命名空间补全（plan 阶段 8）

当前所有 Runtime/Demos C# 文件仍使用全局命名空间（无 `namespace` 包裹）。理想终态：

- Runtime: `UnityScience.<Feature>`
- Editor: `UnityScience.<Feature>.Editor`
- Tests: `UnityScience.<Feature>.Tests`
- Demos: `UnityScience.Demos` / `UnityScience.Demos.Editor`

**风险**：Unity 反序列化场景中的 MonoBehaviour 引用依赖 `<AssemblyName>::<NamespaceClassName>`。GUID（来自 `.cs.meta`）不变是必要条件，但充分性需要实测。

**执行建议**：
1. 先选一个 Feature（如 `SDFFrameBlend`，使用面较窄）做 namespace 试点。
2. 加 namespace 后在 Unity 中打开使用该 Feature 的场景（`SDFFrameDemo.unity`），确认无 Missing Script。
3. 若成功再逐 Feature 推进；若失败则推迟方案。

历史遗留例外：`Features/SDFGenerator/Editor/SDFGenerator.cs` 与 `Features/ParticleToSpriteSheet/Editor/*.cs` 已带 `UnityScience.Editor.SDFGenerator` / `UnityScience.Editor.ParticleToSpriteSheet` namespace。命名空间补全时需要同步更新这两个 namespace 为 `UnityScience.SDFGenerator.Editor` / `UnityScience.ParticleToSpriteSheet.Editor`（与 asmdef 名一致），并修正内部 `using` 引用（`SpriteSheetPacker.cs` 中的 `using SDFGen = UnityScience.Editor.SDFGenerator.SDFGenerator;`）。

### 9. Configs 的 Resources 化（可选）

当前 `Demos/Configs/*.asset` 通过 Inspector 引用使用。若希望某 Feature 提供"开箱即用的默认配置"（如 Light2D 默认 `Light2DConfig.asset`），可在该 Feature 的 `Runtime/Resources/` 下放置默认资产，运行时用 `Resources.Load` 加载。当前未实施，按需。

### 10. Editor 占位 asmdef 补全

部分 Feature 的 `Editor/` 目录目前没有 asmdef（如 EntityFramework、Light2D、SDFFrameBlend）——因为暂无 Editor 工具代码。未来该 Feature 增加 Editor 扩展时按 `docs/adding-a-feature.md` 模板补 asmdef。

## 解耦改造历史记录

本次重构同步完成的三处运行时解耦（参见 `docs/architecture.md`）：

| 解耦点 | 改造内容 |
|---|---|
| `EntityManager` 移除 Light2D 字段 | 删除 `ShadowCasterFlags[]` / `ShadowShapeTypes[]`；改由 `Demos/Runtime/EntityLight2DOccluderAdapter` 自维护并行数组 |
| `Shadow2DAdapter` 接口化 | 删除该类；引入 `IOccluderProvider` 接口（Light2D 内），实现迁入 Demos 层 |
| `SpriteInstanceManager` SDF 解耦 | `SetSDFRenderConfig(SDFFrameData[])` 改为 `SetFrameOverride(ISpriteFrameOverride)`；EntityFramework 不再引用 SDF 类型 |
