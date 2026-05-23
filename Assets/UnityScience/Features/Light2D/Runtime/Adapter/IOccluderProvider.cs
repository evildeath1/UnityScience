// Assets/UnityScience/Systems/IOccluderProvider.cs
// Light2D Feature 的对外接口：任何外部数据源（ECS 实体、瓦片地图、自定义系统）
// 通过实现此接口为光照系统提供遮挡边数据，Light2D 自身不感知数据来源。
public interface IOccluderProvider
{
    // 该 provider 一次最多可输出的边数，用于 Light2DManager 预分配合并缓冲区
    int MaxEdges { get; }

    /// <summary>
    /// 把遮挡边写入 buffer[writeOffset ..]，返回实际写入的边数。
    ///
    /// **缠绕约定（强制）**：每条 OccluderEdge 的 Start→End 顺序必须使遮挡多边形整体呈 **CCW**
    /// 缠绕。Shadow2DSystem 用 right-perpendicular `(edgeDir.y, -edgeDir.x)` 作为外法线，
    /// 仅当光源位于该法线正侧（dot &gt; 0）才投影阴影。若给出 CW 缠绕的边，外法线会指向多边形
    /// 内部，所有边都会被 backface 测试沉默剔除 → 该 provider 提供的遮挡完全不投影且不报错。
    /// 参考实现：<see cref="Light2DData.AddOccluderRect"/> 与
    /// <c>EntityLight2DOccluderAdapter.AppendRectEdges</c>。
    /// </summary>
    int CollectEdges(OccluderEdge[] buffer, int writeOffset);
}
