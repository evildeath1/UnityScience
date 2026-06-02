using UnityEngine;

/// <summary>
/// Glass2D 演示控制器：OnGUI 滑条实时调毛玻璃 / 折射 / 裂纹 / 染色透明度，按钮演示"越打越碎"。
/// </summary>
public class Glass2DDemoController : MonoBehaviour
{
    [Tooltip("被演示控制的玻璃表面")]
    public Glass2DSurface surface;

    private void OnGUI()
    {
        if (surface == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 320, 280), GUI.skin.box);
        GUILayout.Label("Glass2D 演示");

        GUILayout.Label($"毛玻璃 Frost: {surface.frostStrength:F2}");
        surface.frostStrength = GUILayout.HorizontalSlider(surface.frostStrength, 0f, 1f);

        GUILayout.Label($"折射 Distort: {surface.distortStrength:F1}");
        surface.distortStrength = GUILayout.HorizontalSlider(surface.distortStrength, 0f, 30f);

        GUILayout.Label($"裂纹 Crack: {surface.crackIntensity:F2}");
        surface.crackIntensity = GUILayout.HorizontalSlider(surface.crackIntensity, 0f, 1f);

        GUILayout.Label($"染色透明度 Tint.a: {surface.tint.a:F2}");
        float ta = GUILayout.HorizontalSlider(surface.tint.a, 0f, 1f);
        surface.tint = new Color(surface.tint.r, surface.tint.g, surface.tint.b, ta);

        if (GUILayout.Button("受击 +0.2（越打越碎）"))
            surface.crackIntensity = Mathf.Clamp01(surface.crackIntensity + 0.2f);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("清透")) { surface.frostStrength = 0f; surface.crackIntensity = 0f; }
        if (GUILayout.Button("磨砂")) { surface.frostStrength = 0.9f; }
        GUILayout.EndHorizontal();

        surface.Apply();   // 每帧把当前参数刷进 MPB
        GUILayout.EndArea();
    }
}
