using UnityEngine;

/// <summary>
/// 转向求解：为单个怪物计算本帧期望速度 = 逐类型 seek 行为 + boid 分离力，最后裁到该类型最大速度。
/// 这是"手感是否像《土豆兄弟》"的核心：直线扑、互相挤、按类型呈现不同逼近方式。
/// Charger 的状态机推进作为副作用写回 <see cref="SwarmAgents"/>（注释已标明）。
/// </summary>
public static class SwarmSteering
{
    // 冲锋者在猛冲结束 / 恢复阶段的慢速移动系数（相对 chargerSpeed）
    private const float RecoverMoveFactor = 0.4f;

    public static Vector2 ComputeDesired(SwarmAgents a, int i, Vector2 target,
        float elapsed, float dt, SwarmChaseConfig cfg, SwarmGrid grid)
    {
        Vector2 pos = a.Positions[i];
        Vector2 toPlayer = target - pos;
        float dist = toPlayer.magnitude;
        Vector2 dir = dist > 1e-4f ? toPlayer / dist : new Vector2(1f, 0f);

        Vector2 move = ArchetypeMove(a, i, dir, dist, elapsed, dt, cfg);
        Vector2 sep = Separation(a, i, pos, cfg, grid);
        Vector2 desired = move + sep;

        float max = MaxSpeedOf(a.Types[i], cfg);
        float sq = desired.sqrMagnitude;
        if (sq > max * max && sq > 1e-8f)
            desired *= max / Mathf.Sqrt(sq);
        return desired;
    }

    private static Vector2 ArchetypeMove(SwarmAgents a, int i, Vector2 dir, float dist,
        float elapsed, float dt, SwarmChaseConfig cfg)
    {
        switch (a.Types[i])
        {
            case MonsterArchetype.Charger: return ChargerMove(a, i, dir, dist, dt, cfg);
            case MonsterArchetype.Orbiter: return OrbiterMove(a, i, dir, dist, cfg);
            case MonsterArchetype.Jitter:  return JitterMove(a, i, dir, elapsed, cfg);
            default:                       return dir * cfg.chaserSpeed; // Chaser：纯直线 beeline
        }
    }

    // Charger 状态机：Approach → Windup（蓄力静止）→ Lunge（锁向猛冲）→ Recover（慢速冷却）→ Approach
    private static Vector2 ChargerMove(SwarmAgents a, int i, Vector2 dir, float dist, float dt, SwarmChaseConfig cfg)
    {
        a.ChargeTimers[i] += dt;
        float t = a.ChargeTimers[i];
        switch (a.ChargePhases[i])
        {
            case ChargePhase.Windup:
                if (t >= cfg.windupTime)
                {
                    a.LungeDirs[i] = dir;                      // 锁定朝蓄力结束时的玩家方向
                    EnterPhase(a, i, ChargePhase.Lunge);
                    return a.LungeDirs[i] * cfg.lungeSpeed;
                }
                return Vector2.zero;                           // 蓄力：几乎静止（仍受分离/软推微动）

            case ChargePhase.Lunge:
                if (t >= cfg.lungeTime)
                {
                    EnterPhase(a, i, ChargePhase.Recover);
                    return dir * (cfg.chargerSpeed * RecoverMoveFactor);
                }
                return a.LungeDirs[i] * cfg.lungeSpeed;        // 方向锁死，不再追踪玩家 → 可被走位躲掉

            case ChargePhase.Recover:
                if (t >= cfg.recoverTime)
                {
                    EnterPhase(a, i, ChargePhase.Approach);
                    return dir * cfg.chargerSpeed;
                }
                return dir * (cfg.chargerSpeed * RecoverMoveFactor);

            default: // Approach
                if (dist < cfg.chargeTriggerRange)
                {
                    EnterPhase(a, i, ChargePhase.Windup);
                    return Vector2.zero;
                }
                return dir * cfg.chargerSpeed;
        }
    }

    // Orbiter：太远则接近、太近则后退、在容差带内做纯切向绕行
    private static Vector2 OrbiterMove(SwarmAgents a, int i, Vector2 dir, float dist, SwarmChaseConfig cfg)
    {
        float outer = cfg.orbitRange + cfg.orbitBand;
        float inner = cfg.orbitRange - cfg.orbitBand;
        if (dist > outer) return dir * cfg.orbiterSpeed;
        if (dist < inner) return -dir * cfg.orbiterSpeed;
        return Perpendicular(dir) * (a.OrbitDirs[i] * cfg.orbiterSpeed);
    }

    // Jitter：前进方向 + 垂直方向的正弦摇摆 → 左右晃着斜插逼近
    private static Vector2 JitterMove(SwarmAgents a, int i, Vector2 dir, float elapsed, SwarmChaseConfig cfg)
    {
        float wobble = Mathf.Sin(elapsed * cfg.jitterFreq + a.Phases[i]) * cfg.jitterAmplitude;
        return dir * cfg.jitterSpeed + Perpendicular(dir) * wobble;
    }

    // boid 分离力（flock push）：把自己推离 separationRadius 内的邻居，按贴近程度加权
    private static Vector2 Separation(SwarmAgents a, int i, Vector2 pos, SwarmChaseConfig cfg, SwarmGrid grid)
    {
        float R = cfg.separationRadius;
        if (R <= 0f || cfg.separationStrength <= 0f) return Vector2.zero;

        int count;
        int[] res = grid.Query(pos.x - R, pos.y - R, pos.x + R, pos.y + R, out count);

        Vector2 push = Vector2.zero;
        for (int k = 0; k < count; k++)
        {
            int j = res[k];
            if (j == i || !a.Alive[j]) continue;

            Vector2 d = pos - a.Positions[j];
            float dd = d.magnitude;
            if (dd < 1e-4f)
            {
                // 完全重合：给一个确定性的小偏移，避免除零/卡死
                push += new Vector2(((i + j) & 1) == 0 ? 1f : -1f,
                                    ((i * 3 + j) & 1) == 0 ? 1f : -1f) * 0.5f;
            }
            else if (dd < R)
            {
                push += (d / dd) * (1f - dd / R);
            }
        }
        return push * cfg.separationStrength;
    }

    private static float MaxSpeedOf(MonsterArchetype type, SwarmChaseConfig cfg)
    {
        switch (type)
        {
            case MonsterArchetype.Charger: return Mathf.Max(cfg.chargerSpeed, cfg.lungeSpeed); // 不裁掉猛冲峰值
            case MonsterArchetype.Orbiter: return cfg.orbiterSpeed;
            case MonsterArchetype.Jitter:  return cfg.jitterSpeed + cfg.jitterAmplitude;        // 留摇摆余量
            default:                       return cfg.chaserSpeed;
        }
    }

    // 进入新的冲锋阶段并重置阶段计时（消除各阶段转移的样板重复）
    private static void EnterPhase(SwarmAgents a, int i, ChargePhase phase)
    {
        a.ChargePhases[i] = phase;
        a.ChargeTimers[i] = 0f;
    }

    // 求 2D 向量的左垂直向量（逆时针旋转 90°）
    private static Vector2 Perpendicular(Vector2 v) => new Vector2(-v.y, v.x);
}
