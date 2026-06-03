using UnityEngine;

/// <summary>
/// 主角 WASD 移动（演示用）。读取旧版 Input Manager 的 Horizontal/Vertical 轴（项目未安装 InputSystem 包），
/// 带加速/摩擦让手感接近《土豆兄弟》主角（轻微惯性、整体跟手）。可选把主角限制在活动范围内。
/// </summary>
public class WasdMover : MonoBehaviour
{
    [Header("移动")]
    [Tooltip("最大移动速度（米/秒）。")]
    [Min(0f)] public float moveSpeed = 7f;

    [Tooltip("有输入时逼近目标速度的加速度（米/秒²），越大越跟手。")]
    [Min(0f)] public float acceleration = 60f;

    [Tooltip("无输入时的减速（米/秒²）。")]
    [Min(0f)] public float friction = 50f;

    [Header("活动范围")]
    [Tooltip("活动范围半尺寸（米，居中于原点）。任一分量 <=0 表示该轴不限制。")]
    public Vector2 arenaHalfExtents = new Vector2(29f, 19f);

    private Vector2 vel;

    private void Update()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector2 input = new Vector2(h, v);
        if (input.sqrMagnitude > 1f) input.Normalize();

        Vector2 desired = input * moveSpeed;
        float rate = input.sqrMagnitude > 0.01f ? acceleration : friction;
        vel = Vector2.MoveTowards(vel, desired, rate * Time.deltaTime);

        Vector3 p = transform.position + (Vector3)(vel * Time.deltaTime);
        if (arenaHalfExtents.x > 0f) p.x = Mathf.Clamp(p.x, -arenaHalfExtents.x, arenaHalfExtents.x);
        if (arenaHalfExtents.y > 0f) p.y = Mathf.Clamp(p.y, -arenaHalfExtents.y, arenaHalfExtents.y);
        transform.position = p;
    }
}
