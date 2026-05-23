using System;
using UnityEngine;

/// <summary>
/// ORCA 求解器：从邻居信息构造半平面，调 LP2/LP3 找速度。
/// 一个 OrcaSolver 实例可被一个 AvoidanceManager 复用，零分配。
/// </summary>
internal sealed class OrcaSolver
{
    private readonly int maxNeighborsPerAgent;
    private readonly OrcaLine[] linesBuffer;    // 复用半平面缓冲
    private readonly OrcaLine[] projBuffer;     // LP3 投影缓冲

    public OrcaSolver(int maxNeighborsPerAgent)
    {
        this.maxNeighborsPerAgent = maxNeighborsPerAgent;
        linesBuffer = new OrcaLine[maxNeighborsPerAgent];
        projBuffer  = new OrcaLine[maxNeighborsPerAgent];
    }

    /// <summary>
    /// 求一个 agent 的避障速度。本方法不分配堆。
    /// 邻居数组传入 + neighborCount 标识有效长度（允许 buffer 复用）。
    /// </summary>
    public Vector2 Solve(
        Vector2   selfPos,
        Vector2   selfPrefVel,
        float     selfRadius,
        float     selfMaxSpeed,
        Vector2[] neighborPos,
        Vector2[] neighborVel,
        float[]   neighborRadius,
        int       neighborCount,
        float     timeHorizon,
        float     dt)
    {
        int lineCount = 0;
        float invTimeHorizon = 1f / Mathf.Max(timeHorizon, 1e-4f);

        // 构造 agent-agent 半平面（参照 RVO2 paper, Eq. 6 & Algorithm 2）
        int neighborsToUse = Mathf.Min(neighborCount, maxNeighborsPerAgent);
        for (int i = 0; i < neighborsToUse; i++)
        {
            Vector2 relativePosition = neighborPos[i] - selfPos;
            Vector2 relativeVelocity = selfPrefVel - neighborVel[i];
            float distSq = relativePosition.sqrMagnitude;
            float combinedRadius = selfRadius + neighborRadius[i];
            float combinedRadiusSq = combinedRadius * combinedRadius;

            Vector2 u;
            Vector2 lineDir;

            if (distSq > combinedRadiusSq)
            {
                // 不重叠：用 cutoff 圆 / 阻挡腿 上的最近投影
                Vector2 w = relativeVelocity - invTimeHorizon * relativePosition;
                float wLengthSq = w.sqrMagnitude;
                float dotProduct1 = Vector2.Dot(w, relativePosition);

                if (dotProduct1 < 0f && dotProduct1 * dotProduct1 > combinedRadiusSq * wLengthSq)
                {
                    float wLength = Mathf.Sqrt(wLengthSq);
                    Vector2 unitW = w / wLength;
                    lineDir = new Vector2(unitW.y, -unitW.x);
                    u = (combinedRadius * invTimeHorizon - wLength) * unitW;
                }
                else
                {
                    float leg = Mathf.Sqrt(distSq - combinedRadiusSq);
                    if (OrcaMath.Det(relativePosition, w) > 0f)
                    {
                        lineDir = new Vector2(
                            relativePosition.x * leg - relativePosition.y * combinedRadius,
                            relativePosition.x * combinedRadius + relativePosition.y * leg) / distSq;
                    }
                    else
                    {
                        lineDir = -new Vector2(
                            relativePosition.x * leg + relativePosition.y * combinedRadius,
                            -relativePosition.x * combinedRadius + relativePosition.y * leg) / distSq;
                    }
                    float dotProduct2 = Vector2.Dot(relativeVelocity, lineDir);
                    u = dotProduct2 * lineDir - relativeVelocity;
                }
            }
            else
            {
                // 已重叠：把 dt 当作 invTimeHorizon
                float invTimeStep = 1f / Mathf.Max(dt, 1e-4f);
                Vector2 w = relativeVelocity - invTimeStep * relativePosition;
                float wLength = w.magnitude;
                Vector2 unitW = wLength > 1e-6f ? w / wLength : Vector2.right;
                lineDir = new Vector2(unitW.y, -unitW.x);
                u = (combinedRadius * invTimeStep - wLength) * unitW;
            }

            // ORCA 假设：自己承担一半的避让 → point = selfPrefVel + 0.5 * u
            linesBuffer[lineCount] = new OrcaLine
            {
                Direction = lineDir,
                Point     = selfPrefVel + 0.5f * u,
            };
            lineCount++;
        }

        Vector2 result = selfPrefVel;
        Span<OrcaLine> linesSpan = linesBuffer.AsSpan(0, lineCount);
        int firstFail = OrcaLinearProgram.LinearProgram2(
            linesSpan, selfMaxSpeed, selfPrefVel, directionOpt: false, ref result);

        if (firstFail < lineCount)
        {
            Span<OrcaLine> projSpan = projBuffer.AsSpan(0, lineCount);
            OrcaLinearProgram.LinearProgram3(
                linesSpan, firstFail, selfMaxSpeed, projSpan, ref result);
        }

        return result;
    }
}
