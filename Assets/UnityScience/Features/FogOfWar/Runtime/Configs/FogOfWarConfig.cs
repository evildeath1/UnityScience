using UnityEngine;

/// <summary>
/// SLG 大地图迷雾全局配置，以 ScriptableObject 形式存储。
/// 包含网格、云层、边缘、投影、选中、溶解的所有可调参数。
/// </summary>
[CreateAssetMenu(fileName = "FogOfWarConfig", menuName = "UnityScience/FogOfWar/Config")]
public sealed class FogOfWarConfig : ScriptableObject
{
    /// <summary>
    /// 世界坐标转格子坐标时的对齐方式：
    /// Floor = 向下取整（格子左下角与世界单位锚点对齐）；
    /// Round = 四舍五入（格子中心与世界单位锚点对齐）。
    /// </summary>
    public enum GridAnchor
    {
        Floor = 0,
        Round = 1,
    }

    [Header("网格")]
    [Tooltip("迷雾网格边长（N×N）；Mask 贴图也是这个分辨率，建议 64-256")]
    public int gridSize = 128;

    [Tooltip("单个格子的世界尺寸（米）")]
    public float cellSize = 1f;

    [Tooltip("世界坐标对齐方式：Floor=向下取整 / Round=四舍五入")]
    public GridAnchor gridAnchor = GridAnchor.Floor;

    [Tooltip("网格世界原点（左下角，XY 平面）")]
    public Vector2 gridOrigin = Vector2.zero;

    [Header("云层")]
    [Tooltip("云颜色贴图（程序化生成的灰白色噪声云团）")]
    public Texture2D cloudTex;

    [Tooltip("云体主色（与采样的云贴图相乘）")]
    public Color mainColor = new Color(0.85f, 0.85f, 0.92f, 1f);

    [Tooltip("第一层采样的世界坐标 → uv 缩放（数值越小云越大）；配合 worldSize 让云块占视野 1/2~1 个")]
    public Vector2 cloudTilingA = new Vector2(0.018f, 0.018f);

    [Tooltip("第二层采样的世界坐标 → uv 缩放（与第一层略不同形成层次）")]
    public Vector2 cloudTilingB = new Vector2(0.032f, 0.032f);

    [Tooltip("第一层云的流动速度（uv/秒）")]
    public Vector2 cloudSpeedA = new Vector2(0.025f, 0.012f);

    [Tooltip("第二层云的流动速度（方向略错开但不严格反向，让两层差速漂移）")]
    public Vector2 cloudSpeedB = new Vector2(-0.018f, -0.028f);

    [Header("边缘软化与扰动")]
    [Range(0f, 1f)]
    [Tooltip("边缘平滑过渡宽度（溶解 smoothstep 的总宽度）；越大边缘越柔，越小越锐")]
    public float edgeSoftness = 0.5f;

    [Range(0f, 5f)]
    [Tooltip("用云贴图去色当噪声扰动 mask UV，单位是【格子数】：1=最大 ±0.5 格偏移，让边缘形状不规则。\n值过大会导致点击点与显示区域明显错位，推荐 0.5-1.5")]
    public float edgeDistortStrength = 1.2f;

    [Tooltip("噪声偏移修正：噪声均值 0.5 会引入整体偏移，此值用来抵消。一般保持 (0,0) 即可（shader 内已自动减 0.5）")]
    public Vector2 edgeOffsetXY = Vector2.zero;

    [Header("投影 Pass")]
    [Tooltip("阴影相对云的 UV 偏移（米），制造云体下方的阴影错位")]
    public Vector2 shadowOffset = new Vector2(0.4f, -0.4f);

    [Tooltip("阴影颜色（半透明黑色看起来最自然）")]
    public Color shadowColor = new Color(0f, 0f, 0f, 0.35f);

    [Header("选中闪烁")]
    [Tooltip("选中闪烁频率（rad/s）")]
    public float selectBlinkSpeed = 6f;

    [Tooltip("选中时叠加到云上的高亮颜色（rgb=色相，a=强度）")]
    public Color selectTint = new Color(0.4f, 0.85f, 1f, 0.6f);

    [Header("溶解")]
    [Tooltip("溶解噪声贴图（单通道高对比度噪声）")]
    public Texture2D dissolveTex;

    [Tooltip("解锁到完全可见的过渡时长（秒）；与点击瞬间 R 通道写入完全解耦")]
    public float dissolveDuration = 0.7f;

    [Header("视野跟随")]
    [Tooltip("Viewer 离开后回云的过渡时长（秒）；与 dissolveDuration 独立可调，通常略长于淡入更自然")]
    public float refogDuration = 1.2f;

    [Tooltip("FogOfWarViewer 的默认视野半径（米）；Viewer.visionRadius<=0 时回退到此值")]
    public float defaultVisionRadius = 6f;

    [Tooltip("回云时是否清除 R 通道：false=保留\"已探索\"标记（经典 RTS 灰雾语义）；true=R 完全跟随当前视野，离开即归零")]
    public bool clearUnlockOnRefog = false;
}
