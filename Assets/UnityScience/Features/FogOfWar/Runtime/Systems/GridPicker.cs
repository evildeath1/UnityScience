using UnityEngine;

/// <summary>
/// 鼠标点击拾取格子并转发给 FogOfWarManager。
/// 左键：解锁该格子（含溶解动画）；右键：选中该格子（闪烁高亮）。
/// 文章思路要点 8：射线检测把鼠标坐标转格子坐标，对齐方式由 FogOfWarConfig.gridAnchor 决定。
/// </summary>
[DisallowMultipleComponent]
public sealed class GridPicker : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("发出射线的相机；默认 Camera.main")]
    public Camera targetCamera;

    [Tooltip("迷雾管理器，接收解锁/选中回调")]
    public FogOfWarManager fog;

    [Header("射线平面")]
    [Tooltip("迷雾所在的 XY 平面 z 值；与 FogOfWarRoot.transform.position.z 保持一致")]
    public float planeZ = 0f;

    private void Awake()
    {
        if (targetCamera == null) targetCamera = Camera.main;
    }

    private void Update()
    {
        if (fog == null || targetCamera == null) return;

        if (Input.GetMouseButtonDown(0))
        {
            Pick(unlock: true);
        }
        if (Input.GetMouseButtonDown(1))
        {
            Pick(unlock: false);
        }
    }

    private void Pick(bool unlock)
    {
        Ray ray = targetCamera.ScreenPointToRay(Input.mousePosition);

        // 与 z = planeZ 平面求交
        if (Mathf.Abs(ray.direction.z) < 1e-6f) return;
        float t = (planeZ - ray.origin.z) / ray.direction.z;
        if (t < 0f) return;

        Vector3 wp = ray.origin + ray.direction * t;
        var cell = fog.WorldToCell(wp, fog.config.gridAnchor);

        if (unlock)
        {
            fog.Unlock(cell.x, cell.y);
        }
        else
        {
            fog.Select(cell.x, cell.y);
        }
    }
}
