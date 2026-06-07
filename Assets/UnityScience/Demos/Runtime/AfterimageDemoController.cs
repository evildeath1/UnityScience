using UnityEngine;

/// <summary>
/// Afterimage 演示控制器：自动来回巡逻（或 WASD）移动一个精灵，OnGUI 滑条实时调
/// 喷发距离/寿命/起始透明度/染色强度 + Alpha/Additive 切换 + 冲刺 Burst 按钮。
/// 对标 SwarmChaseDemoController / Glass2DDemoController 的 OnGUI 模式。
/// </summary>
public class AfterimageDemoController : MonoBehaviour
{
    [Tooltip("被控制的发射器。")]
    public AfterimageEmitter emitter;

    [Tooltip("移动的精灵 Transform（默认自动巡逻；按住 WASD 手动）。")]
    public Transform mover;

    [Tooltip("自动巡逻半宽（沿 X 来回）。")]
    public float patrolHalfWidth = 6f;

    [Tooltip("自动巡逻速度（世界单位/秒，约值）。")]
    public float patrolSpeed = 8f;

    [Tooltip("WASD 手动移动速度。")]
    public float manualSpeed = 10f;

    private float phase;

    private void Update()
    {
        if (mover == null) return;

        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 0.01f)
        {
            // 手动 WASD
            mover.position += (Vector3)(input.normalized * (manualSpeed * Time.deltaTime));
        }
        else
        {
            // 自动来回巡逻：x = sin(phase) * 半宽，角频率 ≈ 速度/半宽
            float omega = patrolSpeed / Mathf.Max(0.01f, patrolHalfWidth);
            phase += Time.deltaTime * omega;
            var p = mover.position;
            p.x = Mathf.Sin(phase) * patrolHalfWidth;
            mover.position = p;
        }
    }

    private void OnGUI()
    {
        if (emitter == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 330, 240), GUI.skin.box);
        GUILayout.Label("Afterimage 残影渐消（自动巡逻 / WASD 手动）");

        GUILayout.Label($"喷发距离 EmitDistance: {emitter.emitDistance:F2}");
        emitter.emitDistance = GUILayout.HorizontalSlider(emitter.emitDistance, 0.05f, 1.5f);

        GUILayout.Label($"残影寿命 Lifetime: {emitter.lifetime:F2}s");
        emitter.lifetime = GUILayout.HorizontalSlider(emitter.lifetime, 0.1f, 1.5f);

        GUILayout.Label($"起始透明度 StartAlpha: {emitter.startAlpha:F2}");
        emitter.startAlpha = GUILayout.HorizontalSlider(emitter.startAlpha, 0.1f, 1f);

        GUILayout.Label($"染色强度 TintStrength: {emitter.tintStrength:F2}");
        emitter.tintStrength = GUILayout.HorizontalSlider(emitter.tintStrength, 0f, 1f);

        bool additive = emitter.blendMode == AfterimageBlendMode.Additive;
        bool newAdditive = GUILayout.Toggle(additive, " Additive 加色发光（取消=Alpha）");
        if (newAdditive != additive)
            emitter.blendMode = newAdditive ? AfterimageBlendMode.Additive : AfterimageBlendMode.Alpha;

        if (GUILayout.Button("冲刺 Burst（手动喷发）"))
            emitter.EmitBurst();

        GUILayout.EndArea();
    }
}
