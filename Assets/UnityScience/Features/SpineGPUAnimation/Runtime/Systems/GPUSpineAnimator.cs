using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GPUSpineAnimator : MonoBehaviour
{
    public GPUAnimationData animData;

    // Current animation state
    private GPUAnimClipInfo _currentClip;
    private float _currentTime;
    private bool _currentLoop;

    // Blend state (previous animation fading out)
    private GPUAnimClipInfo _blendClip;
    private float _blendTime;
    private bool _blendLoop;
    private float _blendWeight;
    private float _fadeDuration;

    // Cached texture for CPU bone reads
    private Texture2D _animTexture;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _mpb;

    private static readonly int AnimParamsId = Shader.PropertyToID("_AnimParams");
    private static readonly int BlendParamsId = Shader.PropertyToID("_BlendParams");
    private static readonly int BlendWeightId = Shader.PropertyToID("_BlendWeight");

    public string CurrentClipName => _currentClip.name;
    public float NormalizedTime => _currentClip.duration > 0f
        ? Mathf.Clamp01(_currentTime / _currentClip.duration)
        : 0f;
    public float BlendWeight => _blendWeight;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _mpb = new MaterialPropertyBlock();
    }

    public void Play(string clipName, bool loop = true)
    {
        if (animData == null || !animData.TryGetClip(clipName, out var clip)) return;
        _currentClip = clip;
        _currentTime = 0f;
        _currentLoop = loop;
        _blendWeight = 0f;
        _fadeDuration = 0f;
    }

    public void CrossFade(string clipName, float fadeDuration = 0.2f)
    {
        if (animData == null || !animData.TryGetClip(clipName, out var clip)) return;

        // Move current → blend (the animation fading out)
        _blendClip = _currentClip;
        _blendTime = _currentTime;
        _blendLoop = _currentLoop;

        // New clip becomes current
        _currentClip = clip;
        _currentTime = 0f;
        _currentLoop = clip.loop;

        _blendWeight = 1f;
        _fadeDuration = Mathf.Max(fadeDuration, 0.001f);
    }

    public void Tick(float deltaTime)
    {
        // Advance current animation
        _currentTime += deltaTime;
        if (_currentLoop && _currentClip.duration > 0f)
            _currentTime %= _currentClip.duration;
        else if (_currentTime > _currentClip.duration)
            _currentTime = _currentClip.duration;

        // Advance blend
        if (_blendWeight > 0f)
        {
            _blendTime += deltaTime;
            if (_blendLoop && _blendClip.duration > 0f)
                _blendTime %= _blendClip.duration;
            else if (_blendTime > _blendClip.duration)
                _blendTime = _blendClip.duration;

            _blendWeight -= deltaTime / _fadeDuration;
            if (_blendWeight <= 0f)
                _blendWeight = 0f;
        }
    }

    private void Update()
    {
        Tick(Time.deltaTime);
        ApplyMaterialProperties();
    }

    public Vector4 GetAnimParams()
    {
        float norm = _currentClip.duration > 0f
            ? Mathf.Clamp01(_currentTime / _currentClip.duration)
            : 0f;
        return new Vector4(_currentClip.startFrame, _currentClip.frameCount, norm, 0f);
    }

    public Vector4 GetBlendParams()
    {
        float norm = _blendClip.duration > 0f
            ? Mathf.Clamp01(_blendTime / _blendClip.duration)
            : 0f;
        return new Vector4(_blendClip.startFrame, _blendClip.frameCount, norm, 0f);
    }

    private void ApplyMaterialProperties()
    {
        if (_renderer == null) return;
        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(AnimParamsId, GetAnimParams());
        _mpb.SetVector(BlendParamsId, GetBlendParams());
        _mpb.SetFloat(BlendWeightId, _blendWeight);
        _renderer.SetPropertyBlock(_mpb);
    }

    /// <summary>
    /// Get current world-space bone matrix (CPU-side, reads texture).
    /// Requires animation texture to be readable.
    /// </summary>
    public Matrix4x4 GetBoneMatrix(string boneName)
    {
        if (animData == null || _renderer == null) return Matrix4x4.identity;
        int boneIdx = animData.GetBoneIndex(boneName);
        if (boneIdx < 0) return Matrix4x4.identity;

        if (_animTexture == null)
        {
            _renderer.GetPropertyBlock(_mpb);
            _animTexture = _mpb.GetTexture(Shader.PropertyToID("_AnimTex")) as Texture2D;
            if (_animTexture == null && _renderer.sharedMaterial != null)
                _animTexture = _renderer.sharedMaterial.GetTexture("_AnimTex") as Texture2D;
        }
        if (_animTexture == null) return Matrix4x4.identity;

        // Calculate frame row
        Vector4 anim = GetAnimParams();
        int frameRow = Mathf.RoundToInt(anim.x + anim.z * Mathf.Max(0, anim.y - 1));

        // Sample pixels
        Color px0 = _animTexture.GetPixel(boneIdx * 2, frameRow);
        Color px1 = _animTexture.GetPixel(boneIdx * 2 + 1, frameRow);

        // Relative 2D affine → 4x4
        Matrix4x4 relative = Matrix4x4.identity;
        relative.m00 = px0.r; // a
        relative.m01 = px0.g; // b
        relative.m10 = px0.b; // c
        relative.m11 = px0.a; // d
        relative.m03 = px1.r; // tx
        relative.m13 = px1.g; // ty

        // World = relative * setup
        Matrix4x4 setup = animData.setupBoneMatrices[boneIdx];
        return relative * setup;
    }
}
