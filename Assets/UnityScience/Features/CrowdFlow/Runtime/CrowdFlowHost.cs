using UnityEngine;

/// <summary>
/// CrowdFlow 自包含可运行宿主：挂到任意 GameObject + 指定一个 CrowdFlowConfig 即可跑起约 2000 单位
/// 共享目标寻路避障的完整演示。涵盖用户要的三类动态障碍：
///   · 单位互避     —— 由廉价分离 + 软体推开（核心管线）
///   · 移动环境障碍 —— Boss 自动游走，单位主动绕行 + 单向推开
///   · 可破坏地形   —— 鼠标左键造墙 / 右键拆墙（高频改地形，流场+距离场实时重烘）
/// 目标（玩家）由 WASD/方向键控制移动（土豆兄弟式：移动目标 → 流场持续重烘）。
///
/// 全 CPU、无 GPU 回读，WebGL 兼容。渲染：单位走实例化（CrowdRenderer），地形/目标/Boss 走简单网格。
/// </summary>
[DisallowMultipleComponent]
public sealed class CrowdFlowHost : MonoBehaviour
{
    [Header("配置")]
    public CrowdFlowConfig config;

    [Tooltip("初始生成单位数（≤ config.maxAgents）")]
    public int spawnCount = 2000;

    [Header("材质（留空则运行时 Shader.Find 兜底）")]
    public Material agentMaterial;   // UnityScience/CrowdFlow/Agent
    public Material quadMaterial;    // Universal Render Pipeline/Unlit

    [Header("玩家（目标）")]
    public float playerSpeed = 8f;

    [Header("Boss（移动障碍）")]
    public bool enableBoss = true;
    public float bossRadius = 2.5f;
    public float bossOrbitRadius = 12f;
    public float bossOrbitSpeed = 0.6f;

    [Header("地形编辑")]
    [Tooltip("鼠标造/拆墙的笔刷半径（米）")]
    public float brushRadius = 1.5f;

    [Header("调试")]
    public bool drawTuningGui = true;
    [Tooltip("选中时在 Scene 视图画世界边界 + 稀疏流场箭头（仅运行时有数据）")]
    public bool drawGizmos = false;

    private CrowdManager manager;
    private CrowdRenderer crowdRenderer;
    private Vector2 playerPos;
    private int bossHandle = -1;
    private Vector2 bossPos;
    private float bossAngle;

    // 地形可视化
    private Texture2D costTex;
    private Color32[] costPixels;
    private int costTexVersion = -1;
    private Transform groundTr;
    private Transform goalTr;
    private Transform bossTr;

    private void Awake()
    {
        if (config == null)
        {
            Debug.LogError("[CrowdFlowHost] 未指定 CrowdFlowConfig，已禁用。");
            enabled = false;
            return;
        }

        manager = new CrowdManager(config);
        EnsureMaterials();
        crowdRenderer = new CrowdRenderer(agentMaterial);

        BuildInitialObstacles();
        BuildSceneVisuals();
        SetupCamera();

        playerPos = config.worldCenter;
        manager.SetGoal(0, playerPos);

        if (enableBoss)
        {
            bossPos = config.worldCenter + new Vector2(bossOrbitRadius, 0f);
            bossHandle = manager.AddMovingObstacle(bossPos, bossRadius);
        }

        SpawnAgents();
    }

    private void EnsureMaterials()
    {
        if (agentMaterial == null)
        {
            var sh = Shader.Find("UnityScience/CrowdFlow/Agent");
            if (sh != null) agentMaterial = new Material(sh);
        }
        if (quadMaterial == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null) quadMaterial = new Material(sh);
        }
    }

    private void BuildInitialObstacles()
    {
        var space = manager.Space;
        // 几道墙体，制造需要绕行的格局（留出缺口）
        float cx = config.worldCenter.x, cy = config.worldCenter.y;
        float ww = space.WorldWidth, wh = space.WorldHeight;
        manager.StampObstacleBox(new Vector2(cx - ww * 0.25f, cy + wh * 0.05f),
                                 new Vector2(cx - ww * 0.02f, cy + wh * 0.08f), true);
        manager.StampObstacleBox(new Vector2(cx + ww * 0.02f, cy - wh * 0.08f),
                                 new Vector2(cx + ww * 0.25f, cy - wh * 0.05f), true);
        manager.StampObstacleBox(new Vector2(cx - wh * 0.03f, cy - wh * 0.28f),
                                 new Vector2(cx + wh * 0.03f, cy - wh * 0.10f), true);
    }

    private void SpawnAgents()
    {
        manager.Clear();
        var space = manager.Space;
        int target = Mathf.Min(spawnCount, config.maxAgents);
        int safety = target * 8;
        int spawned = 0;
        while (spawned < target && safety-- > 0)
        {
            float x = Random.Range(space.OriginX, space.OriginX + space.WorldWidth);
            float y = Random.Range(space.OriginY, space.OriginY + space.WorldHeight);
            var p = new Vector2(x, y);
            if (manager.CostField != null && space.TryWorldToCell(p, out int ccx, out int ccy)
                && manager.CostField.Blocked[space.Index(ccx, ccy)] != 0)
                continue; // 别生成在墙里
            if (manager.Spawn(p, 0) >= 0) spawned++;
        }
    }

    private void Update()
    {
        if (manager == null) return;
        float dt = Time.deltaTime;

        HandlePlayerInput(dt);
        HandleTerrainEditing();
        UpdateBoss(dt);

        manager.SetGoal(0, playerPos);
        manager.Tick(dt, config.worldCenter);   // 以相机中心做 LOD（整图演示，世界中心覆盖全场）

        RefreshVisuals();
    }

    private void HandlePlayerInput(float dt)
    {
        var move = new Vector2(
            (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? -1f : 0f) +
            (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f),
            (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? -1f : 0f) +
            (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f));
        if (move.sqrMagnitude > 1e-4f)
            playerPos += move.normalized * playerSpeed * dt;
        playerPos = manager.Space.ClampToWorld(playerPos);
    }

    private void HandleTerrainEditing()
    {
        bool add = Input.GetMouseButton(0);
        bool erase = Input.GetMouseButton(1);
        if (!add && !erase) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 mw = cam.ScreenToWorldPoint(Input.mousePosition);
        manager.StampObstacleCircle(new Vector2(mw.x, mw.y), brushRadius, add);
    }

    private void UpdateBoss(float dt)
    {
        if (!enableBoss || bossHandle < 0) return;
        bossAngle += bossOrbitSpeed * dt;
        bossPos = config.worldCenter + new Vector2(Mathf.Cos(bossAngle), Mathf.Sin(bossAngle)) * bossOrbitRadius;
        manager.UpdateMovingObstacle(bossHandle, bossPos, bossRadius);
    }

    private void LateUpdate()
    {
        if (crowdRenderer != null) crowdRenderer.Render(manager);
    }

    // ---------- 可视化 ----------
    private void BuildSceneVisuals()
    {
        var space = manager.Space;

        // 地形纹理 + 地面 quad
        costTex = new Texture2D(space.Width, space.Height, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        costPixels = new Color32[space.Width * space.Height];
        groundTr = MakeQuad("CrowdFlow_Ground", config.worldCenter, 2f,
            new Vector3(space.WorldWidth, space.WorldHeight, 1f), Color.white, costTex);

        goalTr = MakeQuad("CrowdFlow_Goal", playerPos, -1f, Vector3.one * 1.5f, new Color(0.3f, 1f, 0.4f), null);
        if (enableBoss)
            bossTr = MakeQuad("CrowdFlow_Boss", bossPos, -1f, Vector3.one * bossRadius * 2f, new Color(1f, 0.3f, 0.3f), null);
    }

    private Transform MakeQuad(string name, Vector2 pos, float z, Vector3 scale, Color color, Texture tex)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(pos.x, pos.y, z);
        go.transform.localScale = scale;

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = UnitQuadMesh();

        var mr = go.AddComponent<MeshRenderer>();
        var mat = quadMaterial != null ? new Material(quadMaterial) : null;
        if (mat != null)
        {
            mat.SetColor("_BaseColor", color);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mr.sharedMaterial = mat;
        }
        return go.transform;
    }

    private static Mesh cachedQuad;
    private static Mesh UnitQuadMesh()
    {
        if (cachedQuad != null) return cachedQuad;
        cachedQuad = new Mesh { name = "CrowdFlowUnitQuad" };
        cachedQuad.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
        };
        cachedQuad.uv = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(0,1), new Vector2(1,1) };
        cachedQuad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        cachedQuad.RecalculateBounds();
        return cachedQuad;
    }

    private void RefreshVisuals()
    {
        if (goalTr != null) goalTr.position = new Vector3(playerPos.x, playerPos.y, -1f);
        if (bossTr != null) bossTr.position = new Vector3(bossPos.x, bossPos.y, -1f);
        RefreshCostTexture();
    }

    private void RefreshCostTexture()
    {
        var cf = manager.CostField;
        if (costTex == null || costPixels == null || cf == null || cf.Version == costTexVersion) return;
        costTexVersion = cf.Version;

        Color32 wall = new Color32(40, 40, 48, 255);
        Color32 free = new Color32(120, 120, 130, 255);
        for (int i = 0; i < costPixels.Length; i++)
            costPixels[i] = cf.Blocked[i] != 0 ? wall : free;
        costTex.SetPixels32(costPixels);
        costTex.Apply(false);
    }

    private void SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.orthographicSize = manager.Space.WorldHeight * 0.5f;
        cam.transform.position = new Vector3(config.worldCenter.x, config.worldCenter.y, -10f);
        cam.transform.rotation = Quaternion.identity;
    }

    // ---------- 调参 GUI ----------
    private void OnGUI()
    {
        if (!drawTuningGui || manager == null) return;
        var s = manager.GetStats();
        const float w = 320f;
        GUILayout.BeginArea(new Rect(10, 10, w, 360), GUI.skin.box);
        GUILayout.Label($"<b>CrowdFlow</b>  存活 {manager.AliveCount} / {config.maxAgents}");
        GUILayout.Label($"Tick {s.TickMs:F2}ms  (烘焙 {s.BakeMs:F2}  避障 {s.AvoidMs:F2})");
        GUILayout.Label($"LOD  Near {s.NearCount}  Mid {s.MidCount}  Far {s.FarCount}");
        GUILayout.Label($"脏流场 {s.FieldsDirty}  本帧烘 {s.FieldBakedThisFrame}  孤岛回退 {s.IslandFallbacks}");
        GUILayout.Space(4);
        GUILayout.Label("WASD 移动目标 · 左键造墙 · 右键拆墙");

        GUILayout.Space(6);
        config.separationStrength = Slider("分离强度", config.separationStrength, 0f, 30f);
        config.wallRepelStrength  = Slider("近墙排斥", config.wallRepelStrength, 0f, 30f);
        config.movingObstacleAvoidStrength = Slider("绕 Boss", config.movingObstacleAvoidStrength, 0f, 30f);
        config.defaultMaxSpeed    = Slider("单位速度", config.defaultMaxSpeed, 1f, 15f);
        playerSpeed               = Slider("目标速度", playerSpeed, 1f, 20f);

        GUILayout.Space(6);
        if (GUILayout.Button($"重生 {spawnCount} 单位")) SpawnAgents();
        GUILayout.EndArea();
    }

    private static float Slider(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(70));
        v = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(v.ToString("F1"), GUILayout.Width(40));
        GUILayout.EndHorizontal();
        return v;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (config == null) return;
        var space = config.BuildGridSpace();

        // 世界边界
        Gizmos.color = Color.yellow;
        Vector3 c = new Vector3(config.worldCenter.x, config.worldCenter.y, 0f);
        Gizmos.DrawWireCube(c, new Vector3(space.WorldWidth, space.WorldHeight, 0f));

        if (!Application.isPlaying || manager == null) return;

        // 稀疏流场箭头（goal 0），每 step 个 cell 画一根
        var field = manager.GetField(0);
        if (field == null || !field.Ready) return;
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.7f);
        int step = Mathf.Max(1, space.Width / 48);
        for (int cy = 0; cy < space.Height; cy += step)
        {
            for (int cx = 0; cx < space.Width; cx += step)
            {
                int idx = space.Index(cx, cy);
                if (!field.Reachable[idx]) continue;
                Vector2 p = space.CellCenter(cx, cy);
                Vector3 a = new Vector3(p.x, p.y, 0f);
                Vector3 d = new Vector3(field.Dx[idx], field.Dy[idx], 0f) * (space.CellSize * step * 0.6f);
                Gizmos.DrawLine(a, a + d);
            }
        }
    }
#endif
}
