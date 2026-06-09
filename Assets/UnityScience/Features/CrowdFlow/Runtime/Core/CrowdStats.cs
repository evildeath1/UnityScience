/// <summary>
/// CrowdManager 每帧的性能 / 诊断统计。值类型，Tick 开头清零后填充，供 Profiler 面板与调试窗口读取。
/// </summary>
public struct CrowdStats
{
    public int AgentCount;        // 本帧参与的存活单位数
    public int OverflowAgents;    // 超过池容量被丢弃的请求数
    public int NearCount;         // LOD Near 数
    public int MidCount;          // LOD Mid 数
    public int FarCount;          // LOD Far 数

    public int FieldsDirty;       // 本帧仍标记为脏（待重烘）的流场数
    public int FieldBakedThisFrame; // 本帧完成烘焙的流场数
    public int IslandFallbacks;   // 流场采样为 0、回退到直接 seek 的单位数
    public int UnknownGoals;      // goalId 越界 / 未设置目标点的单位数

    public float TickMs;          // 整帧 Tick 耗时
    public float BakeMs;          // 烘焙阶段耗时
    public float AvoidMs;         // 局部避障（分离 + 软体）耗时
}
