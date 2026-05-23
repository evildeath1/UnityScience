using UnityEngine;

public class Light2DRenderer
{
    private readonly Light2DData data;
    private readonly Shadow2DSystem shadowSystem;
    private readonly Light2DConfig config;

    private RenderTexture lightRT;
    private RenderTexture blurTempRT;
    private Material lightMaterial;
    private Material shadowMaterial;
    private Material compositeMaterial;
    private Material blurMaterial;
    private Mesh quadMesh;

    private static readonly int LightPosId = Shader.PropertyToID("_LightPos");
    private static readonly int LightColorId = Shader.PropertyToID("_LightColor");
    private static readonly int LightRadiusId = Shader.PropertyToID("_LightRadius");
    private static readonly int LightFalloffId = Shader.PropertyToID("_LightFalloff");
    private static readonly int LightRTId = Shader.PropertyToID("_LightRT");
    private static readonly int BlurOffsetId = Shader.PropertyToID("_BlurOffset");

    private int cachedWidth;
    private int cachedHeight;

    public RenderTexture LightRenderTexture => lightRT;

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
        EnsureRT();
    }

    /// <summary>
    /// 渲染光照和阴影到 lightRT（可在 Update 中调用）
    /// </summary>
    public void RenderLights(Camera camera)
    {
        EnsureRT();

        // Step 1: Clear to ambient color
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = lightRT;
        GL.Clear(true, true, config.ambientColor);

        // Step 2: Set up camera matrices for rendering to RT
        GL.PushMatrix();
        GL.LoadProjectionMatrix(GL.GetGPUProjectionMatrix(camera.projectionMatrix, true));
        Matrix4x4 viewMatrix = camera.worldToCameraMatrix;

        // Step 3: Per-light shadow generation and rendering
        int lightCap = data.LightPositions.Length;
        shadowSystem.PrepareEdges();

        for (int li = 0; li < lightCap; li++)
        {
            if (!data.LightActive[li]) continue;

            Vector2 pos = data.LightPositions[li];
            Color color = data.LightColors[li];
            float radius = data.LightRadii[li];
            float intensity = data.LightIntensities[li];
            float falloff = data.LightFalloffs[li];

            Color premultiplied = new Color(color.r, color.g, color.b, intensity);

            // Draw light quad
            lightMaterial.SetVector(LightPosId, new Vector4(pos.x, pos.y, 0, 0));
            lightMaterial.SetColor(LightColorId, premultiplied);
            lightMaterial.SetFloat(LightRadiusId, radius);
            lightMaterial.SetFloat(LightFalloffId, falloff);

            Matrix4x4 lightWorldMatrix = Matrix4x4.TRS(
                new Vector3(pos.x, pos.y, 0f),
                Quaternion.identity,
                new Vector3(radius * 2f, radius * 2f, 1f)
            );
            lightMaterial.SetPass(0);
            Graphics.DrawMeshNow(quadMesh, viewMatrix * lightWorldMatrix);

            // Generate shadow geometry for THIS light only
            shadowSystem.GenerateForLight(li);

            if (shadowSystem.VertexCount > 0)
            {
                shadowMaterial.SetVector(LightPosId, new Vector4(pos.x, pos.y, 0, 0));
                shadowMaterial.SetColor(LightColorId, premultiplied);
                shadowMaterial.SetFloat(LightRadiusId, radius);
                shadowMaterial.SetFloat(LightFalloffId, falloff);
                shadowMaterial.SetPass(0);
                Graphics.DrawMeshNow(shadowSystem.ShadowMesh, viewMatrix);
            }
        }

        shadowSystem.FinishFrame();
        GL.PopMatrix();

        // Step 4: Optional blur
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

        RenderTexture.active = prev;
        needsComposite = true;
    }

    /// <summary>
    /// 将 lightRT 合成到屏幕（必须在渲染回调中调用，如 OnRenderObject）
    /// </summary>
    public void Composite()
    {
        if (!needsComposite || lightRT == null) return;
        needsComposite = false;

        compositeMaterial.SetTexture(LightRTId, lightRT);
        GL.PushMatrix();
        GL.LoadOrtho();
        compositeMaterial.SetPass(0);
        GL.Begin(GL.QUADS);
        GL.TexCoord2(0, 0); GL.Vertex3(0, 0, 0);
        GL.TexCoord2(1, 0); GL.Vertex3(1, 0, 0);
        GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0);
        GL.TexCoord2(0, 1); GL.Vertex3(0, 1, 0);
        GL.End();
        GL.PopMatrix();
    }

    private bool needsComposite;

    /// <summary>
    /// 兼容旧接口：渲染 + 合成一步完成（仅适用于非 URP 管线）
    /// </summary>
    public void Render(Camera camera)
    {
        RenderLights(camera);
        Composite();
    }

    public void Dispose()
    {
        if (lightRT != null)
        {
            lightRT.Release();
            Object.Destroy(lightRT);
        }
        if (blurTempRT != null)
        {
            blurTempRT.Release();
            Object.Destroy(blurTempRT);
        }
        if (quadMesh != null)
            Object.Destroy(quadMesh);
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

        if (lightRT != null) lightRT.Release();
        if (blurTempRT != null) blurTempRT.Release();

        lightRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        lightRT.filterMode = FilterMode.Bilinear;
        blurTempRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        blurTempRT.filterMode = FilterMode.Bilinear;
        cachedWidth = w;
        cachedHeight = h;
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
