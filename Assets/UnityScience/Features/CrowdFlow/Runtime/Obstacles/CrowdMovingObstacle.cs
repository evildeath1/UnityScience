using UnityEngine;

/// <summary>
/// 移动的环境障碍（Boss / 载具 / 临时大物体）。<b>不进流场</b>（否则高频移动会每帧触发整图重烘抖死），
/// 由局部层处理：附近单位被单向推开（单位让路、障碍不被推）+ 主动绕行排斥。
/// 这正是研究里 SC2 / AoE IV 的"流场管全局静态、steering 管动态障碍"分工。
/// 宿主每帧通过 CrowdManager.AddMovingObstacle / UpdateMovingObstacle 维护。
/// </summary>
public struct CrowdMovingObstacle
{
    public bool Active;
    public Vector2 Center;
    public float Radius;
}
