using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 残影幽灵池：懒加载自建单例（场景内）。预实例化一批幽灵 SpriteRenderer 与空闲栈，
/// 共享 Alpha / Additive 两个材质实例。每帧推进活跃幽灵年龄并按淡出曲线写 color.a，到期回池。
/// 运行时零分配（除首次预分配）、管线无关、WebGL 兼容。
/// </summary>
public class AfterimagePool : MonoBehaviour
{
    /// <summary>默认池容量（最大同时存在的幽灵数）。</summary>
    public const int DefaultCapacity = 256;

    private static AfterimagePool instance;

    /// <summary>懒加载单例：首次访问时自动创建隐藏 GameObject；场景卸载/退出播放随之销毁。</summary>
    public static AfterimagePool Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("~AfterimagePool");
                // 仅 HideInHierarchy（不含 DontSave）：保持隐藏，但作为普通运行时对象在退出播放时随场景重载被销毁，
                // 触发 OnDestroy 释放共享材质。若用 HideAndDontSave，DontSave 会让本对象及 Ghost 子物体退出播放后残留为孤儿，
                // 而其引用的运行时材质已被销毁 → 渲染成品红错误色（紫色残影永不消失）。
                go.hideFlags = HideFlags.HideInHierarchy;
                instance = go.AddComponent<AfterimagePool>();
                instance.Init(DefaultCapacity);
            }
            return instance;
        }
    }

    // SoA 幽灵状态
    private SpriteRenderer[] ghosts;
    private float[] ages;
    private float[] lifetimes;
    private float[] startAlphas;
    private Color[] baseColors;
    private AnimationCurve[] fadeCurves;
    private bool[] active;
    private int[] spawnSeq;   // 喷发序号，越小越老（用于池满回收最老）
    private int seqCounter;
    private int[] freeStack;
    private int freeTop;

    private Material alphaMat;
    private Material additiveMat;
    private MaterialPropertyBlock mpb;

    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
    private static readonly int TintStrengthId = Shader.PropertyToID("_TintStrength");

    private void Init(int capacity)
    {
        capacity = Mathf.Max(1, capacity);

        var shader = Shader.Find("UnityScience/Afterimage");
        if (shader == null)
            Debug.LogWarning("[AfterimagePool] 找不到 Shader UnityScience/Afterimage，残影将退化为默认 sprite 材质。");

        alphaMat = CreateMat(shader, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, "AfterimageAlpha");
        additiveMat = CreateMat(shader, BlendMode.SrcAlpha, BlendMode.One, "AfterimageAdditive");
        mpb = new MaterialPropertyBlock();

        ghosts = new SpriteRenderer[capacity];
        ages = new float[capacity];
        lifetimes = new float[capacity];
        startAlphas = new float[capacity];
        baseColors = new Color[capacity];
        fadeCurves = new AnimationCurve[capacity];
        active = new bool[capacity];
        spawnSeq = new int[capacity];
        freeStack = new int[capacity];
        freeTop = capacity;

        for (int i = 0; i < capacity; i++)
        {
            var go = new GameObject("Ghost");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.enabled = false;
            ghosts[i] = sr;
            freeStack[i] = capacity - 1 - i; // 让栈顶先弹出索引 0
        }
    }

    private static Material CreateMat(Shader shader, BlendMode src, BlendMode dst, string name)
    {
        var s = shader != null ? shader : Shader.Find("Sprites/Default");
        var m = new Material(s) { name = name };
        if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)src);
        if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)dst);
        return m;
    }

    /// <summary>生成一个幽灵；池满则回收最老的活跃幽灵。sprite 为空直接忽略。</summary>
    public void Spawn(in GhostSnapshot snap)
    {
        if (snap.sprite == null) return;

        int idx;
        if (freeTop > 0)
            idx = freeStack[--freeTop];
        else
        {
            idx = OldestActiveIndex();
            if (idx < 0) return;
        }

        var sr = ghosts[idx];
        sr.sprite = snap.sprite;
        sr.flipX = snap.flipX;
        sr.flipY = snap.flipY;
        sr.sortingLayerID = snap.sortingLayerID;
        sr.sortingOrder = snap.sortingOrder;
        sr.sharedMaterial = snap.blendMode == AfterimageBlendMode.Additive ? additiveMat : alphaMat;

        var t = sr.transform;
        t.position = snap.position;
        t.rotation = snap.rotation;
        t.localScale = snap.scale;

        // 染色经 MPB 设一次（生命周期内不变）
        sr.GetPropertyBlock(mpb);
        mpb.SetColor(TintColorId, snap.tintColor);
        mpb.SetFloat(TintStrengthId, snap.tintStrength);
        sr.SetPropertyBlock(mpb);

        ages[idx] = 0f;
        lifetimes[idx] = snap.lifetime;
        startAlphas[idx] = snap.startAlpha;
        baseColors[idx] = snap.baseColor;
        fadeCurves[idx] = snap.fadeCurve;
        active[idx] = true;
        spawnSeq[idx] = seqCounter++;

        WriteFadedColor(idx);   // age=0 起始色
        sr.enabled = true;
    }

    private int OldestActiveIndex()
    {
        int best = -1, bestSeq = int.MaxValue;
        for (int i = 0; i < active.Length; i++)
            if (active[i] && spawnSeq[i] < bestSeq) { bestSeq = spawnSeq[i]; best = i; }
        return best;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < ghosts.Length; i++)
        {
            if (!active[i]) continue;
            ages[i] += dt;
            if (ages[i] >= lifetimes[i]) { Recycle(i); continue; }

            WriteFadedColor(i);
        }
    }

    /// <summary>按当前年龄计算淡出透明度并写入幽灵颜色（RGB 保留源色，A 由淡出曲线决定）。每帧零分配。</summary>
    private void WriteFadedColor(int idx)
    {
        float a = AfterimageUtil.FadedAlpha(ages[idx], lifetimes[idx], startAlphas[idx], fadeCurves[idx]);
        var c = baseColors[idx];
        ghosts[idx].color = new Color(c.r, c.g, c.b, a);
    }

    private void Recycle(int idx)
    {
        active[idx] = false;
        var sr = ghosts[idx];
        sr.enabled = false;
        sr.sprite = null;
        fadeCurves[idx] = null;
        if (freeTop < freeStack.Length) freeStack[freeTop++] = idx;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (alphaMat != null) Destroy(alphaMat);
        if (additiveMat != null) Destroy(additiveMat);
    }
}
