using UnityEngine;

[CreateAssetMenu(fileName = "RenderConfig", menuName = "UnityScience/RenderConfig")]
public class RenderConfig : ScriptableObject
{
    [Header("图集")]
    [Tooltip("精灵图集纹理")]
    public Texture2D spriteAtlas;

    [Tooltip("图集中每个精灵的 UV 偏移和缩放 (x=offsetU, y=offsetV, z=scaleU, w=scaleV)")]
    public Vector4[] spriteUVs;

    [Header("Instancing")]
    [Tooltip("Instancing 使用的材质")]
    public Material instanceMaterial;

    [Tooltip("每批最大实例数（API 限制 1023）")]
    public int maxInstancesPerBatch = 1023;

    [Header("排序")]
    [Tooltip("排序层数量")]
    public int sortingLayerCount = 4;
}
