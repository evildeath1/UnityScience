using System;
using NUnit.Framework;
using UnityEngine;

public class OrcaLpTests
{
    [Test]
    public void LP1_SingleLine_FindsClosestOnSpeedCircle()
    {
        Span<OrcaLine> lines = stackalloc OrcaLine[1];
        lines[0] = new OrcaLine
        {
            // 半平面：x >= 0（界线 x=0，方向 +y）
            Point = new Vector2(0f, 0f),
            Direction = new Vector2(0f, 1f),
        };

        Vector2 result = Vector2.zero;
        // optVelocity = (-1, 0)（在半平面外），maxSpeed = 1
        bool ok = OrcaLinearProgram.LinearProgram1(
            lines, lineNo: 0, radius: 1f,
            optVelocity: new Vector2(-1f, 0f),
            directionOpt: false,
            result: ref result);

        Assert.IsTrue(ok);
        // 期望落在直线 x=0 上、离 (-1,0) 最近 → (0, 0)
        Assert.That(result.x, Is.EqualTo(0f).Within(1e-4f));
        Assert.That(result.y, Is.EqualTo(0f).Within(1e-4f));
    }

    [Test]
    public void LP2_TwoLines_AllFeasible_PicksClosestPoint()
    {
        Span<OrcaLine> lines = stackalloc OrcaLine[2];
        // 半平面 1：x >= 0
        lines[0] = new OrcaLine { Point = new Vector2(0f, 0f), Direction = new Vector2(0f, -1f) };
        // 半平面 2：y >= 0
        lines[1] = new OrcaLine { Point = new Vector2(0f, 0f), Direction = new Vector2(1f, 0f) };

        Vector2 result = Vector2.zero;
        int failAt = OrcaLinearProgram.LinearProgram2(
            lines, radius: 5f,
            optVelocity: new Vector2(-1f, -1f), // 第三象限：双约束都违反
            directionOpt: false,
            result: ref result);

        Assert.AreEqual(2, failAt, "LP2 应全部可行");
        Assert.That(result.x, Is.EqualTo(0f).Within(1e-3f));
        Assert.That(result.y, Is.EqualTo(0f).Within(1e-3f));
    }
}
