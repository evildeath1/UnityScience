using UnityEngine;

/// <summary>
/// 玻璃表面组件：挂在带 Renderer 的世界空间物体上（Sprite/Mesh 均可）。职责：
/// 1) OnEnable/OnDisable 注册/注销到 Glass2DRegistry，让 RendererFeature 知道是否需要抓屏。
/// 2) 用 MaterialPropertyBlock 驱动逐物体参数，使多块玻璃共用同一材质也能各不相同。
/// 配合 UnityScience/Glass2D 材质使用；该材质采样全局纹理 _Glass2DTex / _Glass2DBlurTex。
/// 注意：无 Renderer 也能注册（仅跳过 MPB 写入），便于纯逻辑测试。
/// </summary>
public class Glass2DSurface : MonoBehaviour
{
    [Header("毛玻璃")]
    [Range(0f, 1f)]
    [Tooltip("锐↔模糊插值：0=清透 / 1=全模糊（毛玻璃）")]
    public float frostStrength = 0f;

    [Header("折射（法线流动）")]
    [Tooltip("法线折射扭曲强度，0 = 无折射")]
    public float distortStrength = 0f;
    [Tooltip("法线贴图流动速度（UV/秒）")]
    public Vector2 flowSpeed = Vector2.zero;
    [Tooltip("折射法线贴图（留空则不折射）")]
    public Texture normalMap;
    [Tooltip("法线 UV 平铺")]
    public Vector2 normalTiling = Vector2.one;

    [Header("着色")]
    [Tooltip("染色 + 整体不透明度（A 通道）")]
    public Color tint = Color.white;

    [Header("边缘高光")]
    [Tooltip("边缘高光颜色")]
    public Color edgeGlowColor = Color.white;
    [Range(0f, 0.5f)]
    [Tooltip("边缘高光宽度（UV 到边距离阈值；0=关闭）")]
    public float edgeGlowWidth = 0f;
    [Tooltip("边缘高光强度")]
    public float edgeGlowIntensity = 0f;

    [Header("反光条")]
    [Tooltip("斜向反光条颜色")]
    public Color glossColor = Color.white;
    [Tooltip("反光条宽度（0=关闭）")]
    public float glossWidth = 0f;
    [Tooltip("反光条流动速度")]
    public float glossSpeed = 0f;

    [Header("裂纹")]
    [Tooltip("裂纹贴图（RG=裂纹局部法线，B=裂纹亮度遮罩；留空=无裂纹）")]
    public Texture crackMap;
    [Range(0f, 1f)]
    [Tooltip("裂纹强度（运行时可调，越打越碎）")]
    public float crackIntensity = 0f;
    [Tooltip("裂纹处额外折射扭曲")]
    public float crackDistort = 0f;
    [Tooltip("裂纹亮线颜色")]
    public Color crackTint = Color.white;

    // Shader 属性 ID（静态缓存，避免每帧字符串查找）
    private static readonly int IdFrostStrength = Shader.PropertyToID("_FrostStrength");
    private static readonly int IdDistortStrength = Shader.PropertyToID("_DistortStrength");
    private static readonly int IdFlowSpeed = Shader.PropertyToID("_FlowSpeed");
    private static readonly int IdNormalMap = Shader.PropertyToID("_NormalMap");
    private static readonly int IdNormalTiling = Shader.PropertyToID("_NormalTiling");
    private static readonly int IdTint = Shader.PropertyToID("_Tint");
    private static readonly int IdEdgeGlowColor = Shader.PropertyToID("_EdgeGlowColor");
    private static readonly int IdEdgeGlowWidth = Shader.PropertyToID("_EdgeGlowWidth");
    private static readonly int IdEdgeGlowIntensity = Shader.PropertyToID("_EdgeGlowIntensity");
    private static readonly int IdGlossColor = Shader.PropertyToID("_GlossColor");
    private static readonly int IdGlossWidth = Shader.PropertyToID("_GlossWidth");
    private static readonly int IdGlossSpeed = Shader.PropertyToID("_GlossSpeed");
    private static readonly int IdCrackMap = Shader.PropertyToID("_CrackMap");
    private static readonly int IdCrackIntensity = Shader.PropertyToID("_CrackIntensity");
    private static readonly int IdCrackDistort = Shader.PropertyToID("_CrackDistort");
    private static readonly int IdCrackTint = Shader.PropertyToID("_CrackTint");

    private Renderer cachedRenderer;
    private MaterialPropertyBlock mpb;

    private void OnEnable()
    {
        Glass2DRegistry.Register(this);
        Apply();
    }

    private void OnDisable()
    {
        Glass2DRegistry.Unregister(this);
    }

    private void OnValidate()
    {
        // 编辑器下调参实时生效
        Apply();
    }

    /// <summary>把当前参数写入 MaterialPropertyBlock。运行时改参数后调用以刷新。</summary>
    public void Apply()
    {
        if (cachedRenderer == null) cachedRenderer = GetComponent<Renderer>();
        if (cachedRenderer == null) return;          // 无 Renderer（纯测试对象）跳过
        if (mpb == null) mpb = new MaterialPropertyBlock();

        cachedRenderer.GetPropertyBlock(mpb);
        mpb.SetFloat(IdFrostStrength, frostStrength);
        mpb.SetFloat(IdDistortStrength, distortStrength);
        mpb.SetVector(IdFlowSpeed, new Vector4(flowSpeed.x, flowSpeed.y, 0f, 0f));
        if (normalMap != null) mpb.SetTexture(IdNormalMap, normalMap);
        mpb.SetVector(IdNormalTiling, new Vector4(normalTiling.x, normalTiling.y, 0f, 0f));
        mpb.SetColor(IdTint, tint);
        mpb.SetColor(IdEdgeGlowColor, edgeGlowColor);
        mpb.SetFloat(IdEdgeGlowWidth, edgeGlowWidth);
        mpb.SetFloat(IdEdgeGlowIntensity, edgeGlowIntensity);
        mpb.SetColor(IdGlossColor, glossColor);
        mpb.SetFloat(IdGlossWidth, glossWidth);
        mpb.SetFloat(IdGlossSpeed, glossSpeed);
        if (crackMap != null) mpb.SetTexture(IdCrackMap, crackMap);
        mpb.SetFloat(IdCrackIntensity, crackIntensity);
        mpb.SetFloat(IdCrackDistort, crackDistort);
        mpb.SetColor(IdCrackTint, crackTint);
        cachedRenderer.SetPropertyBlock(mpb);
    }
}
