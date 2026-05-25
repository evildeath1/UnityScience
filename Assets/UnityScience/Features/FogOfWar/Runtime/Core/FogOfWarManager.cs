using System.Collections.Generic;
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

    // 视野跟随：两套集合做差集判定（多 Viewer 在同一帧累加揭示）
    private HashSet<int> activeCellsThisFrame;
    private HashSet<int> activeCellsLastFrame;
    private int lastViewerFrameId = -1;

    public Texture2D MaskTexture => grid != null ? grid.Tex : null;

    /// <summary>
    /// 是否已成功初始化；外部脚本可据此判断 Manager 是否可调用。
    /// </summary>
    public bool IsInitialized => initialized;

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

        // 视野集合预分配：按默认半径估算单 Viewer 命中格数，留 4 倍冗余
        float r = Mathf.Max(1f, cfg.defaultVisionRadius);
        float cs = Mathf.Max(0.0001f, cfg.cellSize);
        int estimatedCells = Mathf.CeilToInt(Mathf.PI * (r / cs) * (r / cs)) * 4;
        if (estimatedCells < 64) estimatedCells = 64;
        if (activeCellsThisFrame == null) activeCellsThisFrame = new HashSet<int>(estimatedCells);
        else activeCellsThisFrame.Clear();
        if (activeCellsLastFrame == null) activeCellsLastFrame = new HashSet<int>(estimatedCells);
        else activeCellsLastFrame.Clear();
        lastViewerFrameId = -1;

        mpb = new MaterialPropertyBlock();
        PushAllShaderParams();

        initialized = true;
    }

    /// <summary>
    /// 解锁指定格子：立即写 R=255（数据正确），并启动 B 通道正向溶解动画。
    /// </summary>
    public void Unlock(int x, int y)
    {
        if (!initialized || !grid.InBounds(x, y)) return;
        int idx = grid.Index(x, y);
        grid.WriteR(idx, 255);
        grid.WriteB(idx, 0);
        dissolve.Start(idx, DissolveTimer.Direction.Forward, config.dissolveDuration, config.refogDuration);
    }

    /// <summary>
    /// 标记某格"在本帧视野内"。由 FogOfWarViewer 每帧调用：
    /// 命中的格 index 累加到 activeCellsThisFrame，待 LateUpdate 做差集决定淡入/淡出。
    /// 自动检测帧切换，无需外部 Begin/End；零分配（HashSet 已预分配）。
    /// </summary>
    public void RevealCircle(Vector3 worldPos, float radius)
    {
        if (!initialized || radius <= 0f) return;

        // 帧切换：本帧首次调用 RevealCircle 时打开新帧
        // activeCellsThisFrame 已在上一次 EndViewerFrame 中 Clear
        if (Time.frameCount != lastViewerFrameId)
        {
            lastViewerFrameId = Time.frameCount;
        }

        float cs = Mathf.Max(0.0001f, config.cellSize);
        float ox = config.gridOrigin.x;
        float oy = config.gridOrigin.y;
        int n = config.gridSize;

        // 包围盒（用格子坐标系），并裁剪到 [0, n-1]
        int minX = Mathf.FloorToInt((worldPos.x - radius - ox) / cs);
        int maxX = Mathf.FloorToInt((worldPos.x + radius - ox) / cs);
        int minY = Mathf.FloorToInt((worldPos.y - radius - oy) / cs);
        int maxY = Mathf.FloorToInt((worldPos.y + radius - oy) / cs);
        if (minX < 0) minX = 0;
        if (minY < 0) minY = 0;
        if (maxX > n - 1) maxX = n - 1;
        if (maxY > n - 1) maxY = n - 1;

        float r2 = radius * radius;
        for (int y = minY; y <= maxY; y++)
        {
            float cy = oy + (y + 0.5f) * cs;
            float dy = cy - worldPos.y;
            float dy2 = dy * dy;
            if (dy2 > r2) continue;
            for (int x = minX; x <= maxX; x++)
            {
                float cx = ox + (x + 0.5f) * cs;
                float dx = cx - worldPos.x;
                if (dx * dx + dy2 > r2) continue;
                activeCellsThisFrame.Add(grid.Index(x, y));
            }
        }
    }

    /// <summary>
    /// 手动开启新一帧的视野累加（一般无需调用：RevealCircle 内部检测帧号自动 Begin）。
    /// </summary>
    public void BeginViewerFrame()
    {
        if (!initialized) return;
        lastViewerFrameId = Time.frameCount;
        activeCellsThisFrame.Clear();
    }

    /// <summary>
    /// 收尾本帧视野累加：与上一帧集合做差集，启动相应的 Forward/Backward 溶解。
    /// 由 LateUpdate 自动调用，外部一般不直接调。
    /// </summary>
    public void EndViewerFrame()
    {
        if (!initialized) return;

        float fwd = config.dissolveDuration;
        float bwd = config.refogDuration;

        // 退出格：上一帧有、本帧无 → 启动反向（回云）
        foreach (int idx in activeCellsLastFrame)
        {
            if (!activeCellsThisFrame.Contains(idx))
            {
                if (config.clearUnlockOnRefog)
                {
                    grid.WriteR(idx, 0);
                }
                dissolve.Start(idx, DissolveTimer.Direction.Backward, fwd, bwd);
            }
        }

        // 新进入格：本帧有、上一帧无 → 写 R=255 并启动正向（淡入）
        foreach (int idx in activeCellsThisFrame)
        {
            if (!activeCellsLastFrame.Contains(idx))
            {
                grid.WriteR(idx, 255);
                dissolve.Start(idx, DissolveTimer.Direction.Forward, fwd, bwd);
            }
        }

        // swap：thisFrame → lastFrame；thisFrame 清空等待下帧
        var tmp = activeCellsLastFrame;
        activeCellsLastFrame = activeCellsThisFrame;
        activeCellsThisFrame = tmp;
        activeCellsThisFrame.Clear();
    }

    /// <summary>
    /// 单格手动回云：保留 R 通道（除非 Config.clearUnlockOnRefog=true），启动 B 反向。
    /// 用于业务方手动让某个格子重新被云覆盖。
    /// </summary>
    public void Refog(int x, int y)
    {
        if (!initialized || !grid.InBounds(x, y)) return;
        int idx = grid.Index(x, y);
        if (config.clearUnlockOnRefog)
        {
            grid.WriteR(idx, 0);
        }
        dissolve.Start(idx, DissolveTimer.Direction.Backward, config.dissolveDuration, config.refogDuration);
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

        // 必须先做差集（依赖本帧 Viewer 全部 Update 完毕），再 Tick 推进
        EndViewerFrame();
        dissolve.Tick(Time.deltaTime, grid, config.dissolveDuration, config.refogDuration);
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
