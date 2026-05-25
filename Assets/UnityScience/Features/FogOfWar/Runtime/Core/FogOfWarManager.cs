using UnityEngine;

/// <summary>
/// SLG 大地图迷雾的对外门面。
/// 持有网格数据（FogGrid）与溶解计时器（DissolveTimer），通过 MaterialPropertyBlock 把
/// 全部参数推送到 MeshRenderer 的 FogOfWar Shader。
/// 文章思路要点 7：Unlock 时立即把 R 写为 1，B 由计时器缓动推进，两条路径互不影响。
/// </summary>
[DisallowMultipleComponent]
public sealed class FogOfWarManager : MonoBehaviour
{
    [Header("配置")]
    [Tooltip("FogOfWarConfig ScriptableObject，存储全部可调参数")]
    public FogOfWarConfig config;

    [Header("渲染")]
    [Tooltip("挂在同一 GameObject 上的 MeshRenderer；其材质应使用 UnityScience/FogOfWar Shader")]
    public MeshRenderer fogRenderer;

    [Header("调试")]
    [Tooltip("溶解计时器同时活跃槽位上限；默认 gridSize²/4，已足够覆盖典型场景")]
    public int dissolveCapacity = 0;

    // Shader 属性 ID 缓存
    private static readonly int IdFogMask = Shader.PropertyToID("_FogMask");
    private static readonly int IdCloudTex = Shader.PropertyToID("_CloudTex");
    private static readonly int IdDissolveTex = Shader.PropertyToID("_DissolveTex");
    private static readonly int IdMainColor = Shader.PropertyToID("_MainColor");
    private static readonly int IdCloudTiling = Shader.PropertyToID("_CloudTiling");
    private static readonly int IdCloudSpeed = Shader.PropertyToID("_CloudSpeed");
    private static readonly int IdEdgeParams = Shader.PropertyToID("_EdgeParams");
    private static readonly int IdShadowOffset = Shader.PropertyToID("_ShadowOffset");
    private static readonly int IdShadowColor = Shader.PropertyToID("_ShadowColor");
    private static readonly int IdSelectTint = Shader.PropertyToID("_SelectTint");
    private static readonly int IdSelectBlinkSpeed = Shader.PropertyToID("_SelectBlinkSpeed");
    private static readonly int IdGridParams = Shader.PropertyToID("_GridParams");

    private FogGrid grid;
    private DissolveTimer dissolve;
    private MaterialPropertyBlock mpb;
    private int lastSelIdx = -1;
    private bool initialized;

    public Texture2D MaskTexture => grid != null ? grid.Tex : null;

    private void Awake()
    {
        if (config != null && fogRenderer != null)
        {
            Initialize(config);
        }
    }

    private void OnDestroy()
    {
        grid?.Dispose();
        grid = null;
        dissolve = null;
        mpb = null;
        initialized = false;
    }

    /// <summary>
    /// 初始化网格、计时器与材质属性。重复调用会先释放旧资源。
    /// </summary>
    public void Initialize(FogOfWarConfig cfg)
    {
        if (cfg == null)
        {
            Debug.LogError("[FogOfWarManager] config 为空，无法初始化");
            enabled = false;
            return;
        }
        if (fogRenderer == null)
        {
            Debug.LogError("[FogOfWarManager] fogRenderer 未设置，无法初始化");
            enabled = false;
            return;
        }
        if (cfg.cloudTex == null || cfg.dissolveTex == null)
        {
            Debug.LogError("[FogOfWarManager] config.cloudTex 或 dissolveTex 为空；请运行 Tools/UnityScience/Fog Texture Generator 生成贴图");
            enabled = false;
            return;
        }

        config = cfg;

        grid?.Dispose();
        grid = new FogGrid(cfg.gridSize);

        int cap = dissolveCapacity > 0 ? dissolveCapacity : Mathf.Max(64, cfg.gridSize * cfg.gridSize / 4);
        dissolve = new DissolveTimer(cap);

        mpb = new MaterialPropertyBlock();
        PushAllShaderParams();

        initialized = true;
    }

    /// <summary>
    /// 解锁指定格子：立即写 R=255（数据正确），并启动 B 通道溶解动画。
    /// </summary>
    public void Unlock(int x, int y)
    {
        if (!initialized || !grid.InBounds(x, y)) return;
        int idx = grid.Index(x, y);
        grid.WriteR(idx, 255);
        grid.WriteB(idx, 0);
        dissolve.Start(idx);
    }

    /// <summary>
    /// 查询指定格子是否已解锁（基于 R 通道，与溶解动画状态无关）。
    /// </summary>
    public bool IsUnlocked(int x, int y)
    {
        if (!initialized || !grid.InBounds(x, y)) return false;
        return grid.ReadR(grid.Index(x, y)) > 0;
    }

    /// <summary>
    /// 选中指定格子（清除上一次选中），通过 G 通道驱动 Shader 闪烁。
    /// </summary>
    public void Select(int x, int y)
    {
        if (!initialized || !grid.InBounds(x, y)) return;
        ClearSelection();
        int idx = grid.Index(x, y);
        grid.WriteG(idx, 255);
        lastSelIdx = idx;
    }

    public void ClearSelection()
    {
        if (!initialized) return;
        if (lastSelIdx >= 0)
        {
            grid.WriteG(lastSelIdx, 0);
            lastSelIdx = -1;
        }
    }

    /// <summary>
    /// 世界坐标 → 格子坐标。Floor=向下取整（格子左下与单位锚点对齐），
    /// Round=四舍五入（格子中心与单位锚点对齐）。
    /// </summary>
    public Vector2Int WorldToCell(Vector3 worldPos, FogOfWarConfig.GridAnchor anchor)
    {
        if (config == null) return Vector2Int.zero;
        float cs = Mathf.Max(0.0001f, config.cellSize);
        float fx = (worldPos.x - config.gridOrigin.x) / cs;
        float fy = (worldPos.y - config.gridOrigin.y) / cs;
        int ix = anchor == FogOfWarConfig.GridAnchor.Floor
            ? Mathf.FloorToInt(fx)
            : Mathf.FloorToInt(fx - 0.5f) + 1;
        int iy = anchor == FogOfWarConfig.GridAnchor.Floor
            ? Mathf.FloorToInt(fy)
            : Mathf.FloorToInt(fy - 0.5f) + 1;
        return new Vector2Int(ix, iy);
    }

    /// <summary>
    /// 格子坐标 → 世界坐标（格子中心，z 取本 Transform 的 z）。
    /// </summary>
    public Vector3 CellToWorld(int x, int y)
    {
        if (config == null) return Vector3.zero;
        float wx = config.gridOrigin.x + (x + 0.5f) * config.cellSize;
        float wy = config.gridOrigin.y + (y + 0.5f) * config.cellSize;
        return new Vector3(wx, wy, transform.position.z);
    }

    private void LateUpdate()
    {
        if (!initialized) return;

        dissolve.Tick(Time.deltaTime, grid, config.dissolveDuration);
        grid.Apply();

        // 每帧把 Config 全部字段推到 shader，实现 Inspector 拖动即时生效
        // 单 Renderer 的 SetVector/SetColor/SetFloat 是微秒级开销，可放心每帧调
        PushAllShaderParams();
    }

    /// <summary>
    /// 全量推一次 shader 参数；外部修改 config 后可手动调用刷新。
    /// </summary>
    public void PushAllShaderParams()
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        fogRenderer.GetPropertyBlock(mpb);

        mpb.SetTexture(IdFogMask, grid.Tex);
        mpb.SetTexture(IdCloudTex, config.cloudTex);
        mpb.SetTexture(IdDissolveTex, config.dissolveTex);
        mpb.SetColor(IdMainColor, config.mainColor);
        mpb.SetVector(IdCloudTiling, new Vector4(config.cloudTilingA.x, config.cloudTilingA.y, config.cloudTilingB.x, config.cloudTilingB.y));
        mpb.SetVector(IdCloudSpeed, new Vector4(config.cloudSpeedA.x, config.cloudSpeedA.y, config.cloudSpeedB.x, config.cloudSpeedB.y));
        mpb.SetVector(IdEdgeParams, new Vector4(config.edgeSoftness, config.edgeDistortStrength, config.edgeOffsetXY.x, config.edgeOffsetXY.y));
        mpb.SetVector(IdShadowOffset, new Vector4(config.shadowOffset.x, config.shadowOffset.y, 0f, 0f));
        mpb.SetColor(IdShadowColor, config.shadowColor);
        mpb.SetColor(IdSelectTint, config.selectTint);
        mpb.SetFloat(IdSelectBlinkSpeed, config.selectBlinkSpeed);
        mpb.SetVector(IdGridParams, new Vector4(config.gridSize, config.cellSize, config.gridOrigin.x, config.gridOrigin.y));

        fogRenderer.SetPropertyBlock(mpb);
    }
}
