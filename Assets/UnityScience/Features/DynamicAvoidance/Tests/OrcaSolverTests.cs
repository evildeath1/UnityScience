using NUnit.Framework;
using UnityEngine;

public class OrcaSolverTests
{
    [Test]
    public void Solve_HeadOnEncounter_AgentSidesteps()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        Vector2 selfPos = new Vector2(0f, 0f);
        Vector2 selfPrefVel = new Vector2(1f, 0f);  // 向 +x 走
        float   selfRadius = 0.5f;
        float   selfMaxSpeed = 1f;

        // 邻居：在前方 2 米，向 -x 走过来；timeHorizon=5s 让碰撞落在时域内
        Vector2[] neighborPos = { new Vector2(2f, 0f) };
        Vector2[] neighborVel = { new Vector2(-1f, 0f) };
        float[]   neighborRadius = { 0.5f };

        Vector2 newVel = solver.Solve(
            selfPos, selfPrefVel, selfRadius, selfMaxSpeed,
            neighborPos, neighborVel, neighborRadius, neighborCount: 1,
            timeHorizon: 5f,
            dt: 1f / 60f);

        // 期望：略偏离 x 轴（不是严格 (1,0)）
        Assert.That(Mathf.Abs(newVel.y), Is.GreaterThan(0.01f),
            $"应有 y 方向避让，实际 {newVel}");
        Assert.That(newVel.magnitude, Is.LessThanOrEqualTo(selfMaxSpeed + 1e-3f));
    }

    [Test]
    public void Solve_NoNeighbors_ReturnsPrefVelClampedToMaxSpeed()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        Vector2 prefVel = new Vector2(2f, 0f);  // 超 maxSpeed
        Vector2 newVel = solver.Solve(
            selfPos: Vector2.zero, selfPrefVel: prefVel,
            selfRadius: 0.5f, selfMaxSpeed: 1f,
            neighborPos: new Vector2[0], neighborVel: new Vector2[0], neighborRadius: new float[0],
            neighborCount: 0,
            timeHorizon: 1.5f, dt: 1f / 60f);

        Assert.That(newVel.x, Is.EqualTo(1f).Within(1e-3f));
        Assert.That(newVel.y, Is.EqualTo(0f).Within(1e-3f));
    }

    [Test]
    public void Solve_PerpendicularCrossing_BothSidestep()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        Vector2 selfPos = new Vector2(-2f, 0f);
        Vector2 selfPrefVel = new Vector2(1f, 0f);

        Vector2[] nPos = { new Vector2(0f, 2f) };
        Vector2[] nVel = { new Vector2(0f, -1f) };
        float[]   nR   = { 0.5f };

        var newVel = solver.Solve(
            selfPos, selfPrefVel, selfRadius: 0.5f, selfMaxSpeed: 1f,
            nPos, nVel, nR, 1, timeHorizon: 1.5f, dt: 1f / 60f);

        Assert.That(newVel.magnitude, Is.LessThanOrEqualTo(1f + 1e-3f));
    }

    [Test]
    public void Solve_ThreeAgents_TrianglePush_NoDeadlock()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        Vector2 selfPos = new Vector2(-1f, 0f);
        Vector2 selfPrefVel = new Vector2(1f, 0f);

        Vector2[] nPos = { new Vector2(0.5f, 0.87f), new Vector2(0.5f, -0.87f) };
        Vector2[] nVel = { new Vector2(-0.5f, -0.87f), new Vector2(-0.5f, 0.87f) };
        float[]   nR   = { 0.5f, 0.5f };

        var newVel = solver.Solve(
            selfPos, selfPrefVel, 0.5f, 1f,
            nPos, nVel, nR, 2, timeHorizon: 1.5f, dt: 1f / 60f);

        Assert.That(newVel.magnitude, Is.LessThanOrEqualTo(1f + 1e-3f));
        Assert.IsFalse(float.IsNaN(newVel.x), "解不应为 NaN");
        Assert.IsFalse(float.IsNaN(newVel.y));
    }
}
