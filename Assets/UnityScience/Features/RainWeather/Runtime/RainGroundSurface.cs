using UnityEngine;

/// <summary>
/// 地面涟漪/积水材质驱动：挂在带 Renderer 的地面 Quad（俯视）上。
/// 用 MaterialPropertyBlock 推地面专属参数（涟漪/湿润），让多块地面共用同一材质也能各异。
/// 雨势强度不在此处理——由 RainWeatherController 用 Shader.SetGlobalFloat("_GlobalRainIntensity", ...) 全局推送。
/// 配合 UnityScience/RainGround 材质使用。
/// </summary>
public class RainGroundSurface : MonoBehaviour
{
    [Tooltip("RainWeatherConfig：复用其地面涟漪默认参数")]
    public RainWeatherConfig config;

    private Renderer cachedRenderer;
    private MaterialPropertyBlock mpb;

    private static readonly int IdRippleTiling = Shader.PropertyToID("_RippleTiling");
    private static readonly int IdRippleSpeed = Shader.PropertyToID("_RippleSpeed");
    private static readonly int IdRippleStrength = Shader.PropertyToID("_RippleStrength");
    private static readonly int IdRippleFreq = Shader.PropertyToID("_RippleFreq");
    private static readonly int IdPuddleTint = Shader.PropertyToID("_PuddleTint");
    private static readonly int IdWetGloss = Shader.PropertyToID("_WetGloss");
    private static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");

    private void OnEnable() => Apply();

    private void OnValidate() => Apply();

    // 每帧把最新 Config 参数推到 MPB，使运行时改 config（涟漪/积水）即时生效；复用成员 mpb，零分配。
    private void LateUpdate() => Apply();

    /// <summary>把当前 Config 参数写入 MaterialPropertyBlock。运行时改参数后调用以刷新。</summary>
    public void Apply()
    {
        if (cachedRenderer == null) cachedRenderer = GetComponent<Renderer>();
        if (cachedRenderer == null || config == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        cachedRenderer.GetPropertyBlock(mpb);
        mpb.SetVector(IdRippleTiling, new Vector4(config.rippleTiling.x, config.rippleTiling.y, 0f, 0f));
        mpb.SetFloat(IdRippleSpeed, config.rippleSpeed);
        mpb.SetFloat(IdRippleStrength, config.rippleStrength);
        mpb.SetFloat(IdRippleFreq, config.rippleFreq);
        mpb.SetColor(IdPuddleTint, config.puddleTint);
        mpb.SetFloat(IdWetGloss, config.wetGloss);
        if (config.noiseTex != null) mpb.SetTexture(IdNoiseTex, config.noiseTex);
        cachedRenderer.SetPropertyBlock(mpb);
    }
}
