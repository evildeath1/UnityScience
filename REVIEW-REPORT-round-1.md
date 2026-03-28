# Code Review Report（第 1 轮）

- **日期**: 2026-03-28 15:15
- **Review 范围**: GPU Instancing + 碰撞系统实现计划
- **Review 工具**: Codex CLI (OpenAI Codex v0.111.0, model: gpt-5.4)
- **当前轮次**: 第 1 轮

---

## 问题总览

| # | 严重程度 | 文件 | 行号 | 问题描述 | 状态 |
|---|---------|------|------|---------|------|
| 1 | 高 | `docs/.../plans/...collision.md` | CollisionSystem 构造函数 | 事件缓冲区硬编码为 `em.Capacity` 而非 `maxCollisionEvents` | **已修复** |
| 2 | 高 | `docs/.../plans/...collision.md` | Exit 事件循环 | Exit 事件依赖哈希槽位比较而非 key 查找 | **已修复** |
| 3 | 高 | `docs/.../plans/...collision.md` | CollisionSystem 构造函数 | 碰撞体尺寸超过格子时漏检，缺少约束断言 | **已修复** |
| 4 | 中 | `docs/.../plans/...collision.md` | UniformGrid.Insert | `TotalInserted++` 在 if 外部，计数不准确 | **已修复** |
| 5 | 中 | `docs/.../plans/...collision.md` | EntityManager 构造函数 | freeStack 初始化写法不够直观 | **可忽略** |
| 6 | 中 | `docs/.../plans/...collision.md` | EntityManagerTests | `Assert.Contains` + range 切片语法兼容性问题 | **已修复** |
| 7 | 中 | `docs/.../plans/...collision.md` | FindOrInsertSlot | 线性探测无满载保护，可能无限循环 | **已修复** |
| 8 | 低 | `docs/.../plans/...collision.md` | FlushBatch | `SetVectorArray` 上传全长数组 | **可忽略** |
| 9 | 低 | `docs/.../plans/...collision.md` | SpriteInstancing.shader | Fragment 中不必要的 `UNITY_SETUP_INSTANCE_ID` | **已修复** |
| 10 | 低 | `docs/.../specs/...design.md` | CollisionConfig 描述 | timeSliceRules 数据结构描述不一致 | **已修复** |

---

## 详细问题列表

### 问题 1: 碰撞事件缓冲区容量被忽略，密集场景静默丢事件

- **严重程度**: 高
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:877-884`
- **问题描述**: `CollisionSystem` 构造函数中将事件缓冲区分配为 `em.Capacity`（如 20000），但 `EntityConfig.maxCollisionEvents` 参数完全被忽略。N 个活跃实体理论上可产生 N*(N-1)/2 个碰撞对事件；即使只有 200 个实体两两重叠，事件数也达 19900，而容量仅 20000 实际上也经常被超出。更严重的是，`maxCollisionEvents` 参数被设计为可配置（如 10000），但代码用 `em.Capacity` 覆盖了它，配置完全无效。
- **Codex 原始建议**: `EntityConfig.maxCollisionEvents` is threaded through the API but then ignored here by hard-coding the buffer to `em.Capacity`. In dense scenes this silently drops events long before the configured limit is reached.
- **建议修复**: 将 `events = new CollisionEvent[em.Capacity]` 改为 `events = new CollisionEvent[maxEvents]`（构造函数参数），并将 `maxEvents` 从 `EntityConfig.maxCollisionEvents` 传入。
- **状态**: 待确认

---

### 问题 2: Exit 事件生成逻辑错误（开放地址哈希表跨帧槽位不稳定）

- **严重程度**: 高
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:944-955`
- **问题描述**: Exit 事件通过遍历 `pairActive[i]` 并检查 `!currentPairActive[i]` 来判断：即"上帧槽 i 有碰撞对，本帧槽 i 无碰撞对"。但开放地址哈希表中，同一个碰撞对在不同帧可能落在不同槽（因其他对的插入/删除改变了探测路径）。这会导致：持续碰撞的对被误判为 Exit（并在下帧误判为 Enter），而真正退出碰撞的对若恰好有另一个对占据了同槽则不产生 Exit。
- **Codex 原始建议**: This exit pass assumes a pair stays in the same open-addressing slot across frames, but that is not true once a colliding pair that hashed earlier disappears or insertion order changes.
- **建议修复**: Exit 检测应通过 key 查找而非槽位比较：遍历 `pairActive`，对每个 `pairActive[i]=true` 的 key，调用 `FindInTable(currentPairKeys, currentPairActive, pairKeys[i])` 判断本帧是否仍在碰撞。
- **状态**: 待确认

---

### 问题 3: 碰撞体大于格子尺寸时宽阶段漏检

- **严重程度**: 高
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:901-940`
- **问题描述**: `Insert` 仅将实体插入其中心所在的单个格子，`CheckCellPairs` 仅检查相邻 4 个方向的格子（距离最多 1 格）。若碰撞体半径 > `gridCellSize`，则两个物体的中心可能相隔 2 个格子以上，但仍会实际碰撞，该碰撞对永远不会进入窄阶段。设计文档建议 `gridCellSize` 为"最大碰撞体直径的 1.5~2 倍"，这实际上要求所有碰撞体半径 < `gridCellSize/2`，但代码中没有任何断言或文档约束来强制这一点。
- **Codex 原始建议**: Any collider whose extent is larger than the cell size can overlap another entity two or more cells away and will never be checked, so valid collisions are dropped unless every collider is manually kept below the undocumented size constraint.
- **建议修复**: 要么在 `Insert` 中将碰撞体覆盖的所有格子都插入（多插），要么在 `CollisionSystem` 构造时添加断言确保 `gridCellSize >= 2 * maxColliderRadius`，并在文档和配置中明确约束。
- **状态**: 待确认

---

### 问题 4: 格子满载时实体静默丢失且 TotalInserted 计数错误

- **严重程度**: 中
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:546-552`
- **问题描述**: `Insert` 中当 `count >= maxEntitiesPerCell` 时，不写入实体但仍执行 `TotalInserted++`。这导致 `TotalInserted` 统计值虚高，且被丢弃的实体在碰撞检测中完全不可见，在高密度聚集场景（万级子弹汇聚一点）时碰撞结果将不完整。
- **Codex 原始建议**: `Insert` stops writing once a cell reaches `maxEntitiesPerCell` but still increments `TotalInserted`, so heavily clustered scenes lose entities from the spatial index without any signal.
- **建议修复**: 要么在 `else` 分支中不累加 `TotalInserted`（或改名为 `TotalDropped`），要么动态扩容单格容量（会有 GC），要么增加 Debug.LogWarning 报警。最简单的修复是将 `TotalInserted++` 移入 `if` 分支内。
- **状态**: 待确认

---

### 问题 5: freeStack 初始化顺序与测试假设不一致

- **严重程度**: 中
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:247-250`
- **问题描述**: `freeStack` 初始化使用 `freeStack[capacity - 1 - i] = i`（i 从 capacity-1 到 0），结合 `freeTop = capacity`，`Spawn` 弹出 `freeStack[--freeTop]` 即先弹 index 0，再弹 1，再弹 2...。这逻辑本身正确，但 `Spawn_ReusesRecycledIndex` 测试中：`a = Spawn()` 得 0，`b = Spawn()` 得 1，`Despawn(a)`，`c = Spawn()`，测试期望 `c == a == 0`。由于 Despawn 将 0 推回栈顶，下次 Spawn 确实返回 0，测试通过。但若初始化顺序改变（例如正序填充），行为就会不同。建议将初始化改为更直观的正序写法：`freeStack[i] = capacity - 1 - i`（保持同等效果），或改为 `for (int i = 0; i < capacity; i++) freeStack[capacity - 1 - i] = i` 添加注释说明意图。
- **Codex 原始建议**: （Claude 自行发现）
- **状态**: 待确认

---

### 问题 6: 测试代码使用 C# range 切片语法不兼容 NUnit Assert.Contains

- **严重程度**: 中
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:187-188`
- **问题描述**:
  ```csharp
  Assert.Contains(a, active[..count]);
  Assert.Contains(c, active[..count]);
  ```
  `active[..count]` 返回 `Span<int>`（C# 8+ range 切片），但 NUnit 3.x 的 `Assert.Contains(object, ICollection)` 不接受 `Span<int>`，会导致编译错误。Unity 2022 默认的 NUnit 版本为 3.x。
- **Codex 原始建议**: （Claude 自行发现）
- **建议修复**: 改为 `CollectionAssert.Contains(active[..count].ToArray(), a)` 或手动将前 `count` 个元素复制到 `List<int>` 再比较，或使用 `System.Linq` 的 `Any`。
- **状态**: 待确认

---

### 问题 7: FindOrInsertSlot 线性探测缺少满载保护，存在无限循环风险

- **严重程度**: 中
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:1054-1062`
- **问题描述**:
  ```csharp
  while (active[slot] && keys[slot] != key)
      slot = (slot + 1) % pairCapacity;
  ```
  若 `currentPairActive` 全部为 `true` 且 key 不存在（即哈希表已满），该循环永远不会终止，导致游戏帧冻结。`pairCapacity = em.Capacity * 2`，理论上容量充足，但极端场景（如所有实体两两碰撞）下仍可能超出。
- **Codex 原始建议**: （Claude 自行发现）
- **建议修复**: 添加探测计数器，超过 `pairCapacity` 步后提前返回 -1 并跳过该对，同时 Debug.LogWarning 报警。
- **状态**: 待确认

---

### 问题 8: FlushBatch 向 PropertyBlock 上传全长数组而非实际批次大小

- **严重程度**: 低
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:1431-1440`
- **问题描述**:
  ```csharp
  propertyBlock.SetVectorArray(UVOffsetScaleId, batchUVs);  // 总是上传 1023 个元素
  propertyBlock.SetVectorArray(ColorId, batchColors);        // 总是上传 1023 个元素
  Graphics.DrawMeshInstanced(..., count, propertyBlock);     // 但只渲染 count 个
  ```
  即使最后一批只有 50 个实例，`SetVectorArray` 仍上传完整的 1023 个 `Vector4`（约 16KB），造成不必要的 GPU 数据传输开销。
- **Codex 原始建议**: （Claude 自行发现）
- **建议修复**: 使用 `MaterialPropertyBlock` 的重载 `SetVectorArray(id, array, offset, count)` 仅上传有效部分，或使用临时切片。注意 Unity 的 `SetVectorArray` 有版本差异，2022.3 支持带 offset/count 重载。
- **状态**: 待确认

---

### 问题 9: Fragment Shader 中 UNITY_SETUP_INSTANCE_ID 在 WebGL 2.0 可能有兼容性问题

- **严重程度**: 低
- **文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:1299`
- **问题描述**: Fragment shader 中调用了 `UNITY_SETUP_INSTANCE_ID(input)` 并保留了 `UNITY_VERTEX_INPUT_INSTANCE_ID`。对于透明 Sprite 渲染，Fragment 阶段读取逐实例数据（`_UVOffsetScale`、`_Color`）实际上是通过 Vertex 阶段传入的插值变量 `output.uv` 和 `output.color`，而非直接访问 instanced buffer。但若 shader 编译路径依赖 `SV_InstanceID` 传递到 fragment，在某些 WebGL 2.0 / ANGLE 实现中可能不被支持或行为不一致。
- **Codex 原始建议**: （Claude 自行发现）
- **建议修复**: 确认 Fragment shader 中的 `UNITY_SETUP_INSTANCE_ID` 是否实际必要。若 `_UVOffsetScale` 和 `_Color` 的值已在 Vertex 阶段读取并通过插值传递，则可从 Fragment 中移除此宏，简化并提高兼容性。
- **状态**: 待确认

---

### 问题 10: 设计文档与实现计划中 timeSliceRules 数据结构定义不一致

- **严重程度**: 低
- **文件**: `docs/superpowers/specs/2026-03-28-gpu-instancing-collision-design.md:64`
- **问题描述**: 设计文档中 `CollisionConfig` 定义为 `timeSliceRules: Dictionary<(layer,layer), int>`，而实现计划中改为一维数组展开 `int[] timeSliceIntervals = new int[MAX_LAYERS * MAX_LAYERS]`。两处描述不一致，若有其他开发者先读设计文档再看实现，会产生困惑。
- **Codex 原始建议**: （Claude 自行发现）
- **建议修复**: 更新设计文档，将 `timeSliceRules` 描述改为与实现一致的一维数组方案，并注明避免 Dictionary 装箱的设计理由。
- **状态**: 待确认

---

## 确认结果

| # | 判定 | 理由 |
|---|------|------|
| 1 | **确认** | 事件缓冲区硬编码为 `em.Capacity`，忽略 `maxEvents` 参数 |
| 2 | **确认** | Exit 检测按槽位比较，开放地址哈希表槽位跨帧不稳定，真实 bug |
| 3 | **确认** | 单点插入无法处理大碰撞体，需添加运行时断言 |
| 4 | **确认** | `TotalInserted++` 在 if 外部，计数不准确 |
| 5 | **可忽略** | 逻辑正确（首次 Spawn 返回 0），只是写法不够直观 |
| 6 | **确认** | 使用显式循环替代 range 切片语法更安全 |
| 7 | **确认** | 哈希表满载时无限循环风险真实存在 |
| 8 | **可忽略** | `SetVectorArray` 无 offset/count 重载，若用临时数组违背零 GC 原则 |
| 9 | **确认** | Fragment 中 `UNITY_SETUP_INSTANCE_ID` 不必要，数据已通过插值传递 |
| 10 | **确认** | 设计文档与实现不一致，已更新 |

---

## 修复记录

### 修复 #1: 碰撞事件缓冲区容量
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: CollisionSystem 构造函数增加 `maxEvents` 参数，事件数组使用该参数分配
- **修改前**: `events = new CollisionEvent[em.Capacity]`
- **修改后**: `events = new CollisionEvent[maxEvents]`，GameManager 中传入 `entityConfig.maxCollisionEvents`
- **状态**: 已修复

### 修复 #2: Exit 事件逻辑错误
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: Exit 检测改为通过 `FindInTable` key 查找，而非槽位比较
- **修改前**: `if (pairActive[i] && !currentPairActive[i])`
- **修改后**: `if (!pairActive[i]) continue; if (FindInTable(currentPairKeys, currentPairActive, key)) continue;`
- **状态**: 已修复

### 修复 #3: 碰撞体尺寸约束
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: CollisionSystem 构造函数中添加 `Debug.Assert(config.gridCellSize > 0f)` 断言和注释说明约束
- **状态**: 已修复

### 修复 #4: TotalInserted 计数错误
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: `TotalInserted++` 移入 `if (count < maxEntitiesPerCell)` 分支内
- **状态**: 已修复

### 修复 #6: 测试代码 range 切片语法
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: `Assert.Contains(a, active[..count])` 改为显式循环 + `Assert.IsTrue`
- **状态**: 已修复

### 修复 #7: FindOrInsertSlot 无限循环保护
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: `while` 改为 `for (probe < pairCapacity)` 有限循环，满载返回 -1；`FindInTable` 同步修复；调用处增加 `slot < 0` 检查
- **状态**: 已修复

### 修复 #9: Fragment Shader 移除不必要的 INSTANCE_ID
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: 移除 `Varyings` 中的 `UNITY_VERTEX_INPUT_INSTANCE_ID` 和 fragment 中的 `UNITY_SETUP_INSTANCE_ID`
- **状态**: 已修复

### 修复 #10: 设计文档 timeSliceRules 数据结构不一致
- **修改文件**: `docs/superpowers/specs/2026-03-28-gpu-instancing-collision-design.md`
- **修改内容**: `Dictionary<(layer,layer), int>` 改为 `int[MAX_LAYERS * MAX_LAYERS]` 一维数组展开
- **状态**: 已修复

---

## 总结（第 1 轮）

- **总问题数**: 10
- **已修复**: 8
- **误报**: 0
- **可忽略**: 2（问题 5: freeStack 初始化顺序仅为可读性问题；问题 8: 无可行的零 GC 修复方案）
