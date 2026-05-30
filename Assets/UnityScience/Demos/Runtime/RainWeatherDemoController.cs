using UnityEngine;

/// <summary>
/// RainWeather 演示控制器：用 OnGUI 滑条实时调雨势强度，并提供「触发雷电」「晴/暴雨过渡」按钮。
/// </summary>
public class RainWeatherDemoController : MonoBehaviour
{
    [Tooltip("被演示控制的天气控制器")]
    public RainWeatherController controller;

    private float intensitySlider = 0.6f;

    private void OnGUI()
    {
        if (controller == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 320, 160), GUI.skin.box);
        GUILayout.Label("RainWeather 演示");
        GUILayout.Label($"雨势强度（晴↔暴雨）: {intensitySlider:F2}");
        float v = GUILayout.HorizontalSlider(intensitySlider, 0f, 1f);
        if (!Mathf.Approximately(v, intensitySlider))
        {
            intensitySlider = v;
            controller.SetWeather(v, 0.5f);   // 拖动即时平滑过渡
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("晴 (3s)")) { intensitySlider = 0f; controller.SetWeather(0f, 3f); }
        if (GUILayout.Button("暴雨 (3s)")) { intensitySlider = 1f; controller.SetWeather(1f, 3f); }
        GUILayout.EndHorizontal();

        if (GUILayout.Button("触发雷电")) controller.TriggerLightning();
        GUILayout.EndArea();
    }
}
