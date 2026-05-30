using UnityEngine;

/// <summary>
/// ScreenMirror 演示控制器：旋转一组物体让镜面有动态内容，并用 OnGUI 滑块实时调镜面参数。
/// </summary>
public class ScreenMirrorDemoController : MonoBehaviour
{
    [Tooltip("要旋转的物体")]
    public Transform[] spinners;

    [Tooltip("旋转速度（度/秒）")]
    public float spinSpeed = 60f;

    [Tooltip("被演示调参的镜面")]
    public ScreenMirrorSurface mirror;

    private void Update()
    {
        if (spinners == null) return;
        for (int i = 0; i < spinners.Length; i++)
        {
            if (spinners[i] != null)
                spinners[i].Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }
    }

    private void OnGUI()
    {
        if (mirror == null) return;
        GUILayout.BeginArea(new Rect(10, 10, 300, 130), GUI.skin.box);
        GUILayout.Label("ScreenMirror 演示");
        GUILayout.Label($"FlipBlend（透视↔镜像）: {mirror.flipBlend:F2}");
        mirror.flipBlend = GUILayout.HorizontalSlider(mirror.flipBlend, 0f, 1f);
        GUILayout.Label($"DistortStrength（扭曲）: {mirror.distortStrength:F2}");
        mirror.distortStrength = GUILayout.HorizontalSlider(mirror.distortStrength, 0f, 20f);
        if (GUI.changed) mirror.Apply();   // 仅在滑块变化时刷新 MPB，避免每帧空转重建
        GUILayout.EndArea();
    }
}
