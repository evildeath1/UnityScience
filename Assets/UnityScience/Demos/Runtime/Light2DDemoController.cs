using UnityEngine;

/// <summary>
/// Light2D 独立演示控制器
/// 不依赖 GameManager 和实体系统，自行驱动 Light2DManager。
/// 光源与矩形遮挡由挂在子物体上的 Light2DSource / Light2DRectOccluder 组件分别注册，
/// 本控制器只负责场景宿主：背景 Quad、可选关联 ECS 遮挡适配器、UpdateAndRender 兜底。
/// </summary>
public class Light2DDemoController : MonoBehaviour
{
    [Header("必需")]
    public Light2DManager lightManager;

    [Header("可选：关联实体系统")]
    public GameManager gameManager;

    [Header("演示背景")]
    [Tooltip("勾选后跳过创建全屏白色\"地面\"。Light2DComposite 用乘法混合（lightRT × screen），demo 场景没有任何 sprite/mesh 作 albedo 会全黑；默认不勾 = 自动创建白色地面。接入自己的 ECS sprite 后再勾上。")]
    public bool disableBackgroundQuad = false;
    public Color backgroundColor = Color.white;

    private EntityLight2DOccluderAdapter entityOccluderAdapter;
    private GameObject backgroundQuadGo;

    private void Start()
    {
        if (lightManager == null) return;

        if (!disableBackgroundQuad)
            CreateBackgroundQuad();

        // 可选：关联实体系统（通过装配适配器把实体作为遮挡数据源接入 Light2D）
        if (gameManager != null && gameManager.EntityManager != null)
        {
            entityOccluderAdapter = new EntityLight2DOccluderAdapter(
                gameManager.EntityManager, lightManager.config.maxEdgesPerOccluder);
            lightManager.AttachOccluderProvider(entityOccluderAdapter);
        }
    }

    // LateUpdate 而非 Update：保证在所有 Light2DSource/Light2DRectOccluder 的 Update
    // 把当帧的位置/参数同步到 Manager 之后再渲染，避免一帧滞后。
    private void LateUpdate()
    {
        if (lightManager == null) return;

        // 仅在 standalone 模式下自己驱动 Light2DManager；
        // 若已关联 GameManager，则由 GameManager 统一驱动，避免同帧双重渲染（光照翻倍）。
        if (gameManager == null)
            lightManager.UpdateAndRender();
    }

    private void OnDestroy()
    {
        // 解除 adapter 对 EntityManager 事件的订阅，防止 controller 销毁后悬挂引用
        if (entityOccluderAdapter != null)
        {
            if (lightManager != null)
                lightManager.DetachOccluderProvider(entityOccluderAdapter);
            entityOccluderAdapter.Dispose();
            entityOccluderAdapter = null;
        }

        DestroyBackgroundQuad();
    }

    private void CreateBackgroundQuad()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic)
        {
            Debug.LogWarning("[Light2DDemoController] 未找到正交主相机，跳过背景 quad 创建。");
            return;
        }

        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        var mesh = new Mesh { name = "Light2DDemoBackgroundQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-halfW, -halfH, 0f),
            new Vector3( halfW, -halfH, 0f),
            new Vector3( halfW,  halfH, 0f),
            new Vector3(-halfW,  halfH, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(1, 1), new Vector2(0, 1)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();

        // URP Unlit 优先；找不到时兜底到 Built-in Unlit/Color，保证 demo 在任何渲染管线下都能跑
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            Debug.LogWarning("[Light2DDemoController] 未找到 Unlit Shader，无法创建背景 quad。");
            Object.Destroy(mesh);
            return;
        }

        var mat = new Material(shader);
        // URP Unlit 用 _BaseColor，Built-in Unlit/Color 用 _Color
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", backgroundColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", backgroundColor);

        backgroundQuadGo = new GameObject("Light2DDemoBackground");
        backgroundQuadGo.transform.SetParent(transform, false);
        backgroundQuadGo.transform.position = Vector3.zero;
        backgroundQuadGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        backgroundQuadGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private void DestroyBackgroundQuad()
    {
        if (backgroundQuadGo == null) return;

        var mf = backgroundQuadGo.GetComponent<MeshFilter>();
        var mr = backgroundQuadGo.GetComponent<MeshRenderer>();
        if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
        if (mr != null && mr.sharedMaterial != null) Destroy(mr.sharedMaterial);
        Destroy(backgroundQuadGo);
        backgroundQuadGo = null;
    }
}
