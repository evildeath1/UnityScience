/// <summary>
/// 可选的障碍批量数据源：把外部世界（Tilemap / 关卡数据）的可走性灌进 CrowdFlow 的 CostField。
/// CrowdFlow 自身也提供直接的 StampBox / SetBlocked API 做运行时高频地形修改；本接口用于初始/整图载入。
///
/// 跨 Feature 协作沿用仓库"接口 + 装配层实现"模式：本接口定义在 CrowdFlow Runtime，
/// 具体实现（如把 Unity Tilemap 转成阻挡）放在 Demos 装配层或宿主工程。
/// </summary>
public interface ICrowdObstacleSource
{
    /// <summary>
    /// 查询 cell (cx,cy) 是否阻挡（true=不可走）。坐标范围 [0,Width)×[0,Height)，与 CrowdFlowConfig 的网格一致。
    /// </summary>
    bool IsBlocked(int cx, int cy);
}
