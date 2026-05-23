using UnityEngine;
using UnityEngine.Rendering;

public class Light2DRenderer
{
    private readonly Light2DData data;
    private readonly Shadow2DSystem shadowSystem;
    private readonly Light2DConfig config;

    // lightRT：每盏灯的衰减倍率叠加（Blend One One），用于 Composite 阶段 src.rgb *= lightRT.rgb 做 multiplicative 照明。
    // shadowRT：阴影绝对覆盖色（rgb=shadowColor, a=遮罩强度），Composite 阶段 lerp(lit, shadowRT.rgb, shadowRT.a) 替换为绝对色。
    // 两个 RT 分离让阴影色与光照倍率互不污染，多盏灯阴影按 SrcAlpha-OneMinusSrcAlpha 在 shadowRT 上累积。
    private RenderTexture lightRT;
    private RenderTexture shadowRT;
    private RenderTexture blurTempRT;
    private Material lightMaterial;
    private Material shadowMaterial;
    private Material compositeMaterial;
    private Material blurMaterial;
    private Mesh quadMesh;

    // CommandBuffer + PropertyBlock：替代旧的 GL.PushMatrix + Graphics.DrawMeshNow，
    // 让 view/projection 矩阵显式可控，避免 LateUpdate 时 unity_MatrixVP 未定义的隐患；
    // 且由 Unity 内部按平台自动处理 D3D/Metal 的 NDC Y 翻转，无需手动 GetGPUProjectionMatrix。
    private CommandBuffer cmd;
    private MaterialPropertyBlock lightProps;
    private MaterialPropertyBlock shadowProps;

    private static readonly int LightPosId = Shader.PropertyToID("_LightPos");
    private static readonly int LightColorId = Shader.PropertyToID("_LightColor");
    private static readonly int LightRadiusId = Shader.PropertyToID("_LightRadius");
    private static readonly int LightFalloffId = Shader.PropertyToID("_LightFalloff");
    private static readonly int LightRTId = Shader.PropertyToID("_LightRT");
    private static readonly int ShadowRTId = Shader.PropertyToID("_ShadowRT");
    private static readonly int BlurOffsetId = Shader.PropertyToID("_BlurOffset");

    private int cachedWidth;
    private int cachedHeight;

    // 标记 RenderLights 是否在当前帧之后被调用过，未 RenderLights 时 Composite 直接跳过，
    // 避免 mainCamera 暂时 null（场景切换窗口期）下 cameraColor 被乘以上一帧 stale lightRT 的视觉 flash。
    private bool needsComposite;

    public RenderTexture LightRenderTexture => lightRT;
    public RenderTexture ShadowRenderTexture => shadowRT;

    public Light2DRenderer(Light2DData data, Shadow2DSystem shadowSystem, Light2DConfig config,
        Material lightMat, Material shadowMat, Material compositeMat, Material blurMat)
    {
        this.data = data;
        this.shadowSystem = shadowSystem;
        this.config = config;
        this.lightMaterial = lightMat;
        this.shadowMaterial = shadowMat;
        this.compositeMaterial = compositeMat;
        this.blurMaterial = blurMat;

        quadMesh = CreateFullscreenQuad();
        cmd = new CommandBuffer { name = "Light2D Render" };
        lightProps = new MaterialPropertyBlock();
        shadowProps = new MaterialPropertyBlock();
        EnsureRT();
    }

    /// <summary>
    /// 渲染光照（lightRT）与阴影色（shadowRT），由 Light2DManager 在 LateUpdate 调用。
    /// 三阶段：(1) 生成每盏灯的阴影 Mesh（CPU-only）；(2) 对 lightRT 记录所有光源 quad；
    /// (3) 切换到 shadowRT 记录所有 shadow mesh。最后单次 ExecuteCommandBuffer 提交，
    /// 避免 render thread 异步执行跨光修改同一 Mesh 的 race。
    /// </summary>
    public void RenderLights(Camera camera)
    {
        EnsureRT();

        Matrix4x4 viewMatrix = camera.worldToCameraMatrix;
        // D3D / Metal 上渲染到 RT 需要 Y 翻转的投影矩阵；renderIntoTexture=true 让 Unity 替我们做
        Matrix4x4 gpuProjMatrix = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true);

        cmd.Clear();
        cmd.SetViewProjectionMatrices(viewMatrix, gpuProjMatrix);

        int lightCap = data.LightPositions.Length;
        shadowSystem.PrepareEdges();

        // Phase 1: 生成所有 active light 的阴影几何到各自 Mesh
        for (int li = 0; li < lightCap; li++)
        {
            if (!data.LightActive[li]) continue;
            shadowSystem.GenerateForLightIntoOwnMesh(li);
        }
        shadowSystem.FinishFrame();

        // Phase 2: lightRT — 画所有光源 quad（不画 shadow）
        cmd.SetRenderTarget(lightRT);
        cmd.ClearRenderTarget(false, true, config.ambientColor);
        for (int li = 0; li < lightCap; li++)
        {
            if (!data.LightActive[li]) continue;

            Vector2 pos = data.LightPositions[li];
            Color color = data.LightColors[li];
            float radius = data.LightRadii[li];
            float intensity = data.LightIntensities[li];
            float falloff = data.LightFalloffs[li];

            // intensity 烘进 color.a，shader 内 _LightColor.a 就是当前强度
            Color premultiplied = new Color(color.r, color.g, color.b, intensity);
            Vector4 lightPosVec = new Vector4(pos.x, pos.y, 0f, 0f);

            lightProps.Clear();
            lightProps.SetVector(LightPosId, lightPosVec);
            lightProps.SetColor(LightColorId, premultiplied);
            lightProps.SetFloat(LightRadiusId, radius);
            lightProps.SetFloat(LightFalloffId, falloff);

            // 以光源为中心、半径*2 为边长的方块；vertex shader 用 unity_ObjectToWorld
            // 把 [-0.5,0.5] 顶点变换到 world，fragment 用 worldPos 与 _LightPos 算衰减
            Matrix4x4 lightWorldMatrix = Matrix4x4.TRS(
                new Vector3(pos.x, pos.y, 0f),
                Quaternion.identity,
                new Vector3(radius * 2f, radius * 2f, 1f)
            );
            cmd.DrawMesh(quadMesh, lightWorldMatrix, lightMaterial, 0, 0, lightProps);
        }

        // Phase 3: shadowRT — 画所有 shadow mesh（rgb 是 shadowColor，alpha 是遮罩）
        cmd.SetRenderTarget(shadowRT);
        cmd.ClearRenderTarget(false, true, new Color(0f, 0f, 0f, 0f));
        for (int li = 0; li < lightCap; li++)
        {
            if (!data.LightActive[li]) continue;

            Mesh shadowMesh = shadowSystem.GetMeshForLight(li);
            if (shadowMesh == null || shadowMesh.vertexCount == 0) continue;

            Vector2 pos = data.LightPositions[li];
            Color color = data.LightColors[li];
            float radius = data.LightRadii[li];
            float intensity = data.LightIntensities[li];
            float falloff = data.LightFalloffs[li];

            Color premultiplied = new Color(color.r, color.g, color.b, intensity);
            Vector4 lightPosVec = new Vector4(pos.x, pos.y, 0f, 0f);

            shadowProps.Clear();
            shadowProps.SetVector(LightPosId, lightPosVec);
            shadowProps.SetColor(LightColorId, premultiplied);
            shadowProps.SetFloat(LightRadiusId, radius);
            shadowProps.SetFloat(LightFalloffId, falloff);
            // Shadow mesh 顶点已是 world 坐标，model = identity
            cmd.DrawMesh(shadowMesh, Matrix4x4.identity, shadowMaterial, 0, 0, shadowProps);
        }

        // 单次提交：每个 per-light Mesh 一帧只被写一次，render thread 异步执行不会再 race
        Graphics.ExecuteCommandBuffer(cmd);

        // Step 4: Optional blur（独立于 view/proj，Graphics.Blit 全平台一致处理 UV）。
        // 仅对 lightRT 做模糊；shadowRT 不模糊以保留阴影边缘的 alpha 控制。
        if (config.blurQuality != BlurQuality.None)
        {
            int passes = (int)config.blurQuality;
            blurMaterial.SetFloat(BlurOffsetId, config.blurOffset);

            for (int i = 0; i < passes; i++)
            {
                Graphics.Blit(lightRT, blurTempRT, blurMaterial);
                Graphics.Blit(blurTempRT, lightRT);
            }
        }

        needsComposite = true;
    }

    /// <summary>
    /// URP 路径：由 Light2DRenderPass 在 AfterRenderingOpaques 阶段调用。
    /// compositeMaterial 采样 _MainTex(=cameraColor) + _LightRT + _ShadowRT，
    /// fragment 中 lit = src * lightRT.rgb；out = lerp(lit, shadowRT.rgb, shadowRT.a)。
    /// Blit 两次：先合成到 temp，再拷回 cameraColor，保证不在同一 RT 上同时读写。
    /// </summary>
    public void Composite(CommandBuffer externalCmd, RenderTargetIdentifier cameraColor, RenderTargetIdentifier temp)
    {
        if (lightRT == null || shadowRT == null) return;
        if (compositeMaterial == null) return;
        // 仅在本帧确实跑过 RenderLights（即 lightRT/shadowRT 内容为「当前帧」）时合成，
        // 防止 mainCamera 临时 null 导致跳过 RenderLights 后下一帧仍用 stale 内容 flash 错误光照。
        if (!needsComposite) return;
        needsComposite = false;

        compositeMaterial.SetTexture(LightRTId, lightRT);
        compositeMaterial.SetTexture(ShadowRTId, shadowRT);
        externalCmd.Blit(cameraColor, temp, compositeMaterial);
        externalCmd.Blit(temp, cameraColor);
    }

    public void Dispose()
    {
        if (lightRT != null)
        {
            lightRT.Release();
            Object.Destroy(lightRT);
        }
        if (shadowRT != null)
        {
            shadowRT.Release();
            Object.Destroy(shadowRT);
        }
        if (blurTempRT != null)
        {
            blurTempRT.Release();
            Object.Destroy(blurTempRT);
        }
        if (quadMesh != null)
            Object.Destroy(quadMesh);
        if (cmd != null)
        {
            cmd.Release();
            cmd = null;
        }
    }

    private void EnsureRT()
    {
        int scale = (int)config.downscale;
        int w = Screen.width / scale;
        int h = Screen.height / scale;
        if (w < 1) w = 1;
        if (h < 1) h = 1;

        if (lightRT != null && cachedWidth == w && cachedHeight == h)
            return;

        // Release() 仅释放 GPU 资源，C# wrapper 仍存活；Object.Destroy 才彻底回收 native+managed。
        // Resize / downscale 变更累积时若仅 Release 会泄漏 RenderTexture wrapper。
        DestroyRT(ref lightRT);
        DestroyRT(ref shadowRT);
        DestroyRT(ref blurTempRT);

        lightRT = CreateRT(w, h);
        shadowRT = CreateRT(w, h);
        blurTempRT = CreateRT(w, h);
        cachedWidth = w;
        cachedHeight = h;
    }

    private static RenderTexture CreateRT(int w, int h)
    {
        var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Bilinear;
        // 默认 Repeat 在全屏 Blit 中会让 UV 边界 wrap 到对侧像素，造成屏幕边缘 1px 错位。
        rt.wrapMode = TextureWrapMode.Clamp;
        return rt;
    }

    private static void DestroyRT(ref RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release();
        Object.Destroy(rt);
        rt = null;
    }

    private static Mesh CreateFullscreenQuad()
    {
        var mesh = new Mesh();
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(1, 1),
            new Vector2(0, 1)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        return mesh;
    }
}
