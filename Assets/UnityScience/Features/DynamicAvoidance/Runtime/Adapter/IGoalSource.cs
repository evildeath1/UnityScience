using UnityEngine;

/// <summary>
/// 由逻辑层实现，把目标 id 映射成世界坐标。
/// Avoidance 系统会缓存流场，version 变化时主动失效该 goalId 的所有缓存条目。
/// </summary>
public interface IGoalSource
{
    /// <summary>当前已注册的目标数量。</summary>
    int GoalCount { get; }

    /// <summary>目标 id (0..GoalCount-1) 在世界坐标里的位置。</summary>
    Vector2 GetGoalPosition(int goalId);

    /// <summary>
    /// 目标的版本号；逻辑层每次显著移动目标都应递增。
    /// Avoidance 拿到比缓存条目更大的 version 时会重新烘焙。
    /// </summary>
    int GetGoalVersion(int goalId);
}
