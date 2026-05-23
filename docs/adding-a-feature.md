# 新增 Feature 操作模板

## 0. 命名

选定 Feature 名称（PascalCase）。例如：`PhysicsRagdoll`、`AudioSpatializer`。

## 1. 建目录骨架

```
Features/<Name>/
├── Runtime/
│   ├── Configs/    Core/    Systems/    Shaders/   # 按需要细分
│   └── （后续 step 添加 asmdef）
├── Editor/        # 可选
├── Tests/
└── README.md
```

## 2. 写 Runtime asmdef

`Features/<Name>/Runtime/UnityScience.<Name>.asmdef`：

```json
{
    "name": "UnityScience.<Name>",
    "rootNamespace": "",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

**`references` 字段必须保持为空**——这是 Feature 独立性的硬规则。

## 3. 写 Editor asmdef（如有 Editor 代码）

`Features/<Name>/Editor/UnityScience.<Name>.Editor.asmdef`：

```json
{
    "name": "UnityScience.<Name>.Editor",
    "rootNamespace": "",
    "references": ["UnityScience.<Name>"],
    "includePlatforms": ["Editor"],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

## 4. 写 Tests asmdef

`Features/<Name>/Tests/UnityScience.<Name>.Tests.asmdef`：

```json
{
    "name": "UnityScience.<Name>.Tests",
    "rootNamespace": "",
    "references": [
        "UnityScience.<Name>",
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner"
    ],
    "includePlatforms": ["Editor"],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": ["nunit.framework.dll"],
    "autoReferenced": false,
    "defineConstraints": ["UNITY_INCLUDE_TESTS"],
    "versionDefines": [],
    "noEngineReferences": false
}
```

## 5. 写 Runtime C# 代码

- 中文注释。
- 不引用任何其他 Feature 的类型。
- 若需要 ScriptableObject 配置：放在 `Runtime/Configs/<Name>Config.cs`，类带 `[CreateAssetMenu(menuName = "UnityScience/<Name>Config")]`。
- 实际 `.asset` 实例由 Demos 装配代码创建（或放在 `Demos/Configs/`），Feature 自身不带 .asset。

## 6. 若需要与其他 Feature 协作 → 定义接口

在本 Feature 的 `Runtime/Adapter/`（或合适位置）下定义接口：

```csharp
// Features/<Name>/Runtime/Adapter/IXxxProvider.cs
public interface IXxxProvider
{
    // 你需要的外部数据形态
    int Foo(SomeBuffer buffer);
}
```

然后在 **Demos** 层写适配器：

```csharp
// Demos/Runtime/<Name>OtherFeatureAdapter.cs
public class <Name>OtherFeatureAdapter : IXxxProvider
{
    private readonly OtherFeatureType src;
    public <Name>OtherFeatureAdapter(OtherFeatureType src) { this.src = src; }
    public int Foo(SomeBuffer buffer) { /* 读 src，按 IXxxProvider 接口输出 */ }
}
```

Demos.asmdef 已 reference 全部 Feature，可以同时访问双方类型。

## 7. 写 README

`Features/<Name>/README.md` 至少包含：
- 一句话定位
- 程序集（含 references）
- 核心类型表
- 快速上手代码
- 与其他 Feature 协作方式（如有）
- 设计要点

## 8. 更新顶层 CLAUDE.md

- 在 "各 Feature 概览" 表中新增一行。
- 若提供了对外接口：在 "跨 Feature 协作接口清单" 表中新增。

## 9. 写至少一个冒烟测试

`Features/<Name>/Tests/SmokeTest.cs`：

```csharp
using NUnit.Framework;

public class <Name>SmokeTest
{
    [Test]
    public void <Name>_Initialize_Succeeds()
    {
        var instance = new <Name>SomeType();
        Assert.IsNotNull(instance);
    }
}
```

## 10. 验证

```bash
# 编译验证
MSBuild UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"

# Runtime asmdef references 校验
for f in Assets/UnityScience/Features/*/Runtime/*.asmdef; do
  python3 -c "import json; refs = json.load(open('$f'))['references']; assert refs == [], f'$f -> {refs}'"
done

# 单 Feature 编译性测试（可选）：把其他 Feature 临时移出，确认本 Feature 仍能独立编译。
```

## 反例：什么不该做

❌ 在 `Runtime` asmdef 的 references 里加另一个 Feature 名字。
❌ 把适配器代码（同时依赖两个 Feature）放在某个 Feature 的 Runtime 里。
❌ 把 ScriptableObject 的 `.asset` 实例放在 Feature 目录里。
❌ 在 Feature A 的代码里 `using UnityScience.B`（即使没加 reference，Assembly-CSharp 不强制——但破坏隔离意图）。
