using UnityEngine;

/// <summary>
/// 怪物渲染：池化 SpriteRenderer。初始化时一次性预实例化 capacity 个 SpriteRenderer GameObject，
/// 每帧从 <see cref="SwarmManager"/> 同步存活怪物的位置并按类型上色；空闲槽位 enabled=false。
/// 运行时零分配、与渲染管线无关（URP 2D / 内置皆可）、WebGL 兼容。
/// 数量更大时可改用 Graphics.DrawMeshInstanced；本演示规模（~100-300）池化已足够。
/// </summary>
public class SwarmRenderer
{
    private readonly SpriteRenderer[] pool;
    private readonly Color[] typeColors;

    public SwarmRenderer(int capacity, Transform parent, Sprite sprite, Color[] typeColors)
    {
        this.typeColors = typeColors;
        if (sprite == null) sprite = CreateCircleSprite();

        var root = new GameObject("SwarmRenderPool").transform;
        root.SetParent(parent, false);

        // 缩放不在此统一设置——每只怪物体积可不同，由 Sync() 按各自半径逐帧设置 localScale
        pool = new SpriteRenderer[capacity];
        for (int i = 0; i < capacity; i++)
        {
            var go = new GameObject("Monster");
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.enabled = false;
            pool[i] = sr;
        }
    }

    public void Sync(SwarmManager mgr)
    {
        int n = Mathf.Min(pool.Length, mgr.Capacity);
        for (int i = 0; i < n; i++)
        {
            var sr = pool[i];
            if (mgr.IsAlive(i))
            {
                Vector2 p = mgr.GetPosition(i);
                sr.transform.position = new Vector3(p.x, p.y, 0f);
                // 逐帧按各自半径设置缩放（sprite 约定 1 世界单位 → localScale=直径）；
                // 每帧设置以正确处理"重生怪群"复用槽位时的尺寸变化
                sr.transform.localScale = Vector3.one * (mgr.GetRadius(i) * 2f);
                int ti = (int)mgr.GetArchetype(i);
                sr.color = (typeColors != null && ti < typeColors.Length) ? typeColors[ti] : Color.white;
                if (!sr.enabled) sr.enabled = true;
            }
            else if (sr.enabled)
            {
                sr.enabled = false;
            }
        }
    }

    /// <summary>程序化生成一张圆形 sprite（32×32 @32ppu → 1 世界单位直径），作怪物默认外观。</summary>
    private static Sprite CreateCircleSprite()
    {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SwarmCircle" };
        float r = size * 0.5f;
        float innerSq = (r - 0.5f) * (r - 0.5f);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r;
                float dy = y + 0.5f - r;
                bool inside = dx * dx + dy * dy <= innerSq;
                px[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
