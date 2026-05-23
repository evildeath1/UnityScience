using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

/// <summary>
/// 一键生成各功能的测试场景
/// 菜单：Tools > UnityScience > Scene Builder
/// </summary>
public static class SceneBuilder
{
    private const string SceneDir = "Assets/Scenes";
    private const string ConfigDir = "Assets/UnityScience/Demos/Configs";

    // =========================================================
    //  1. 实体系统测试场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/1 - 实体系统 (Entity + Collision + Render)")]
    public static void BuildEntityScene()
    {
        var scene = CreateCleanScene("EntitySystemDemo");

        // 配置资产
        var entityCfg = GetOrCreateAsset<EntityConfig>(ConfigDir, "EntityConfig");
        entityCfg.maxEntityCount = 10000;
        entityCfg.maxCollisionEvents = 5000;

        var collisionCfg = GetOrCreateAsset<CollisionConfig>(ConfigDir, "CollisionConfig");
        collisionCfg.gridCellSize = 2f;
        collisionCfg.maxColliderRadius = 0.5f;
        // 层 1-1 自碰撞
        collisionCfg.SetLayerCollision(1, 1, true, 1);

        var renderCfg = GetOrCreateAsset<RenderConfig>(ConfigDir, "RenderConfig");
        EnsurePlaceholderAtlas(renderCfg);

        // 摄像机
        var cam = CreateCamera(scene, 50f);

        // GameManager
        var gmGo = new GameObject("GameManager");
        SceneManager.MoveGameObjectToScene(gmGo, scene);
        var gm = gmGo.AddComponent<GameManager>();
        gm.entityConfig = entityCfg;
        gm.collisionConfig = collisionCfg;
        gm.renderConfig = renderCfg;
        gm.worldWidth = 100f;
        gm.worldHeight = 100f;

        // DemoSpawner
        var spawner = gmGo.AddComponent<DemoSpawner>();
        spawner.gameManager = gm;
        spawner.spawnCount = 5000;
        spawner.spawnAreaWidth = 80f;
        spawner.spawnAreaHeight = 80f;
        spawner.minSpeed = 1f;
        spawner.maxSpeed = 5f;
        spawner.colliderRadius = 0.3f;
        spawner.defaultLayer = 1;

        SaveAll(entityCfg, collisionCfg, renderCfg);
        FinishScene(scene, "EntitySystemDemo");
    }

    // =========================================================
    //  2. Light2D 光影测试场景（独立运行，不依赖实体系统）
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/2 - Light2D 光影系统")]
    public static void BuildLight2DScene()
    {
        var scene = CreateCleanScene("Light2DDemo");

        var lightCfg = GetOrCreateAsset<Light2DConfig>(ConfigDir, "Light2DConfig");
        lightCfg.ambientColor = new Color(0.05f, 0.05f, 0.1f, 1f);
        lightCfg.maxLights = 32;
        lightCfg.maxOccluders = 256;
        lightCfg.shadowLength = 50f;
        lightCfg.blurQuality = BlurQuality.Low;

        // 摄像机（深色背景便于观察光照效果）
        var cam = CreateCamera(scene, 40f);
        cam.backgroundColor = Color.black;

        // Light2DManager
        var lightGo = new GameObject("Light2DManager");
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        var lightMgr = lightGo.AddComponent<Light2DManager>();
        lightMgr.config = lightCfg;

        // 演示控制器（独立驱动，不需要 GameManager）
        var ctrlGo = new GameObject("Light2DDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<Light2DDemoController>();
        ctrl.lightManager = lightMgr;

        SaveAll(lightCfg);
        FinishScene(scene, "Light2DDemo");
    }

    // =========================================================
    //  3. GPU Spine 动画测试场景（空架子 + 说明）
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/3 - GPU Spine 动画（需先烘焙资产）")]
    public static void BuildSpineGPUScene()
    {
        var scene = CreateCleanScene("SpineGPUDemo");

        var cam = CreateCamera(scene, 5f);

        // 占位对象
        var spineGo = new GameObject("SpineCharacter");
        SceneManager.MoveGameObjectToScene(spineGo, scene);
        spineGo.AddComponent<MeshFilter>();
        spineGo.AddComponent<MeshRenderer>();
        var animator = spineGo.AddComponent<GPUSpineAnimator>();
        // animData, MeshFilter.mesh, Material 需用户通过 Baker 生成后手动赋值

        // 骨骼挂载示例
        var attachGo = new GameObject("WeaponMount");
        SceneManager.MoveGameObjectToScene(attachGo, scene);
        var attach = attachGo.AddComponent<GPUBoneAttachment>();
        attach.animator = animator;
        attach.boneName = ""; // 用户烘焙后填入骨骼名

        // 说明对象
        CreateInfoText(scene,
            "[GPU Spine 动画场景]\n" +
            "使用步骤：\n" +
            "1. 菜单 Tools > UnityScience > Spine GPU Animation Baker\n" +
            "2. 拖入 SkeletonDataAsset，选择动画，点击 Bake\n" +
            "3. 将生成的 Mesh 赋给 SpineCharacter 的 MeshFilter\n" +
            "4. 将生成的 Material 赋给 MeshRenderer\n" +
            "5. 将生成的 GPUAnimationData 赋给 GPUSpineAnimator.animData\n" +
            "6. 运行后通过脚本调用 animator.Play(\"clipName\")");

        FinishScene(scene, "SpineGPUDemo");
    }

    // =========================================================
    //  4. SDF 帧动画测试场景（空架子 + 说明）
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/4 - SDF 帧动画（需先导出资产）")]
    public static void BuildSDFFrameScene()
    {
        var scene = CreateCleanScene("SDFFrameDemo");

        var cam = CreateCamera(scene, 5f);

        // 占位对象
        var sdfGo = new GameObject("SDFAnimObject");
        SceneManager.MoveGameObjectToScene(sdfGo, scene);
        var meshFilter = sdfGo.AddComponent<MeshFilter>();
        sdfGo.AddComponent<MeshRenderer>();
        var sdfAnimator = sdfGo.AddComponent<SDFFrameAnimator>();
        sdfAnimator.loop = true;
        sdfAnimator.playOnAwake = true;
        // 创建默认 Quad 供显示
        meshFilter.sharedMesh = CreateQuadAsset();

        // 说明对象
        CreateInfoText(scene,
            "[SDF 帧动画场景]\n" +
            "使用步骤：\n" +
            "1. 菜单 Tools > UnityScience > Particle To Sprite Sheet\n" +
            "2. 拖入粒子特效 Prefab，调整参数，勾选 Generate SDF\n" +
            "3. 点击 Export 导出 SDF 精灵图集\n" +
            "4. 手动创建 SDFFrameData 资产 (Create > UnityScience > SDFFrameData)\n" +
            "5. 填入帧数、FPS、逐帧 UV（由导出 JSON 计算）\n" +
            "6. 创建使用 SDFFrameBlend shader 的材质，设置 SDF 纹理\n" +
            "7. 将材质赋给 MeshRenderer，SDFFrameData 赋给 SDFFrameAnimator.data\n" +
            "8. 运行即自动播放");

        FinishScene(scene, "SDFFrameDemo");
    }

    // =========================================================
    //  辅助方法
    // =========================================================

    private static Scene CreateCleanScene(string name)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = name;
        return scene;
    }

    private static Camera CreateCamera(Scene scene, float orthoSize)
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f, 1f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        return cam;
    }

    private static T GetOrCreateAsset<T>(string dir, string name) where T : ScriptableObject
    {
        EnsureDirectory(dir);
        string path = $"{dir}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;

        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsurePlaceholderAtlas(RenderConfig cfg)
    {
        if (cfg.spriteAtlas != null && cfg.instanceMaterial != null) return;

        EnsureDirectory(ConfigDir);

        // 创建 4x4 白色纹理作为占位图集
        if (cfg.spriteAtlas == null)
        {
            string texPath = $"{ConfigDir}/PlaceholderAtlas.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null)
            {
                cfg.spriteAtlas = existing;
            }
            else
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                tex.name = "PlaceholderAtlas";
                var pixels = new Color[16];
                for (int i = 0; i < 16; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                tex.filterMode = FilterMode.Point;
                AssetDatabase.CreateAsset(tex, texPath);
                cfg.spriteAtlas = tex;
            }
        }

        // 单个精灵占满整张图集
        if (cfg.spriteUVs == null || cfg.spriteUVs.Length == 0)
            cfg.spriteUVs = new Vector4[] { new Vector4(0f, 0f, 1f, 1f) };

        // 创建 Instancing 材质
        if (cfg.instanceMaterial == null)
        {
            string matPath = $"{ConfigDir}/SpriteInstancing_Mat.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                cfg.instanceMaterial = existing;
            }
            else
            {
                var shader = Shader.Find("UnityScience/SpriteInstancing");
                if (shader == null)
                {
                    Debug.LogError("[SceneBuilder] 找不到 Shader: UnityScience/SpriteInstancing");
                    return;
                }
                var mat = new Material(shader);
                mat.SetTexture("_MainTex", cfg.spriteAtlas);
                mat.enableInstancing = true;
                AssetDatabase.CreateAsset(mat, matPath);
                cfg.instanceMaterial = mat;
            }
        }
    }

    private static Mesh CreateQuadAsset()
    {
        string path = $"{ConfigDir}/Quad.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        EnsureDirectory(ConfigDir);
        var mesh = new Mesh { name = "Quad" };
        mesh.vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.uv = new Vector2[]
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 1f), new Vector2(0f, 1f)
        };
        mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void CreateInfoText(Scene scene, string message)
    {
        var go = new GameObject("__使用说明__");
        SceneManager.MoveGameObjectToScene(go, scene);
        // 将说明存在 MonoBehaviour 不合适，用 Debug.Log 在启动时打印
        var helper = go.AddComponent<SceneInfoPrinter>();
        helper.message = message;
    }

    private static void SaveAll(params ScriptableObject[] assets)
    {
        foreach (var a in assets)
            EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssets();
    }

    private static void FinishScene(Scene scene, string name)
    {
        EnsureDirectory(SceneDir);
        string scenePath = $"{SceneDir}/{name}.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.Refresh();
        Debug.Log($"[SceneBuilder] 场景已创建: {scenePath}");
    }

    private static void EnsureDirectory(string dir)
    {
        if (!AssetDatabase.IsValidFolder(dir))
        {
            string[] parts = dir.Split('/');
            string current = parts[0]; // "Assets"
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }

    // =========================================================
    //  动态避障压力测试场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/动态避障压力测试 (Dynamic Avoidance Stress)")]
    public static void BuildDynamicAvoidanceStress()
    {
        var scene = CreateCleanScene("DynamicAvoidanceDemo");

        // AvoidanceConfig
        var avoidCfg = GetOrCreateAsset<AvoidanceConfig>(ConfigDir, "AvoidanceConfig");
        avoidCfg.maxAgents = 1500;
        EditorUtility.SetDirty(avoidCfg);

        // 摄像机
        var cam = CreateCamera(scene, 50f);

        // 主控
        var ctrlGo = new GameObject("DynamicAvoidanceDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<DynamicAvoidanceDemoController>();
        ctrl.Config = avoidCfg;
        ctrl.MainCamera = cam;

        // GameManager 宿主（复用 EntityFramework demo 模式：simple defaults）
        var entityCfg    = GetOrCreateAsset<EntityConfig>(ConfigDir, "EntityConfig");
        var collisionCfg = GetOrCreateAsset<CollisionConfig>(ConfigDir, "CollisionConfig");
        var renderCfg    = GetOrCreateAsset<RenderConfig>(ConfigDir, "RenderConfig");
        var gmGo = new GameObject("GameManager");
        SceneManager.MoveGameObjectToScene(gmGo, scene);
        var gm = gmGo.AddComponent<GameManager>();
        gm.entityConfig    = entityCfg;
        gm.collisionConfig = collisionCfg;
        gm.renderConfig    = renderCfg;
        gm.worldWidth      = 100f;
        gm.worldHeight     = 100f;

        // Adapter：EntityAgentAdapter
        var agentAdapter = gmGo.AddComponent<EntityAgentAdapter>();
        agentAdapter.GameManager = gm;
        agentAdapter.AgentLayer  = 1;
        ctrl.AgentAdapter = agentAdapter;

        // Adapter：TilemapObstacleAdapter（Tilemap 留空，由用户手动布）
        var obsGo = new GameObject("TilemapObstacleAdapter");
        SceneManager.MoveGameObjectToScene(obsGo, scene);
        var obsAdapter = obsGo.AddComponent<TilemapObstacleAdapter>();
        obsAdapter.CellsPerChunkValue = avoidCfg.cellsPerChunk;
        obsAdapter.CellSizeValue      = avoidCfg.flowFieldCellSize;
        ctrl.ObstacleAdapter = obsAdapter;

        // Adapter：GoalDispatcher
        var goalGo = new GameObject("GoalDispatcher");
        SceneManager.MoveGameObjectToScene(goalGo, scene);
        var goalSrc = goalGo.AddComponent<GoalDispatcher>();
        ctrl.GoalSource = goalSrc;

        // Debug
        var dbgGo = new GameObject("DebugRenderer");
        SceneManager.MoveGameObjectToScene(dbgGo, scene);
        var dbg = dbgGo.AddComponent<DebugRenderer>();
        ctrl.Debugger = dbg;

        SaveAll(avoidCfg, entityCfg, collisionCfg, renderCfg);
        FinishScene(scene, "DynamicAvoidanceDemo");
        Debug.Log("DynamicAvoidanceDemo 场景已创建。手动步骤：1) 在 obsAdapter 上挂一个 Tilemap；2) 在 GoalDispatcher 上拖 1+ 目标 Transform；3) 用 DemoSpawner 模式 spawn 1500 个 layer=1 的实体。");
    }
}
