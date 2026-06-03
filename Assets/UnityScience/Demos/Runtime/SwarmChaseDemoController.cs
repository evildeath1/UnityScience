using UnityEngine;

/// <summary>
/// SwarmChase 演示控制器：OnGUI 滑条实时调分离强度 / 玩家被推 / 转向加速 / 主角速度，
/// 显示存活怪数并提供"重生怪群"按钮。对标 Glass2DDemoController 的 OnGUI 模式。
/// </summary>
public class SwarmChaseDemoController : MonoBehaviour
{
    [Tooltip("被控制的怪群宿主")]
    public SwarmChaseHost host;

    [Tooltip("主角移动组件（用于实时调玩家速度）")]
    public WasdMover playerMover;

    private void OnGUI()
    {
        if (host == null || host.config == null) return;
        var c = host.config;

        GUILayout.BeginArea(new Rect(10, 10, 320, 250), GUI.skin.box);
        GUILayout.Label("SwarmChase 土豆兄弟式追击（WASD 控制主角）");
        GUILayout.Label($"存活怪物: {(host.Manager != null ? host.Manager.AliveCount : 0)}");

        GUILayout.Label($"分离强度 Separation: {c.separationStrength:F1}");
        c.separationStrength = GUILayout.HorizontalSlider(c.separationStrength, 0f, 20f);

        GUILayout.Label($"玩家被推 PushBack: {c.playerPushBack:F2}");
        c.playerPushBack = GUILayout.HorizontalSlider(c.playerPushBack, 0f, 1f);

        GUILayout.Label($"转向加速 Accel: {c.steeringAccel:F0}");
        c.steeringAccel = GUILayout.HorizontalSlider(c.steeringAccel, 0f, 120f);

        if (playerMover != null)
        {
            GUILayout.Label($"主角速度 Speed: {playerMover.moveSpeed:F1}");
            playerMover.moveSpeed = GUILayout.HorizontalSlider(playerMover.moveSpeed, 0f, 14f);
        }

        if (GUILayout.Button("重生怪群"))
            host.SpawnInitial();

        GUILayout.Label("红=直扑  橙=冲锋  青=绕圈  紫=抖动");
        GUILayout.EndArea();
    }
}
