# Code Review Report（第 2 轮）

- **日期**: 2026-03-28 16:00
- **Review 范围**: 第1轮修复后的增量变更（commit 2a413ea）
- **Review 工具**: Codex CLI (gpt-5.4)
- **当前轮次**: 第 2 轮

## 问题总览

| # | 严重程度 | 文件 | 行号 | 问题描述 | 状态 |
|---|---------|------|------|---------|------|
| 1 | P1 | docs/.../plans/...collision.md | CollisionConfig + 断言 | gridCellSize 断言仅检查 > 0，未强制 >= 2x 最大碰撞体半径 | **已修复** |
| 2 | P1 | docs/.../plans/...collision.md | vert shader | Varyings 已无 instanceID 但仍调用 UNITY_TRANSFER_INSTANCE_ID | **已修复** |
| 3 | P2 | docs/.../plans/...collision.md | CheckCellPairs + Exit 扫描 | 哈希表溢出时 currentPairActive 不完整，误发 Exit 事件 | **已修复** |

## 详细问题列表

### 问题 1（P1）：gridCellSize 断言强度不足

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**行号**: 889–892

**现状**:
```csharp
Debug.Assert(config.gridCellSize > 0f,
    "[CollisionSystem] gridCellSize must be > 0. Set it to >= 2x the largest collider radius.");
```

**问题**: 断言仅检查 `> 0`，注释中描述的真正约束（`gridCellSize >= 2 * 最大碰撞体半径`）并未被代码执行层面强制。当碰撞体半径超过 `gridCellSize / 2` 时，实体只被插入一个格子、只检查相邻格子，仍然会漏检碰撞，且不会触发任何断言警告。

**建议修复**: 在 `CollisionConfig` 中增加 `maxColliderRadius` 字段，并加强断言：
```csharp
Debug.Assert(config.gridCellSize >= 2f * config.maxColliderRadius,
    $"[CollisionSystem] gridCellSize ({config.gridCellSize}) must be >= 2x maxColliderRadius ({config.maxColliderRadius}).");
```
或至少将断言消息改为实际会触发的条件，避免静默通过。

---

### 问题 2（P1）：UNITY_TRANSFER_INSTANCE_ID 遗留在 vert shader 中

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**行号**: 1326

**现状**:
```hlsl
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float4 color      : COLOR;
    // UNITY_VERTEX_INPUT_INSTANCE_ID 已被移除（第1轮修复）
};

Varyings vert(Attributes input)
{
    Varyings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);  // ← 问题所在
    ...
}
```

**问题**: 第1轮修复从 `Varyings` 中移除了 `UNITY_VERTEX_INPUT_INSTANCE_ID`，但 `vert` 中仍然调用 `UNITY_TRANSFER_INSTANCE_ID(input, output)`。该宏会向 `output` 写入 instance ID 字段；由于字段已不存在，开启 `#pragma multi_compile_instancing` 后 shader 将编译报错。

**建议修复**: 删除第 1326 行的 `UNITY_TRANSFER_INSTANCE_ID(input, output);`。
`UNITY_SETUP_INSTANCE_ID(input)` 和 `UNITY_ACCESS_INSTANCED_PROP` 仍需保留在 vert 中以访问 per-instance 属性，无需传递到 frag。

---

### 问题 3（P2）：哈希表溢出时 currentPairActive 缺失导致误发 Exit 事件

**文件**: `docs/superpowers/plans/2026-03-28-gpu-instancing-collision.md`
**行号**: 998–999

**现状**:
```csharp
int slot = FindOrInsertSlot(currentPairKeys, currentPairActive, key);
if (slot < 0) continue; // 哈希表已满，跳过
currentPairActive[slot] = true;
```

**问题**: 当哈希表满（slot < 0）时，当前帧仍在碰撞的配对不会被记录进 `currentPairActive`。在帧末 Exit 扫描阶段，代码遍历上一帧的 `pairActive`，若当前帧 `currentPairActive` 中找不到该配对，就会触发 Exit 事件。于是，在碰撞对数量超出 `pairCapacity` 的密集场景中，每帧都会反复误发 Exit+Enter 事件，导致游戏逻辑错误。

**建议修复**:
1. 当 `slot < 0` 时，应记录溢出警告（`Debug.LogWarning` 或计数器），不要静默跳过；
2. 若需严格正确性，溢出时应跳过新增 Enter 事件，但也跳过对应的 Exit 扫描（即不将上一帧的溢出对视为已结束）；
3. 根本修复是动态扩容 `pairCapacity` 或选用更合适的初始容量（如 `em.Capacity * em.Capacity / 4`）。

---

## 确认结果

| # | 判定 | 理由 |
|---|------|------|
| 1 | **确认** | 断言仅检查 > 0，未实际强制碰撞体尺寸约束 |
| 2 | **确认** | 第 1 轮修复遗漏，Varyings 无 instanceID 但 vert 仍 transfer |
| 3 | **确认** | 哈希表溢出导致 currentPairActive 不完整，误发 Exit |

## 修复记录

### 修复 #1: gridCellSize 断言改为检查 maxColliderRadius
- **修改**: CollisionConfig 增加 `maxColliderRadius` 字段，断言改为 `gridCellSize >= 2f * config.maxColliderRadius`
- **状态**: 已修复

### 修复 #2: 移除 UNITY_TRANSFER_INSTANCE_ID
- **修改**: 从 vert 函数中移除 `UNITY_TRANSFER_INSTANCE_ID(input, output)`
- **状态**: 已修复

### 修复 #3: 哈希表溢出保护
- **修改**: 添加 `pairOverflowCount` 计数器，溢出时跳过 Exit 扫描避免误发事件，并输出 LogWarning
- **状态**: 已修复

## 总结

第2轮 Codex Review 共发现 **3 个问题**：
- **P1 × 2**：一个是断言强度不足导致大碰撞体漏检隐患未实际消除（第1轮修复的直接副作用），另一个是 shader 宏不一致会导致编译失败（第1轮移除 fragment 中 instance-ID 宏时遗漏了 vert 中的 transfer 调用）；
- **P2 × 1**：哈希表溢出时静默跳过会导致 Exit 事件误发，在密集碰撞场景下影响逻辑正确性。

第1轮已修复的 8 个问题均未出现回退，本轮问题均为第1轮修复后新暴露或遗漏的细节。
