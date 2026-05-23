// Assets/UnityScience/Systems/IOccluderProvider.cs
// Light2D Feature 的对外接口：任何外部数据源（ECS 实体、瓦片地图、自定义系统）
// 通过实现此接口为光照系统提供遮挡边数据，Light2D 自身不感知数据来源。
public interface IOccluderProvider
{
    // 该 provider 一次最多可输出的边数，用于 Light2DManager 预分配合并缓冲区
    int MaxEdges { get; }

    // 把遮挡边写入 buffer[writeOffset ..]，返回实际写入的边数
    int CollectEdges(OccluderEdge[] buffer, int writeOffset);
}
