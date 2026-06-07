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
    [MenuItem("Tools/UnityScience/Scene Builder/1 - EntityFramework 实体系统")]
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

        // URP RendererFeature 是手动注册项，若缺失整个光照系统会静默不显示。
        // 用 SerializedObject 扫描工程内所有 ScriptableRendererData 资产，未找到名为 Light2DRendererFeature
        // 的 feature 时弹窗提示，避免新用户跑出黑屏却没有任何报错。
        WarnIfLight2DRendererFeatureMissing();
    }

    // 扫描工程内所有 ScriptableRendererData（UniversalRendererData / Renderer2DData 都序列化 m_RendererFeatures），
    // 判断是否已注册指定类型名的 RendererFeature。供各 demo 的「缺失 Feature 警告」复用，避免逐 Feature 重复同一段反射扫描。
    private static bool IsRendererFeatureRegistered(string featureTypeName)
    {
        string[] guids = AssetDatabase.FindAssets("t:ScriptableRendererData");
        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>(path);
            if (asset == null) continue;
            var so = new SerializedObject(asset);
            var features = so.FindProperty("m_RendererFeatures");
            if (features == null || !features.isArray) continue;
            for (int i = 0; i < features.arraySize; i++)
            {
                var elem = features.GetArrayElementAtIndex(i);
                if (elem == null || elem.objectReferenceValue == null) continue;
                if (elem.objectReferenceValue.GetType().Name == featureTypeName)
                    return true;
            }
        }
        return false;
    }

    private static void WarnIfLight2DRendererFeatureMissing()
    {
        if (IsRendererFeatureRegistered("Light2DRendererFeature")) return;

        EditorUtility.DisplayDialog(
            "Light2D 需要 RendererFeature 注册",
            "Light2DDemo 场景已创建，但当前项目的 URP RendererData 上未检测到 Light2DRendererFeature。\n\n" +
            "由于 Composite 阶段挪到 URP RenderPass（AfterRenderingOpaques），缺失 Feature 时光照系统会静默不显示。\n\n" +
            "请在 Project 中定位 UniversalRendererData / Renderer2DData 资产 → Inspector → Add Renderer Feature → Light2D Renderer Feature。",
            "好的");
        Debug.LogWarning("[SceneBuilder] Light2DDemo 缺少 Light2DRendererFeature 注册，光照不会显示。请在 URP RendererData 上 Add Renderer Feature。");
    }

    // =========================================================
    //  2b. 一键在当前选中的 Light2DDemoController 下生成示例光源与遮挡
    // =========================================================
    [MenuItem("Tools/UnityScience/Light2D/Populate Demo Sources && Occluders")]
    public static void PopulateLight2DDemo()
    {
        var sel = Selection.activeGameObject;
        var ctrl = sel != null ? sel.GetComponent<Light2DDemoController>() : null;
        if (ctrl == null)
        {
            EditorUtility.DisplayDialog("Populate Light2D Demo",
                "请先在 Hierarchy 中选中带 Light2DDemoController 的 GameObject。", "OK");
            return;
        }

        var manager = ctrl.lightManager != null ? ctrl.lightManager : Object.FindAnyObjectByType<Light2DManager>();
        if (manager == null)
        {
            EditorUtility.DisplayDialog("Populate Light2D Demo",
                "场景中找不到 Light2DManager。请先创建 Light2DManager（菜单 Tools > UnityScience > Scene Builder > 2 - Light2D 光影系统 可生成完整场景）或将其拖入 Light2DDemoController.lightManager 字段。",
                "OK");
            return;
        }

        // 幂等性检查：若已有同类子组件，让用户选择 替换 / 追加 / 取消
        var existingSources = ctrl.GetComponentsInChildren<Light2DSource>(true);
        var existingOccluders = ctrl.GetComponentsInChildren<Light2DRectOccluder>(true);
        if (existingSources.Length > 0 || existingOccluders.Length > 0)
        {
            int choice = EditorUtility.DisplayDialogComplex("Populate Light2D Demo",
                $"控制器下已有 {existingSources.Length} 个光源、{existingOccluders.Length} 个矩形遮挡。",
                "替换（先删除再生成）", "取消", "追加（保留现有）");
            if (choice == 1) return; // 取消
            if (choice == 0) // 替换
            {
                foreach (var s in existingSources)
                    if (s != null) Undo.DestroyObjectImmediate(s.gameObject);
                foreach (var o in existingOccluders)
                    if (o != null) Undo.DestroyObjectImmediate(o.gameObject);
            }
            // choice == 2 追加，什么都不做
        }

        // 4 个示例光源：不同颜色 / 半径 / 强度 / softness，部分启用轨道
        var lights = new (string name, Color color, float radius, float intensity, float softness,
                          bool useOrbit, float orbitR, float orbitSpeed, float initAngle, Vector2 staticPos)[]
        {
            ("Source_Red_Static",     Color.red,     25f, 1.5f, 0.5f, false, 0f, 0f,   0f,   new Vector2(-12f,  8f)),
            ("Source_Cyan_Orbit",     Color.cyan,    30f, 1.8f, 0.3f, true,  18f, 25f,  0f,   Vector2.zero),
            ("Source_Yellow_Orbit",   Color.yellow,  20f, 1.2f, 0.8f, true,  12f, -40f, 120f, Vector2.zero),
            ("Source_Magenta_Static", Color.magenta, 35f, 1.0f, 1.2f, false, 0f, 0f,   0f,   new Vector2(14f, -10f)),
        };

        foreach (var l in lights)
        {
            var go = new GameObject(l.name);
            Undo.RegisterCreatedObjectUndo(go, "Populate Light2D Demo");
            go.transform.SetParent(ctrl.transform, false);
            if (!l.useOrbit)
                go.transform.position = new Vector3(l.staticPos.x, l.staticPos.y, 0f);

            var src = go.AddComponent<Light2DSource>();
            src.lightManager = manager;
            src.color = l.color;
            src.radius = l.radius;
            src.intensity = l.intensity;
            src.falloff = 2f;
            src.softness = l.softness;
            src.useOrbit = l.useOrbit;
            src.orbitRadius = l.orbitR;
            src.orbitSpeedDegPerSec = l.orbitSpeed;
            src.initialAngleDeg = l.initAngle;
        }

        // 8 个矩形遮挡：位置与尺寸多样
        var occluders = new (string name, Vector2 pos, Vector2 size)[]
        {
            ("Occluder_Long_H",  new Vector2( -8f,   4f), new Vector2(6f, 1f)),
            ("Occluder_Long_V",  new Vector2(  8f,   2f), new Vector2(1f, 6f)),
            ("Occluder_Square",  new Vector2(  0f,  -6f), new Vector2(3f, 3f)),
            ("Occluder_Wide",    new Vector2(-12f, -10f), new Vector2(8f, 2f)),
            ("Occluder_Tall",    new Vector2( 12f, -12f), new Vector2(2f, 8f)),
            ("Occluder_Small1",  new Vector2( -5f,  12f), new Vector2(2f, 2f)),
            ("Occluder_Small2",  new Vector2(  5f,  14f), new Vector2(2f, 2f)),
            ("Occluder_Mid",     new Vector2( -2f,  -2f), new Vector2(4f, 1.5f)),
        };

        foreach (var o in occluders)
        {
            var go = new GameObject(o.name);
            Undo.RegisterCreatedObjectUndo(go, "Populate Light2D Demo");
            go.transform.SetParent(ctrl.transform, false);
            go.transform.position = new Vector3(o.pos.x, o.pos.y, 0f);

            var occ = go.AddComponent<Light2DRectOccluder>();
            occ.lightManager = manager;
            occ.size = o.size;
        }

        EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
        Debug.Log($"[SceneBuilder] 已在 {ctrl.name} 下生成 {lights.Length} 个光源与 {occluders.Length} 个矩形遮挡。");
    }

    // =========================================================
    //  3. GPU Spine 动画测试场景（空架子 + 说明）
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/3 - SpineGPUAnimation GPU 骨骼动画")]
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
    [MenuItem("Tools/UnityScience/Scene Builder/4 - SDFFrameBlend SDF 帧动画")]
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

    // =========================================================
    //  ScreenMirror 屏幕抓取镜面演示场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/6 - ScreenMirror 屏幕镜面")]
    public static void BuildScreenMirrorScene()
    {
        var scene = CreateCleanScene("ScreenMirrorDemo");

        // 透视相机（镜面需要 3D 视角才直观）
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = false;
        cam.fieldOfView = 60f;
        cam.transform.position = new Vector3(0f, 2.5f, -7f);
        cam.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f, 1f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        // 方向光
        var lightGo = new GameObject("Directional Light");
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 地面
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        SceneManager.MoveGameObjectToScene(floor, scene);
        floor.name = "Floor";
        floor.transform.position = new Vector3(0f, -1f, 0f);

        // 旋转 Cube 群（给镜面提供动态内容）
        var spinners = new System.Collections.Generic.List<Transform>();
        Color[] cols = { Color.red, Color.green, Color.cyan, Color.yellow };
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i = 0; i < 4; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(cube, scene);
            cube.name = $"Spinner_{i}";
            cube.transform.position = new Vector3(-3f + i * 2f, 0f, 1.5f);
            if (litShader != null)
            {
                var m = new Material(litShader);
                m.color = cols[i];
                cube.GetComponent<Renderer>().sharedMaterial = m;
            }
            spinners.Add(cube.transform);
        }

        // 镜面材质
        var mirrorShader = Shader.Find("UnityScience/ScreenMirror");
        Material mirrorMat = null;
        if (mirrorShader != null)
            mirrorMat = new Material(mirrorShader) { name = "ScreenMirror" };
        else
            Debug.LogWarning("[SceneBuilder] 找不到 Shader UnityScience/ScreenMirror，镜面将使用默认材质。");

        // 镜面 Quad（竖直，置于物体后方，FlipBlend=1 像镜子）
        var mirrorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        SceneManager.MoveGameObjectToScene(mirrorQuad, scene);
        mirrorQuad.name = "MirrorQuad";
        mirrorQuad.transform.position = new Vector3(0f, 0.5f, 3.5f);
        mirrorQuad.transform.localScale = new Vector3(5f, 3f, 1f);
        if (mirrorMat != null) mirrorQuad.GetComponent<Renderer>().sharedMaterial = mirrorMat;
        var quadSurface = mirrorQuad.AddComponent<ScreenMirrorSurface>();
        quadSurface.flipBlend = 1f;
        quadSurface.tint = Color.white;
        quadSurface.Apply();   // 改了字段后刷新 MPB，否则编辑器预览仍是 OnEnable 时的默认值

        // 镜面球
        var mirrorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        SceneManager.MoveGameObjectToScene(mirrorSphere, scene);
        mirrorSphere.name = "MirrorSphere";
        mirrorSphere.transform.position = new Vector3(3.5f, 0.2f, 0.5f);
        if (mirrorMat != null) mirrorSphere.GetComponent<Renderer>().sharedMaterial = mirrorMat;
        mirrorSphere.AddComponent<ScreenMirrorSurface>();

        // 演示控制器
        var ctrlGo = new GameObject("ScreenMirrorDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<ScreenMirrorDemoController>();
        ctrl.spinners = spinners.ToArray();
        ctrl.mirror = quadSurface;

        WarnIfScreenMirrorRendererFeatureMissing();
        FinishScene(scene, "ScreenMirrorDemo");
    }

    private static void WarnIfScreenMirrorRendererFeatureMissing()
    {
        if (IsRendererFeatureRegistered("ScreenMirrorRendererFeature")) return;

        EditorUtility.DisplayDialog(
            "ScreenMirror 需要 RendererFeature 注册",
            "ScreenMirrorDemo 场景已创建，但当前项目的 URP RendererData 上未检测到 ScreenMirrorRendererFeature。\n\n" +
            "缺失 Feature 时不会抓屏，镜面将显示为空/默认色。\n\n" +
            "请在 Project 中定位 UniversalRendererData 资产 → Inspector → Add Renderer Feature → Screen Mirror Renderer Feature。",
            "好的");
        Debug.LogWarning("[SceneBuilder] ScreenMirrorDemo 缺少 ScreenMirrorRendererFeature 注册，镜面不会显示。请在 URP RendererData 上 Add Renderer Feature。");
    }

    // =========================================================
    //  RainWeather 2D 雨水天气演示场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/7 - RainWeather 雨水天气")]
    public static void BuildRainWeatherScene()
    {
        var scene = CreateCleanScene("RainWeatherDemo");

        // 1) 前置资源：缺贴图/Config 就走 RainTextureGenerator 生成 + 回填
        string cfgPath = $"{ConfigDir}/RainWeatherConfig.asset";
        var cfg = AssetDatabase.LoadAssetAtPath<RainWeatherConfig>(cfgPath);
        if (cfg == null || cfg.rainTex == null || cfg.noiseTex == null)
        {
            RainTextureGenerator.Generate();
            cfg = AssetDatabase.LoadAssetAtPath<RainWeatherConfig>(cfgPath);
        }

        // 2) 俯视正交相机
        var cam = CreateCamera(scene, 6f);
        cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);

        // 3) 方向光（让 Lit 方块有明暗，折射/压暗更明显）
        var lightGo = new GameObject("Directional Light");
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 4) 地面涟漪 Quad（z=1，置于内容后方）
        var groundShader = Shader.Find("UnityScience/RainGround");
        var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
        SceneManager.MoveGameObjectToScene(ground, scene);
        ground.name = "RainGround";
        ground.transform.position = new Vector3(0f, 0f, 1f);
        ground.transform.localScale = new Vector3(40f, 40f, 1f);
        if (groundShader != null)
        {
            // 持久化材质到 Configs，避免非资产 Material 随场景 inline 膨胀/丢失（与 FogOfWar demo 一致）
            string groundMatPath = $"{ConfigDir}/RainGround.mat";
            var groundMat = AssetDatabase.LoadAssetAtPath<Material>(groundMatPath);
            if (groundMat == null)
            {
                EnsureDirectory(ConfigDir);
                groundMat = new Material(groundShader) { name = "RainGround" };
                AssetDatabase.CreateAsset(groundMat, groundMatPath);
            }
            else
            {
                groundMat.shader = groundShader;
            }
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
        }
        else
        {
            Debug.LogWarning("[SceneBuilder] 找不到 Shader UnityScience/RainGround，地面涟漪将不显示。");
        }
        var groundSurface = ground.AddComponent<RainGroundSurface>();
        groundSurface.config = cfg;
        groundSurface.Apply();

        // 5) 彩色方块群（给折射/压暗提供可见内容）
        Color[] cols = { Color.red, Color.green, Color.cyan, Color.yellow, Color.magenta, Color.white };
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i = 0; i < cols.Length; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(cube, scene);
            cube.name = $"Content_{i}";
            float angle = i / (float)cols.Length * Mathf.PI * 2f;
            cube.transform.position = new Vector3(Mathf.Cos(angle) * 3f, Mathf.Sin(angle) * 2f, 0f);
            cube.transform.localScale = Vector3.one * 1.2f;
            if (litShader != null)
            {
                var m = new Material(litShader);
                m.color = cols[i];
                cube.GetComponent<Renderer>().sharedMaterial = m;
            }
        }

        // 6) 天气控制器 + 演示控制器
        var ctrlGo = new GameObject("RainWeatherController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<RainWeatherController>();
        ctrl.config = cfg;

        var demoGo = new GameObject("RainWeatherDemoController");
        SceneManager.MoveGameObjectToScene(demoGo, scene);
        var demo = demoGo.AddComponent<RainWeatherDemoController>();
        demo.controller = ctrl;

        WarnIfRainWeatherRendererFeatureMissing();
        FinishScene(scene, "RainWeatherDemo");
        Debug.Log("[SceneBuilder] RainWeatherDemo 已生成：拖 OnGUI 滑条调雨势，点「触发雷电」。需先在 URP RendererData 添加 RainWeatherRendererFeature。");
    }

    // =========================================================
    //  Glass2D 2D 玻璃效果演示场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/10 - SwarmChase 土豆兄弟式追击")]
    public static void BuildSwarmChaseScene()
    {
        var scene = CreateCleanScene("SwarmChaseDemo");

        // 俯视 2D 正交相机
        var cam = CreateCamera(scene, 18f);
        cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f, 1f);

        // 参数资产
        var cfg = GetOrCreateAsset<SwarmChaseConfig>(ConfigDir, "SwarmChaseConfig");

        // 主角（黄色方块 + WASD 控制）
        var player = new GameObject("Player");
        SceneManager.MoveGameObjectToScene(player, scene);
        player.transform.position = Vector3.zero;
        player.transform.localScale = Vector3.one * (cfg.playerRadius * 2f);
        var psr = player.AddComponent<SpriteRenderer>();
        psr.sprite = GetOrCreateColorSprite("SwarmPlayer", Color.white);
        psr.color = new Color(1f, 0.92f, 0.25f);
        psr.sortingOrder = 10; // 压在怪群之上
        var mover = player.AddComponent<WasdMover>();
        mover.arenaHalfExtents = new Vector2(cfg.arenaSize.x * 0.5f - 1f, cfg.arenaSize.y * 0.5f - 1f);

        // 怪群宿主
        var hostGo = new GameObject("SwarmChaseHost");
        SceneManager.MoveGameObjectToScene(hostGo, scene);
        var host = hostGo.AddComponent<SwarmChaseHost>();
        host.config = cfg;
        host.target = player.transform;
        host.chaserCount = 80;
        host.chargerCount = 25;
        host.orbiterCount = 25;
        host.jitterCount = 20;

        // 演示控制器（OnGUI 实时调参）
        var ctrlGo = new GameObject("SwarmChaseDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<SwarmChaseDemoController>();
        ctrl.host = host;
        ctrl.playerMover = mover;

        CreateInfoText(scene,
            "SwarmChase 土豆兄弟式追击：WASD 控制黄色主角。" +
            "红=直扑 / 橙=蓄力冲锋 / 青=绕圈保持距离 / 紫=抖动斜插。" +
            "OnGUI 滑条可实时调分离强度/软推/转向加速/主角速度，按钮可重生怪群。");

        SaveAll(cfg);
        FinishScene(scene, "SwarmChaseDemo");
        Debug.Log("SwarmChaseDemo 场景已创建：~150 混合类型怪物。进入 PlayMode，WASD 控制主角观察追击与挤压。");
    }

    // =========================================================
    //  11. Afterimage 残影渐消演示场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/11 - Afterimage 残影渐消")]
    public static void BuildAfterimageScene()
    {
        var scene = CreateCleanScene("AfterimageDemo");

        var cam = CreateCamera(scene, 6f);
        cam.backgroundColor = new Color(0.06f, 0.07f, 0.10f, 1f);

        // 移动的精灵（黄色方块 + 发射器）
        var moverGo = new GameObject("Mover");
        SceneManager.MoveGameObjectToScene(moverGo, scene);
        moverGo.transform.position = Vector3.zero;
        moverGo.transform.localScale = Vector3.one * 1.2f;
        var sr = moverGo.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateColorSprite("AfterimageMover", new Color(1f, 0.85f, 0.3f));
        sr.sortingOrder = 10;
        var emitter = moverGo.AddComponent<AfterimageEmitter>();
        emitter.source = sr;

        // 演示控制器（OnGUI 实时调参）
        var ctrlGo = new GameObject("AfterimageDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<AfterimageDemoController>();
        ctrl.emitter = emitter;
        ctrl.mover = moverGo.transform;

        CreateInfoText(scene,
            "Afterimage 残影渐消：黄色方块自动来回巡逻并在身后留下逐渐淡出的残影。" +
            "WASD 可手动移动；OnGUI 滑条实时调喷发距离/寿命/透明度/染色强度，" +
            "可切 Alpha/Additive，按钮手动冲刺喷发。");

        FinishScene(scene, "AfterimageDemo");
        Debug.Log("AfterimageDemo 场景已创建：进入 PlayMode 观察残影渐消（WASD 手动移动）。");
    }

    [MenuItem("Tools/UnityScience/Scene Builder/9 - Glass2D 玻璃效果")]
    public static void BuildGlass2DScene()
    {
        var scene = CreateCleanScene("Glass2DDemo");

        // 正交 2D 相机
        var cam = CreateCamera(scene, 6f);
        cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);

        // 彩色背景内容（给玻璃提供可见的折射/模糊对象）
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        Color[] bg =
        {
            new Color(0.9f, 0.3f, 0.3f), new Color(0.3f, 0.8f, 0.4f),
            new Color(0.3f, 0.6f, 0.95f), new Color(0.95f, 0.85f, 0.3f)
        };
        for (int i = 0; i < 8; i++)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            SceneManager.MoveGameObjectToScene(q, scene);
            q.name = $"BG_{i}";
            q.transform.position = new Vector3(-7f + (i % 4) * 4.5f, (i < 4 ? 2.2f : -2.2f), 2f);
            q.transform.localScale = Vector3.one * 2.6f;
            if (litShader != null)
            {
                var m = new Material(litShader);
                m.color = bg[i % 4];
                q.GetComponent<Renderer>().sharedMaterial = m;
            }
        }

        // 玻璃材质（单材质，逐物体 MPB 区分预设）
        var glassShader = Shader.Find("UnityScience/Glass2D");
        Material glassMat = null;
        if (glassShader != null)
            glassMat = new Material(glassShader) { name = "Glass2D" };
        else
            Debug.LogWarning("[SceneBuilder] 找不到 Shader UnityScience/Glass2D，玻璃将使用默认材质。");

        // 示例裂纹贴图（碎裂预设用；RG=局部法线，B=裂纹遮罩）
        var crackTex = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/UnityScience/Features/Glass2D/Runtime/Textures/Glass2DCrack_Sample.png");

        // 四块预设玻璃
        var presets = new (string name, System.Action<Glass2DSurface> cfg, float x)[]
        {
            ("Frosted", s => { s.frostStrength = 0.9f; s.tint = new Color(0.95f, 0.97f, 1f, 0.55f);
                               s.edgeGlowWidth = 0.06f; s.edgeGlowIntensity = 0.4f; }, -6f),
            ("Clear",   s => { s.distortStrength = 12f; s.flowSpeed = new Vector2(0.02f, 0.015f);
                               s.tint = new Color(1f, 1f, 1f, 0.35f); s.edgeGlowWidth = 0.05f;
                               s.edgeGlowIntensity = 0.8f; s.glossWidth = 0.04f; s.glossSpeed = 0.15f; }, -2f),
            ("Tinted",  s => { s.frostStrength = 0.25f; s.tint = new Color(0.2f, 0.75f, 0.85f, 0.6f);
                               s.edgeGlowColor = new Color(0.6f, 1f, 1f, 1f); s.edgeGlowWidth = 0.05f;
                               s.edgeGlowIntensity = 0.5f; }, 2f),
            ("Cracked", s => { s.frostStrength = 0.1f; s.tint = new Color(0.9f, 0.92f, 0.95f, 0.5f);
                               s.crackIntensity = 0.8f; s.crackDistort = 8f; s.crackMap = crackTex;
                               s.edgeGlowWidth = 0.04f; s.edgeGlowIntensity = 0.3f; }, 6f),
        };

        Glass2DSurface first = null;
        foreach (var p in presets)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            SceneManager.MoveGameObjectToScene(quad, scene);
            quad.name = $"Glass_{p.name}";
            quad.transform.position = new Vector3(p.x, 0f, 0f);
            quad.transform.localScale = new Vector3(3.6f, 5f, 1f);
            if (glassMat != null) quad.GetComponent<Renderer>().sharedMaterial = glassMat;
            var s = quad.AddComponent<Glass2DSurface>();
            p.cfg(s);
            s.Apply();
            if (first == null) first = s;
        }

        // 演示控制器（控制第一块玻璃）
        var ctrlGo = new GameObject("Glass2DDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<Glass2DDemoController>();
        ctrl.surface = first;

        CreateInfoText(scene,
            "Glass2D 演示：需在 UniversalRendererData 上 Add Renderer Feature → Glass2DRendererFeature。" +
            "左起 毛玻璃/清玻璃/彩色/碎裂；碎裂需在 Inspector 给 Crack Map 指定裂纹贴图。");

        WarnIfGlass2DRendererFeatureMissing();
        FinishScene(scene, "Glass2DDemo");
    }

    private static void WarnIfGlass2DRendererFeatureMissing()
    {
        if (IsRendererFeatureRegistered("Glass2DRendererFeature")) return;

        EditorUtility.DisplayDialog(
            "Glass2D 需要 RendererFeature 注册",
            "Glass2DDemo 场景已创建，但当前项目的 URP RendererData 上未检测到 Glass2DRendererFeature。\n\n" +
            "缺失 Feature 时不会抓屏，玻璃将显示为空/默认色。\n\n" +
            "请在 Project 中定位 UniversalRendererData 资产 → Inspector → Add Renderer Feature → Glass2D Renderer Feature。",
            "好的");
        Debug.LogWarning("[SceneBuilder] Glass2DDemo 缺少 Glass2DRendererFeature 注册，玻璃不会显示。请在 URP RendererData 上 Add Renderer Feature。");
    }

    private static void WarnIfRainWeatherRendererFeatureMissing()
    {
        if (IsRendererFeatureRegistered("RainWeatherRendererFeature")) return;

        EditorUtility.DisplayDialog(
            "RainWeather 需要 RendererFeature 注册",
            "RainWeatherDemo 场景已创建，但当前项目的 URP RendererData 上未检测到 RainWeatherRendererFeature。\n\n" +
            "缺失 Feature 时全屏雨效（雨丝/水珠/折射/压暗/雷电）不会显示。\n\n" +
            "请在 Project 中定位 UniversalRendererData 资产 → Inspector → Add Renderer Feature → RainWeather Renderer Feature。",
            "好的");
        Debug.LogWarning("[SceneBuilder] RainWeatherDemo 缺少 RainWeatherRendererFeature 注册，全屏雨效不会显示。请在 URP RendererData 上 Add Renderer Feature。");
    }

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
    [MenuItem("Tools/UnityScience/Scene Builder/8 - DynamicAvoidance 动态避障")]
    public static void BuildDynamicAvoidanceStress()
    {
        var scene = CreateCleanScene("DynamicAvoidanceDemo");

        // AvoidanceConfig
        var avoidCfg = GetOrCreateAsset<AvoidanceConfig>(ConfigDir, "AvoidanceConfig");
        avoidCfg.maxAgents = 1500;
        EditorUtility.SetDirty(avoidCfg);

        // 摄像机：ortho 25，4:3 视野下半宽 ≈33，仍能覆盖 ±30 的目标
        var cam = CreateCamera(scene, 25f);

        // 主控
        var ctrlGo = new GameObject("DynamicAvoidanceDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<DynamicAvoidanceDemoController>();
        ctrl.Config = avoidCfg;
        ctrl.MainCamera = cam;

        // GameManager 宿主（复用 EntityFramework 实体池 + Sprite Instancing 渲染）
        var entityCfg    = GetOrCreateAsset<EntityConfig>(ConfigDir, "EntityConfig");
        var collisionCfg = GetOrCreateAsset<CollisionConfig>(ConfigDir, "CollisionConfig");
        var renderCfg    = GetOrCreateAsset<RenderConfig>(ConfigDir, "RenderConfig");
        EnsurePlaceholderAtlas(renderCfg);
        var gmGo = new GameObject("GameManager");
        SceneManager.MoveGameObjectToScene(gmGo, scene);
        var gm = gmGo.AddComponent<GameManager>();
        gm.entityConfig    = entityCfg;
        gm.collisionConfig = collisionCfg;
        gm.renderConfig    = renderCfg;
        gm.worldWidth      = 100f;
        gm.worldHeight     = 100f;

        // EntityAgentAdapter：按实体 X 正负二分到 goalId 0/1
        var agentAdapter = gmGo.AddComponent<EntityAgentAdapter>();
        agentAdapter.GameManager     = gm;
        agentAdapter.AgentLayer      = 1;
        agentAdapter.DefaultMaxSpeed = 3f;
        agentAdapter.SplitByX        = true;
        ctrl.AgentAdapter = agentAdapter;

        // DemoSpawner：50 个 agent，中央密集分布，初速 0 让流场带动
        var spawner = gmGo.AddComponent<DemoSpawner>();
        spawner.gameManager     = gm;
        spawner.spawnCount      = 50;
        spawner.spawnAreaWidth  = 12f;
        spawner.spawnAreaHeight = 12f;
        spawner.minSpeed        = 0f;
        spawner.maxSpeed        = 0f;
        spawner.colliderRadius  = 0.3f;
        spawner.defaultLayer    = 1;

        // 10 个静态阻挡：左右各 5 个，中央走廊两侧
        var obsRoot = new GameObject("Obstacles");
        SceneManager.MoveGameObjectToScene(obsRoot, scene);
        var graySprite = GetOrCreateColorSprite("Gray", new Color(0.45f, 0.45f, 0.5f, 1f));

        var centers   = new Vector2[10];
        var halfSizes = new Vector2[10];
        int[] xCols  = { -10, 10 };
        float[] yRows = { -8f, -4f, 0f, 4f, 8f };
        int idx = 0;
        for (int c = 0; c < xCols.Length; c++)
        {
            for (int r = 0; r < yRows.Length; r++)
            {
                float xc = xCols[c];
                float yr = yRows[r];
                centers[idx]   = new Vector2(xc, yr);
                halfSizes[idx] = new Vector2(1f, 1f);
                var box = new GameObject($"Obstacle_{(xc < 0 ? "L" : "R")}{r}");
                SceneManager.MoveGameObjectToScene(box, scene);
                box.transform.SetParent(obsRoot.transform, true);
                box.transform.position   = new Vector3(xc, yr, 0f);
                box.transform.localScale = new Vector3(2f, 2f, 1f); // halfSize*2
                var sr = box.AddComponent<SpriteRenderer>();
                sr.sprite = graySprite;
                idx++;
            }
        }

        // 阻挡 Adapter
        var obsGo = new GameObject("ObstacleAdapter");
        SceneManager.MoveGameObjectToScene(obsGo, scene);
        var obsAdapter = obsGo.AddComponent<SimpleObstacleListAdapter>();
        obsAdapter.Centers   = centers;
        obsAdapter.HalfSizes = halfSizes;
        // 直接绑定 Config：CellsPerChunk/CellSize 永远跟随 AvoidanceConfig，避免漂移
        obsAdapter.Config = avoidCfg;
        ctrl.ObstacleAdapter = obsAdapter;

        // 2 个可见目标：左红 / 右蓝
        var redSprite  = GetOrCreateColorSprite("Red",  new Color(1f, 0.25f, 0.25f, 1f));
        var blueSprite = GetOrCreateColorSprite("Blue", new Color(0.25f, 0.5f, 1f, 1f));

        var goalLeft = new GameObject("Goal_Left");
        SceneManager.MoveGameObjectToScene(goalLeft, scene);
        goalLeft.transform.position   = new Vector3(-30f, 0f, 0f);
        goalLeft.transform.localScale = new Vector3(2f, 2f, 1f);
        goalLeft.AddComponent<SpriteRenderer>().sprite = redSprite;

        var goalRight = new GameObject("Goal_Right");
        SceneManager.MoveGameObjectToScene(goalRight, scene);
        goalRight.transform.position   = new Vector3(30f, 0f, 0f);
        goalRight.transform.localScale = new Vector3(2f, 2f, 1f);
        goalRight.AddComponent<SpriteRenderer>().sprite = blueSprite;

        var goalGo = new GameObject("GoalDispatcher");
        SceneManager.MoveGameObjectToScene(goalGo, scene);
        var goalSrc = goalGo.AddComponent<GoalDispatcher>();
        goalSrc.Goals = new Transform[] { goalLeft.transform, goalRight.transform };
        ctrl.GoalSource = goalSrc;

        // Debug
        var dbgGo = new GameObject("DebugRenderer");
        SceneManager.MoveGameObjectToScene(dbgGo, scene);
        var dbg = dbgGo.AddComponent<DebugRenderer>();
        ctrl.Debugger = dbg;

        SaveAll(avoidCfg, entityCfg, collisionCfg, renderCfg);
        FinishScene(scene, "DynamicAvoidanceDemo");
        Debug.Log("DynamicAvoidanceDemo 场景已创建：10 阻挡 / 50 agent / 2 目标。直接进入 PlayMode 观察。");
    }

    // 创建一张 16x16 纯色 Sprite 资产（缓存到 Configs/Sprites/<name>.asset，避免重建场景丢引用）
    private static Sprite GetOrCreateColorSprite(string colorName, Color color)
    {
        string spritesDir = $"{ConfigDir}/Sprites";
        EnsureDirectory(spritesDir);
        string assetPath = $"{spritesDir}/{colorName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (existing != null) return existing;

        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.name = $"{colorName}Tex";
        var pixels = new Color[16 * 16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
        tex.SetPixels(pixels);
        tex.Apply();
        tex.filterMode = FilterMode.Point;

        var sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        sprite.name = colorName;

        // Texture 作主资产 + Sprite 作子资产；通过 LoadAssetAtPath<Sprite> 可读取
        AssetDatabase.CreateAsset(tex, assetPath);
        AssetDatabase.AddObjectToAsset(sprite, tex);
        AssetDatabase.SaveAssets();
        return sprite;
    }

    // =========================================================
    //  5. FogOfWar SLG 迷雾测试场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/5 - FogOfWar SLG 迷雾")]
    public static void BuildFogOfWarScene()
    {
        var scene = CreateCleanScene("FogOfWarDemo");

        // 1) 前置资源：缺贴图或 Config 就走 FogTextureGenerator 一次性生成
        var cfg = EnsureFogOfWarAssets();
        if (cfg == null)
        {
            FinishScene(scene, "FogOfWarDemo");
            return;
        }

        float worldSize = cfg.gridSize * cfg.cellSize;
        Vector3 mapCenter = new Vector3(
            cfg.gridOrigin.x + worldSize * 0.5f,
            cfg.gridOrigin.y + worldSize * 0.5f,
            0f);

        // 2) 相机：俯视正交，视野略大于地图
        var cam = CreateCamera(scene, worldSize * 0.55f);
        cam.transform.position = new Vector3(mapCenter.x, mapCenter.y, -10f);
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);

        // 3) 棋盘底图（在云下方，证明解锁后能看到地图）
        var groundGo = new GameObject("GroundCheckerboard");
        SceneManager.MoveGameObjectToScene(groundGo, scene);
        groundGo.transform.position = new Vector3(mapCenter.x, mapCenter.y, 0.5f); // 比云远一点（避免 Z 冲突）
        groundGo.transform.localScale = new Vector3(worldSize, worldSize, 1f);
        groundGo.AddComponent<MeshFilter>().sharedMesh = CreateQuadAsset();
        var groundMr = groundGo.AddComponent<MeshRenderer>();
        groundMr.sharedMaterial = GetOrCreateCheckerMaterial(cfg.gridSize);

        // 4) FogOfWarRoot：云 + Manager + Picker
        var fogShader = Shader.Find("UnityScience/FogOfWar");
        if (fogShader == null)
        {
            EditorUtility.DisplayDialog(
                "FogOfWar Shader 缺失",
                "找不到 Shader \"UnityScience/FogOfWar\"。请确认 Features/FogOfWar/Runtime/Shaders/FogOfWar.shader 已被 Unity 导入。",
                "好");
            FinishScene(scene, "FogOfWarDemo");
            return;
        }

        var fogGo = new GameObject("FogOfWarRoot");
        SceneManager.MoveGameObjectToScene(fogGo, scene);
        fogGo.transform.position = new Vector3(mapCenter.x, mapCenter.y, 0f);
        fogGo.transform.localScale = new Vector3(worldSize, worldSize, 1f);
        fogGo.AddComponent<MeshFilter>().sharedMesh = CreateQuadAsset();
        var fogMr = fogGo.AddComponent<MeshRenderer>();
        fogMr.sharedMaterial = GetOrCreateFogMaterial(fogShader, cfg);

        var mgr = fogGo.AddComponent<FogOfWarManager>();
        mgr.config = cfg;
        mgr.fogRenderer = fogMr;

        var picker = fogGo.AddComponent<GridPicker>();
        picker.targetCamera = cam;
        picker.fog = mgr;
        picker.planeZ = 0f;

        // 5) Viewer：跟随揭示的视野单位（黄色方块 + WASD 控制）
        var viewerGo = new GameObject("FogViewer");
        SceneManager.MoveGameObjectToScene(viewerGo, scene);
        // z=-0.1 让方块显示在云之前（云在 z=0）
        viewerGo.transform.position = new Vector3(mapCenter.x, mapCenter.y, -0.1f);
        viewerGo.transform.localScale = new Vector3(cfg.cellSize * 2f, cfg.cellSize * 2f, 1f);
        viewerGo.AddComponent<MeshFilter>().sharedMesh = CreateQuadAsset();
        var viewerMr = viewerGo.AddComponent<MeshRenderer>();
        viewerMr.sharedMaterial = GetOrCreateViewerMarkerMaterial();

        var viewer = viewerGo.AddComponent<FogOfWarViewer>();
        viewer.fog = mgr;
        viewer.visionRadius = cfg.defaultVisionRadius;
        viewer.enableInput = true;
        viewer.moveSpeed = cfg.cellSize * 8f;
        viewer.revealOnEnable = true;

        // 6) 提示文本
        CreateInfoText(scene,
            "[FogOfWar SLG 迷雾]\n" +
            "WASD / 方向键：移动黄色方块，周围视野实时揭示；离开后渐渐回云\n" +
            "左键点击格子：立即解锁 (R=1) + 溶解动画\n" +
            "右键点击格子：选中并闪烁高亮\n" +
            "配置：Assets/UnityScience/Demos/Configs/FogOfWarConfig.asset\n" +
            "贴图：Assets/UnityScience/Features/FogOfWar/Runtime/Textures/");

        SaveAll(cfg);
        FinishScene(scene, "FogOfWarDemo");
        Debug.Log($"[SceneBuilder] FogOfWarDemo 已生成：grid {cfg.gridSize}×{cfg.gridSize}，世界尺寸 {worldSize:F1}×{worldSize:F1}。");
    }

    // 缺资源就调 FogTextureGenerator 生成；返回回填好的 Config（缺失时返回 null 并报错）
    private static FogOfWarConfig EnsureFogOfWarAssets()
    {
        const string cloudPath    = "Assets/UnityScience/Features/FogOfWar/Runtime/Textures/Cloud.png";
        const string dissolvePath = "Assets/UnityScience/Features/FogOfWar/Runtime/Textures/Dissolve.png";
        const string cfgPath      = ConfigDir + "/FogOfWarConfig.asset";

        bool needGen = !System.IO.File.Exists(cloudPath)
                    || !System.IO.File.Exists(dissolvePath)
                    || AssetDatabase.LoadAssetAtPath<FogOfWarConfig>(cfgPath) == null;
        if (needGen)
        {
            FogTextureGenerator.Generate();
        }

        var cfg = AssetDatabase.LoadAssetAtPath<FogOfWarConfig>(cfgPath);
        if (cfg == null || cfg.cloudTex == null || cfg.dissolveTex == null)
        {
            Debug.LogError("[SceneBuilder] 生成 FogOfWar 资源失败；请手动执行 Tools/UnityScience/Fog Texture Generator");
            return null;
        }
        return cfg;
    }

    // 程序化生成 8×8 黑白棋盘材质（URP Unlit），存到 ConfigDir 复用
    private static Material GetOrCreateCheckerMaterial(int gridSize)
    {
        string texPath = $"{ConfigDir}/FogCheckerTex.asset";
        string matPath = $"{ConfigDir}/FogChecker_Mat.mat";

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            tex.name = "FogCheckerTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color[256 * 256];
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    bool dark = (((x / 32) + (y / 32)) & 1) == 0;
                    pixels[y * 256 + x] = dark
                        ? new Color(0.18f, 0.22f, 0.28f, 1f)
                        : new Color(0.32f, 0.36f, 0.42f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            EnsureDirectory(ConfigDir);
            AssetDatabase.CreateAsset(tex, texPath);
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            mat = new Material(shader);
            mat.mainTexture = tex;
            // URP/Unlit 的 tiling = 每格一次 → 让棋盘大小覆盖 gridSize 个 cell
            mat.mainTextureScale = new Vector2(gridSize / 8f, gridSize / 8f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        return mat;
    }

    // FogViewer 黄色标记材质（URP/Unlit 亮黄色），存到 ConfigDir 复用
    private static Material GetOrCreateViewerMarkerMaterial()
    {
        string matPath = $"{ConfigDir}/FogViewerMarker_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            mat = new Material(shader);
            // URP/Unlit 与 Unlit/Color 都支持 _BaseColor / _Color，分别设置一遍兼容
            var yellow = new Color(1f, 0.85f, 0.15f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", yellow);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", yellow);
            EnsureDirectory(ConfigDir);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        return mat;
    }

    // 生成 FogOfWar 主材质（每次重建一份，避免引用同一份导致 _GridParams 在不同 demo 间漂移）
    private static Material GetOrCreateFogMaterial(Shader shader, FogOfWarConfig cfg)
    {
        string matPath = $"{ConfigDir}/FogOfWar_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            EnsureDirectory(ConfigDir);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = shader;
        }
        // 把贴图引用同步到材质（运行时其余参数由 MaterialPropertyBlock 推）
        mat.SetTexture("_CloudTex", cfg.cloudTex);
        mat.SetTexture("_DissolveTex", cfg.dissolveTex);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
