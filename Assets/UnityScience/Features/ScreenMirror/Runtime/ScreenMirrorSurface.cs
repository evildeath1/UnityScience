using UnityEngine;

/// <summary>
/// 镜面物体组件：挂在带 Renderer 的物体上（任意 mesh 均可）。职责：
/// 1) OnEnable/OnDisable 注册/注销到 ScreenMirrorRegistry，让 RendererFeature 知道是否需要抓屏。
/// 2) 用 MaterialPropertyBlock 驱动逐物体参数，使多面镜子共用同一材质也能各不相同。
/// 配合 UnityScience/ScreenMirror 材质使用；该材质采样全局纹理 _ScreenMirrorTex。
/// 注意：不要求 Renderer 存在也能注册（无 Renderer 时仅跳过 MPB 写入），便于纯逻辑测试。
/// </summary>
public class ScreenMirrorSurface : MonoBehaviour
{
    [Header("屏幕空间映射")]
    [Tooltip("屏幕空间 UV 偏移")]
    public Vector2 uvOffset = Vector2.zero;

    [Range(0f, 1f)]
    [Tooltip("水平镜像插值：0=直采(透视) / 1=左右翻转(镜像)")]
    public float flipBlend = 0f;

    [Header("扭曲（法线流动）")]
    [Tooltip("法线扭曲强度，0 = 纯净镜面")]
    public float distortStrength = 0f;

    [Tooltip("法线贴图流动速度（UV/秒）")]
    public Vector2 flowSpeed = Vector2.zero;

    [Tooltip("流动法线贴图（扭曲源）；留空则不扭曲")]
    public Texture normalMap;

    [Header("着色")]
    [Tooltip("镜面着色 / 不透明度")]
    public Color tint = Color.white;

    // Shader 属性 ID（静态缓存，避免每帧字符串查找）
    private static readonly int IdUVOffset = Shader.PropertyToID("_UVOffset");
    private static readonly int IdFlipBlend = Shader.PropertyToID("_FlipBlend");
    private static readonly int IdDistortStrength = Shader.PropertyToID("_DistortStrength");
    private static readonly int IdFlowSpeed = Shader.PropertyToID("_FlowSpeed");
    private static readonly int IdNormalMap = Shader.PropertyToID("_NormalMap");
    private static readonly int IdTint = Shader.PropertyToID("_Tint");

    private Renderer cachedRenderer;
    private MaterialPropertyBlock mpb;

    private void OnEnable()
    {
        ScreenMirrorRegistry.Register(this);
        Apply();
    }

    private void OnDisable()
    {
        ScreenMirrorRegistry.Unregister(this);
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
        if (cachedRenderer == null) return;          // 无 Renderer（如纯测试对象）跳过
        if (mpb == null) mpb = new MaterialPropertyBlock();

        cachedRenderer.GetPropertyBlock(mpb);
        // 显式包成 Vector4(SetVector 仅接受 Vector4),避免依赖 Vector2→Vector4 隐式转换
        mpb.SetVector(IdUVOffset, new Vector4(uvOffset.x, uvOffset.y, 0f, 0f));
        mpb.SetFloat(IdFlipBlend, flipBlend);
        mpb.SetFloat(IdDistortStrength, distortStrength);
        mpb.SetVector(IdFlowSpeed, new Vector4(flowSpeed.x, flowSpeed.y, 0f, 0f));
        if (normalMap != null) mpb.SetTexture(IdNormalMap, normalMap);
        mpb.SetColor(IdTint, tint);
        cachedRenderer.SetPropertyBlock(mpb);
    }
}
