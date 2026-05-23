using System;
using UnityEngine;

/// <summary>
/// ORCA 半平面：可行域 = { v : Det(direction, v - point) >= 0 }。
/// </summary>
internal struct OrcaLine
{
    public Vector2 Point;
    public Vector2 Direction;
}

/// <summary>
/// RVO2 风格的 2D / 3D Linear Programming。零分配（neighborLines 由调用方栈分配传入）。
/// </summary>
internal static class OrcaLinearProgram
{
    /// <summary>
    /// LP1：在 line[lineNo] 半平面边界（也就是直线本身）上找离 optVelocity 最近的点，
    /// 同时满足 line[0..lineNo-1] 全部为可行（半平面约束）。
    /// directionOpt = true 时按"沿 optVelocity 方向走最大"优化（用于 LP3 内层）。
    /// 返回是否成功；result 被改写为新候选速度。
    /// </summary>
    public static bool LinearProgram1(
        Span<OrcaLine> lines,
        int            lineNo,
        float          radius,
        Vector2        optVelocity,
        bool           directionOpt,
        ref Vector2    result)
    {
        OrcaLine self = lines[lineNo];
        float dotProduct = Vector2.Dot(self.Point, self.Direction);
        float discriminant = dotProduct * dotProduct + radius * radius - self.Point.sqrMagnitude;

        if (discriminant < 0f) return false; // 半径不够大，line 完全在 maxSpeed 圆外

        float sqrtDiscriminant = Mathf.Sqrt(discriminant);
        float tLeft  = -dotProduct - sqrtDiscriminant;
        float tRight = -dotProduct + sqrtDiscriminant;

        for (int i = 0; i < lineNo; i++)
        {
            OrcaLine other = lines[i];
            float denominator = OrcaMath.Det(self.Direction, other.Direction);
            float numerator   = OrcaMath.Det(other.Direction, self.Point - other.Point);

            if (Mathf.Abs(denominator) <= OrcaMath.EPSILON)
            {
                // 两条线平行
                if (numerator < 0f) return false;
                continue;
            }

            float t = numerator / denominator;
            if (denominator >= 0f) tRight = Mathf.Min(tRight, t);
            else                   tLeft  = Mathf.Max(tLeft,  t);

            if (tLeft > tRight) return false;
        }

        if (directionOpt)
        {
            // 沿 optVelocity 方向尽量走远
            if (Vector2.Dot(optVelocity, self.Direction) > 0f)
                result = self.Point + tRight * self.Direction;
            else
                result = self.Point + tLeft * self.Direction;
        }
        else
        {
            // 在 [tLeft, tRight] 区间里找离 optVelocity 最近的点
            float t = Vector2.Dot(self.Direction, optVelocity - self.Point);
            t = Mathf.Clamp(t, tLeft, tRight);
            result = self.Point + t * self.Direction;
        }

        return true;
    }
}
