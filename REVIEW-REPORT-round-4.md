# Code Review Report（第 4 轮 - 新循环第 1 轮）

- **日期**: 2026-03-28
- **Review 范围**: 全量审查计划文档所有代码（commits HEAD~3..HEAD + 历史代码）
- **Review 工具**: Codex CLI (OpenAI Codex v0.111.0, model: gpt-5.4)
- **当前轮次**: 第 4 轮

---

## 问题总览

| # | 严重程度 | 文件 | 位置 | 问题描述 | 状态 |
|---|---------|------|------|---------|------|
| 1 | P1 | `docs/.../plans/...collision.md` | CheckCellPairs Enter/Stay 判断 | 溢出帧保留旧 pairCache 导致连续溢出时 Enter/Stay 分类错误 | **已修复** |

---

## 详细问题列表

### 问题 1（P1）：连续溢出帧下 pairCache 逻辑导致 Enter 重复触发

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**位置**: `CollisionSystem.Update()` 末尾，第 981-991 行

**当前代码**:
```csharp
if (pairOverflowCount > 0)
{
    // 溢出时保留上一帧缓存不变，避免不完整快照导致下帧误发 Exit/Enter
    Debug.LogWarning(...);
}
else
{
    // 仅在非溢出帧更新碰撞对缓存
    System.Array.Copy(currentPairKeys, pairKeys, pairCapacity);
    System.Array.Copy(currentPairActive, pairActive, pairCapacity);
}
```

**问题分析**:

第 3 轮修复的目的是：溢出帧时不覆盖 `pairKeys/pairActive`，避免不完整快照在下一帧触发大量错误的 Exit 事件。这一目标已正确实现。

但该修复引入了一个新的问题：

1. 在溢出帧中，`CheckCellPairs()` 仍然执行，并通过 `FindInTable(pairKeys, pairActive, key)` 查询"旧缓存"来判断 Enter/Stay。
2. 如果溢出持续 2 帧及以上：
   - 在第一个溢出帧中发生的新碰撞：旧缓存中不存在 → 正确报告 `Enter`
   - 在第二个溢出帧（仍溢出）：旧缓存依然是溢出前的快照，第一帧新增的碰撞不在其中 → 再次报告 `Enter`，而应为 `Stay`
   - 溢出解除帧：旧缓存仍是过期快照 → 再次报告 `Enter`，而应为 `Stay`
3. 结果：在密集场景（碰撞对数超过 `pairCapacity`）中，持续碰撞的对象会周期性收到重复的 `Enter` 事件，而非预期的 `Stay` 事件。

**根因对比**:

| 修复版本 | 溢出帧 Exit 事件 | 溢出帧 Enter/Stay 分类 |
|---------|----------------|----------------------|
| 第 2 轮修复前（无条件 Array.Copy） | 大量误 Exit | 正确（旧缓存实时更新） |
| 第 3 轮修复（溢出时冻结缓存） | 正确（无误 Exit） | 连续溢出时重复 Enter |

**根本矛盾**：
- 正确的 Exit 检测需要 `pairKeys` 是完整的前一帧快照（不能有遗漏）
- 正确的 Enter/Stay 分类需要 `pairKeys` 持续跟踪已记录的碰撞对（包括溢出帧中成功记录的对）
- 当哈希表溢出时，两者无法同时满足

**推荐修复方案**:

方案 A（最小改动）：溢出时跳过 Enter/Stay 分类，将所有当前帧的碰撞对统一报告为 `Enter`，并接受在溢出帧 Enter/Stay 语义退化。需在注释中明确说明此行为：

```csharp
// 判断 Enter 或 Stay
// 注意：溢出帧中 pairKeys 可能是过期快照，Enter/Stay 分类不可靠
bool wasColliding = (pairOverflowCount == 0) && FindInTable(pairKeys, pairActive, key);
AddEvent(ea, eb, wasColliding ? (byte)1 : (byte)0);
```

方案 B（语义更正确）：将 `currentPairActive/currentPairKeys` 在溢出帧也写回 `pairKeys/pairActive`（仅写回成功插入的部分），同时保留 Exit 扫描仅在非溢出帧执行的逻辑。代价是溢出帧 Exit 事件依然不完整，但 Enter/Stay 分类恢复正确。

方案 C（完整修复）：当 `pairOverflowCount > 0` 时，对所有在 `currentPairActive` 中存在的 key，先将其合并写入 `pairKeys/pairActive`（upsert），非溢出槽位清空。这是最正确但开销最大的做法。

---

## 确认结果

| # | 判定 | 理由 |
|---|------|------|
| 1 | **确认** | 连续溢出帧时 pairCache 冻结导致 Enter/Stay 分类错误，采用方案 A 修复 |

---

## 修复记录

### 修复 #1: 溢出帧 Enter/Stay 分类退化
- **修改文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
- **修改内容**: 溢出帧中跳过 FindInTable 查询，统一报告 Enter
- **修改前**: `bool wasColliding = FindInTable(pairKeys, pairActive, key);`
- **修改后**: `bool wasColliding = (pairOverflowCount == 0) && FindInTable(pairKeys, pairActive, key);`
- **状态**: 已修复

---

## 总结

### 本轮发现

- **P1 问题 1 个**：溢出帧冻结 pairCache 策略与 CheckCellPairs 的 Enter/Stay 分类逻辑存在冲突。在密集场景（持续溢出 2+ 帧）下，正在持续碰撞的实体对会周期性重复收到 `Enter` 事件，而非 `Stay` 事件，违反了碰撞事件语义。

### 历史修复确认

以下所有先前修复经本轮审查均已正确实现，无回归：

| # | 已修复问题 | 确认状态 |
|---|----------|---------|
| 1 | 事件缓冲区改用 maxEvents 参数 | 正确 |
| 2 | Exit 事件改为 key 查找 | 正确 |
| 3 | gridCellSize 断言使用 maxColliderRadius（覆盖所有形状） | 正确 |
| 4 | TotalInserted 移入 if 分支 | 正确 |
| 5 | 测试代码 range 切片改为显式循环 | 正确 |
| 6 | FindOrInsertSlot/FindInTable 添加循环保护 | 正确 |
| 7 | Fragment shader 移除 UNITY_SETUP_INSTANCE_ID | 正确 |
| 8 | 设计文档 timeSliceRules 对齐 | 正确 |
| 9 | 移除 UNITY_TRANSFER_INSTANCE_ID | 正确 |
| 10 | 溢出帧保留旧 pairCache（不执行 Array.Copy）| 正确（但引入上述新问题）|
| 11 | maxColliderRadius Tooltip 扩展覆盖 AABB | 正确 |

### 代码其他部分状态

- EntityManager SoA 结构：正确
- UniformGrid 分配与查询逻辑：正确
- MovementSystem：正确
- SpriteInstanceManager FlushBatch：逻辑正确（已知零 GC 问题为可接受的设计权衡）
- SpriteInstancing.shader WebGL 2.0 兼容性：正确（UNITY_SETUP_INSTANCE_ID 仅在 vert 阶段，frag 无冗余调用）
- GameManager 系统组装顺序：正确
- 测试覆盖：21 个测试用例设计合理，时间分片、Enter/Stay/Exit 语义均有测试
