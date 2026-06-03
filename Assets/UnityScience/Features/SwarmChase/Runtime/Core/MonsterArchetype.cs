/// <summary>
/// 怪物移动类型（对标《土豆兄弟》Brotato 的几种敌人移动手感，均不含伤害/子弹，只复刻移动）。
/// </summary>
public enum MonsterArchetype : byte
{
    /// <summary>基础追击者：直线扑向玩家（beeline）。Brotato 绝大多数小怪。</summary>
    Chaser = 0,

    /// <summary>冲锋者：接近后短暂蓄力，再朝锁定方向猛冲一段（方向锁死、可被走位躲掉）。</summary>
    Charger = 1,

    /// <summary>绕圈者：接近到一定半径后不再贴脸，而是绕着玩家保持距离打转（对标远程怪去掉子弹后的走位）。</summary>
    Orbiter = 2,

    /// <summary>抖动/斜插：带正弦摇摆的非直线逼近，左右晃着靠近，增加群体视觉杂乱感。</summary>
    Jitter = 3,
}

/// <summary>Charger（冲锋者）的状态机阶段。</summary>
public enum ChargePhase : byte
{
    /// <summary>普通接近，直线靠近玩家。</summary>
    Approach = 0,

    /// <summary>蓄力：原地几乎不动，作为猛冲前的预兆。</summary>
    Windup = 1,

    /// <summary>猛冲：朝蓄力结束时锁定的方向高速冲刺，途中不再追踪玩家。</summary>
    Lunge = 2,

    /// <summary>恢复：猛冲后慢速移动的冷却阶段，结束后回到 Approach。</summary>
    Recover = 3,
}
