# Code Review Report（第 3 轮）

- **日期**: 2026-03-28
- **Review 范围**: 第2轮修复后的增量变更（commit 1b3256e）
- **Review 工具**: Codex CLI (gpt-5.4)
- **当前轮次**: 第 3 轮（最后一轮）

## 问题总览

| # | 严重程度 | 文件 | 行号 | 问题描述 | 状态 |
|---|---------|------|------|---------|------|
| 1 | P1 | docs/.../plans/...collision.md | Array.Copy 位置 | 溢出帧仍覆盖 pairCache，导致下一帧产生错误 Enter/Exit | **已修复** |
| 2 | P1 | docs/.../plans/...collision.md | maxColliderRadius 语义 | maxColliderRadius 断言只覆盖圆形，AABB 半宽/半高未受约束 | **已修复** |

## 详细问题列表

### 问题 1（P1）：溢出帧覆盖 pairCache 导致跨帧状态错误

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**行号**: 986–988

**现状**:
```csharp
if (pairOverflowCount == 0)
{
    // Exit 扫描
    ...
}
// 无论是否溢出，始终覆盖 pairCache：
System.Array.Copy(currentPairKeys, pairKeys, pairCapacity);
System.Array.Copy(currentPairActive, pairActive, pairCapacity);
```

**问题**:
第2轮修复通过 `pairOverflowCount == 0` 条件跳过了溢出帧的 Exit 扫描，避免了误发 Exit 事件。但帧末的 `Array.Copy` 仍然无条件地将不完整的 `currentPairKeys/currentPairActive` 写回 `pairKeys/pairActive`。

后果：
1. 溢出帧结束后，`pairKeys/pairActive` 成为不完整快照（缺少 `pairOverflowCount` 个配对）。
2. 下一帧若不溢出，Exit 扫描会将这些"消失"的配对误判为碰撞结束，发出错误的 Exit 事件。
3. 同时，下一帧对这些配对发出 Enter 事件（它们在上一帧快照中不存在），而实际上碰撞从未中断。

这意味着第2轮修复仅推迟了一帧，并没有真正解决密集场景下碰撞状态错误的问题。

**建议修复**:
溢出时保留上一帧的完整缓存，不执行 `Array.Copy`：
```csharp
if (pairOverflowCount > 0)
{
    Debug.LogWarning(...);
    // 保留 pairKeys/pairActive 不变，等待非溢出帧再更新
}
else
{
    // Exit 扫描
    ...
    System.Array.Copy(currentPairKeys, pairKeys, pairCapacity);
    System.Array.Copy(currentPairActive, pairActive, pairCapacity);
}
```
根本修复：动态扩容 `pairCapacity`，初始值建议设为 `em.Capacity * (em.Capacity - 1) / 2` 的合理上界（如 `em.Capacity * 4`）。

---

### 问题 2（P1）：maxColliderRadius 断言未覆盖 AABB 碰撞体

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**行号**: 895–897

**现状**:
```csharp
Debug.Assert(config.gridCellSize >= 2f * config.maxColliderRadius,
    $"[CollisionSystem] gridCellSize ({config.gridCellSize}) must be >= 2x maxColliderRadius ({config.maxColliderRadius}).");
```

**问题**:
第2轮修复将断言从 `gridCellSize > 0` 改为 `gridCellSize >= 2 * maxColliderRadius`，正确约束了圆形碰撞体的使用范围。但系统同时支持 AABB 碰撞体（`ColliderTypes[i] == 1`），AABB 的宽阶段覆盖范围取决于 `ColliderSizes[i]`（半宽/半高），而非 `maxColliderRadius`。

当 AABB 的半宽或半高超过 `gridCellSize / 2` 时：
- 实体只被插入当前所在的单个格子；
- 宽阶段只检查相邻格子（3×3 范围）；
- AABB 可能横跨多个格子而不被检测，漏检与其他格子中实体的碰撞。

这个漏洞与第1轮修复前的圆形漏检问题完全对称，只是换成了 AABB 形状。

**建议修复**:
在 `CollisionConfig` 中增加 `maxAABBHalfExtent` 字段，或复用 `maxColliderRadius` 作为所有形状的最大碰撞体覆盖半径：
```csharp
// 方案A：增加专用字段
Debug.Assert(config.gridCellSize >= 2f * config.maxColliderRadius,
    "Circle radius constraint violated.");
Debug.Assert(config.gridCellSize >= 2f * config.maxAABBHalfExtent,
    $"AABB half-extent constraint violated: gridCellSize ({config.gridCellSize}) < 2 * maxAABBHalfExtent ({config.maxAABBHalfExtent}).");

// 方案B：将 maxColliderRadius 语义扩展为"任意形状的最大覆盖半径"
// （圆=半径，AABB=max(halfW, halfH)），并在注释中明确说明
```

---

## 确认结果

| # | 判定 | 理由 |
|---|------|------|
| 1 | **确认** | Array.Copy 无条件执行，溢出帧的不完整快照会在下帧引发错误的 Enter/Exit |
| 2 | **确认** | NarrowPhase 支持 AABB（ColliderTypes==1），但断言只约束 maxColliderRadius，AABB 半宽/半高不受限 |

---

## 修复记录

### 修复 #1: 溢出帧不覆盖 pairCache
- **修改**: 将 Array.Copy 移入 `pairOverflowCount == 0` 的 else 分支内，溢出时保留上一帧完整缓存
- **状态**: 已修复

### 修复 #2: maxColliderRadius 语义扩展覆盖 AABB
- **修改**: 将 Tooltip 说明改为"所有碰撞体的最大覆盖半径（圆形=半径，AABB=max(halfW,halfH)）"，使断言同时约束圆形和 AABB
- **状态**: 已修复

---

## 总结

第3轮 Codex Review 共发现 **2 个新问题**，均为 **P1**：

1. **溢出帧 pairCache 覆盖问题**：第2轮对溢出的修复仅跳过了 Exit 扫描，但 `Array.Copy` 仍将不完整快照写回缓存，导致下一帧产生错误的 Exit+Enter 事件对，本质上将问题推迟了一帧而非真正修复。

2. **AABB 碰撞体宽阶段漏检**：第2轮将断言从 `> 0` 改为 `>= 2 * maxColliderRadius` 正确约束了圆形，但 `CollisionSystem.NarrowPhase` 同时支持 AABB，其宽阶段覆盖半径由 `ColliderSizes`（半宽/半高）决定，未受任何断言约束，存在与第1轮原始问题对称的漏检风险。

三轮 Review 问题汇总：
- 第1轮：8 个问题（P1×3, P2×3, P3×2），全部修复
- 第2轮：3 个问题（P1×2, P2×1），全部修复
- 第3轮：2 个问题（P1×2），建议在实现阶段修正
