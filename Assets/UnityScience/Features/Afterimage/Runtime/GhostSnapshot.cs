using UnityEngine;

/// <summary>
/// 残影混合模式：Alpha=常规半透明淡出；Additive=加色发光淡出。池中据此选用对应共享材质。
/// </summary>
public enum AfterimageBlendMode
{
    Alpha = 0,
    Additive = 1,
}

/// <summary>
/// 单次喷发的外观快照（值类型，避免装箱/分配）。由 <see cref="AfterimageEmitter"/> 从源
/// SpriteRenderer 采集，传给 <see cref="AfterimagePool"/> 生成一个淡出幽灵。
/// </summary>
public struct GhostSnapshot
{
    public Sprite sprite;             // 源当前 sprite（含动画帧）
    public Vector3 position;          // 世界位置
    public Quaternion rotation;       // 世界旋转
    public Vector3 scale;             // 世界缩放（lossyScale）
    public bool flipX;                // 源 flipX
    public bool flipY;                // 源 flipY
    public int sortingLayerID;        // 源排序层
    public int sortingOrder;          // 已加 offset 后的排序序
    public Color baseColor;           // 源颜色（RGB 保留；A 由淡出覆盖）
    public float lifetime;            // 存活秒数
    public float startAlpha;          // 起始透明度
    public Color tintColor;           // 染色色
    public float tintStrength;        // 染色强度 0..1
    public AfterimageBlendMode blendMode;
    public AnimationCurve fadeCurve;  // 透明度随归一化寿命曲线（引用，不复制）
}
