# Code Review Report（第 5 轮）

- **日期**: 2026-03-28
- **Review 范围**: HEAD~1..HEAD（第 4 轮修复 commit `a52c6fb`）
- **Review 工具**: Codex CLI (OpenAI Codex v0.111.0, model: gpt-5.4)
- **当前轮次**: 第 5 轮（本循环第 2 轮）

---

## 问题总览

| # | 严重度 | 类型 | 文件/行 | 状态 |
|---|--------|------|---------|------|
| 1 | P1 | 逻辑错误（修复引入新问题） | `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md:1026-1027` | 待修复 |

---

## 问题详情

### [P1] 第 4 轮修复引入新回归：全局溢出标志导致大量 Stay 被误报为 Enter

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**行号**: 1026-1027

**问题代码**:
```csharp
// 判断 Enter 或 Stay
// 溢出帧中 pairKeys 是冻结的旧快照，Enter/Stay 分类不可靠，统一报告 Enter
bool wasColliding = (pairOverflowCount == 0) && FindInTable(pairKeys, pairActive, key);
AddEvent(ea, eb, wasColliding ? (byte)1 : (byte)0);
```

**问题描述**:

第 4 轮将 `wasColliding` 条件改为 `(pairOverflowCount == 0) && FindInTable(...)` 的意图是：溢出帧中 `pairKeys` 快照不可靠，因此统一发 Enter 而非错误的 Stay。

但 `pairOverflowCount` 是**同一帧内全局累计的溢出计数器**，一旦某个碰撞对触发了首次溢出（`pairOverflowCount++`），**之后在该帧内处理的所有碰撞对**都会命中 `pairOverflowCount > 0` 这一条件，从而被强制报告为 `Enter`——即使这些碰撞对在上一帧的 `pairKeys` 快照中确实存在（即正确的 Stay）。

**具体后果**:
- 溢出帧中，第一个被丢弃的碰撞对之后，所有长期持续的碰撞（Stay）都会被误报为 Enter。
- 这会导致下游逻辑（如伤害计算、触发器激活）在溢出帧中收到大量虚假的 Enter 事件，而不是少量被忽略的不可靠 Enter。
- 实际上，比原始 bug（重复 Enter）更严重：原来只有未记录在 `currentPairKeys` 的溢出对会有问题，现在是**整帧所有后续碰撞对都受影响**。

**根本原因**:

检查 `pairOverflowCount == 0` 的时机是碰撞处理循环内部，而非帧开始时。`pairOverflowCount` 在发生溢出时递增，导致同帧后续处理的无关碰撞对也受到影响。

**建议修复方向**:

有两种可选方案：

**方案 A（精确修复）**: 针对当前碰撞对，在 `FindOrInsertSlot` 调用**之前**先执行 `FindInTable(pairKeys, pairActive, key)` 查询，把查询结果缓存为 `bool wasCollidingPrev`。溢出不影响此前对该 key 的查询结果，因此分类仍然准确。

```csharp
// 在 FindOrInsertSlot 之前先查旧表
bool wasCollidingPrev = FindInTable(pairKeys, pairActive, key);
int slot = FindOrInsertSlot(currentPairKeys, currentPairActive, key);
if (slot < 0)
{
    pairOverflowCount++;
    continue;
}
currentPairActive[slot] = true;
currentPairKeys[slot] = key;

// 使用先前查询的结果，不依赖全局溢出计数
AddEvent(ea, eb, wasCollidingPrev ? (byte)1 : (byte)0);
```

**方案 B（保守修复）**: 在帧开始时记录 `bool isOverflowFrame`（帧结束后检查是否发生过溢出），溢出帧的全部 Enter/Stay 分类都在帧结束后修正或忽略——但这会推迟事件，复杂度较高。推荐方案 A。

---

## 已修复/已忽略问题（不再追踪）

以下问题来自前 4 轮，均已修复或确认可忽略，本轮不再追踪：

- R1-1 ~ R1-8：第 1 轮修复的 8 个问题
- R2-1 ~ R2-3：第 2 轮修复的 3 个问题
- R3-1 ~ R3-2：第 3 轮修复的 2 个问题
- R4-1：溢出帧 Exit 扫描跳过（已在 commit `a52c6fb` 正确修复）
- R4-2（原溢出 Enter/Stay 问题）：本轮第 4 轮的修复方式引入了新的回归，见上方 P1

---

## 确认结果

| # | 判定 | 理由 |
|---|------|------|
| 1 | **确认** | pairOverflowCount 是帧级计数器，会污染同帧后续碰撞对的 Enter/Stay 判断 |

## 修复记录

### 修复 #1: Enter/Stay 查询提前到溢出判断之前
- **修改内容**: 将 `FindInTable(pairKeys, pairActive, key)` 移到 `FindOrInsertSlot` 之前执行，使用缓存结果进行事件分类，不依赖全局溢出计数
- **状态**: 已修复

## 总结（第 5 轮）

- **总问题数**: 1
- **已修复**: 1
- **误报**: 0
- **可忽略**: 0
