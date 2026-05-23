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

    /// <summary>
    /// LP2：在所有 lines 半平面交集内找离 optVelocity 最近的点；optVelocity 长度可大于 radius，会被截断到圆内。
    /// 返回值：若全部半平面可行，返回 lines.Length；
    ///   若某条 lines[k] 不可行（与前 k-1 条交不出可行解），返回 k 让调用方走 LP3。
    /// </summary>
    public static int LinearProgram2(
        Span<OrcaLine> lines,
        float          radius,
        Vector2        optVelocity,
        bool           directionOpt,
        ref Vector2    result)
    {
        if (directionOpt)
        {
            // 优化目标是方向，长度先设为 maxSpeed
            result = optVelocity * radius;
        }
        else if (optVelocity.sqrMagnitude > radius * radius)
        {
            // 截断到圆内
            result = optVelocity.normalized * radius;
        }
        else
        {
            result = optVelocity;
        }

        int n = lines.Length;
        for (int i = 0; i < n; i++)
        {
            OrcaLine cur = lines[i];
            if (OrcaMath.Det(cur.Direction, cur.Point - result) > 0f)
            {
                // result 在 cur 半平面外，必须沿 cur 求解
                Vector2 tempResult = result;
                if (!LinearProgram1(lines, i, radius, optVelocity, directionOpt, ref result))
                {
                    result = tempResult;
                    return i;
                }
            }
        }

        return n;
    }

    /// <summary>
    /// LP3：当 LP2 失败时被调用。把违反量最小化（沿"最大违反方向"找点）。
    /// projLines 是调用方提供的额外栈缓冲，长度 ≥ lines.Length。
    /// </summary>
    public static void LinearProgram3(
        Span<OrcaLine> lines,
        int            beginLine,
        float          radius,
        Span<OrcaLine> projLines,
        ref Vector2    result)
    {
        float distance = 0f;
        for (int i = beginLine; i < lines.Length; i++)
        {
            if (OrcaMath.Det(lines[i].Direction, lines[i].Point - result) > distance)
            {
                // 重新构造 projLines = 前 i 条相对 lines[i] 的"投影线"
                int projCount = 0;
                for (int j = 0; j < i; j++)
                {
                    float det = OrcaMath.Det(lines[i].Direction, lines[j].Direction);
                    Vector2 p;
                    if (Mathf.Abs(det) <= OrcaMath.EPSILON)
                    {
                        if (Vector2.Dot(lines[i].Direction, lines[j].Direction) > 0f) continue;
                        p = 0.5f * (lines[i].Point + lines[j].Point);
                    }
                    else
                    {
                        float k = OrcaMath.Det(
                            lines[j].Direction,
                            lines[i].Point - lines[j].Point) / det;
                        p = lines[i].Point + k * lines[i].Direction;
                    }

                    Vector2 dirDiff = (lines[j].Direction - lines[i].Direction).normalized;
                    projLines[projCount] = new OrcaLine { Point = p, Direction = dirDiff };
                    projCount++;
                }

                Vector2 tempResult = result;
                // 沿 lines[i] 法线方向最大化
                Vector2 newOpt = new Vector2(-lines[i].Direction.y, lines[i].Direction.x);
                if (LinearProgram2(projLines.Slice(0, projCount), radius, newOpt, true, ref result) < projCount)
                {
                    // LP3 的 LP2 又失败，恢复
                    result = tempResult;
                }
                distance = OrcaMath.Det(lines[i].Direction, lines[i].Point - result);
            }
        }
    }
}
