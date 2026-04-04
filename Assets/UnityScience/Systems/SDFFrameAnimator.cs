using UnityEngine;

[RequireComponent(typeof(MeshRenderer))]
public class SDFFrameAnimator : MonoBehaviour
{
    public SDFFrameData data;
    public bool loop = true;
    public bool playOnAwake = true;

    [Header("SDF Settings")]
    [Range(0f, 1f)]
    public float sdfThreshold = 0.5f;
    [Range(0f, 0.2f)]
    public float sdfSoftness = 0.02f;

    private float _currentTime;
    private bool _isPlaying;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _mpb;

    private static readonly int FrameA_UVId = Shader.PropertyToID("_FrameA_UVOffsetScale");
    private static readonly int FrameB_UVId = Shader.PropertyToID("_FrameB_UVOffsetScale");
    private static readonly int FrameLerpId = Shader.PropertyToID("_FrameLerp");
    private static readonly int SDFThresholdId = Shader.PropertyToID("_SDFThreshold");
    private static readonly int SDFSoftnessId = Shader.PropertyToID("_SDFSoftness");

    public bool IsPlaying => _isPlaying;
    public float CurrentTime => _currentTime;

    public float NormalizedTime
    {
        get
        {
            if (data == null || data.frameCount <= 1 || data.fps <= 0f) return 0f;
            float duration = (data.frameCount - 1) / data.fps;
            return duration > 0f ? Mathf.Clamp01(_currentTime / duration) : 0f;
        }
    }

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _mpb = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (playOnAwake) Play();
    }

    public void Play()
    {
        _currentTime = 0f;
        _isPlaying = true;
    }

    public void Stop()
    {
        _isPlaying = false;
        _currentTime = 0f;
    }

    public void Pause()
    {
        _isPlaying = false;
    }

    public void SetNormalizedTime(float t)
    {
        if (data == null || data.frameCount <= 1 || data.fps <= 0f) return;
        float duration = (data.frameCount - 1) / data.fps;
        _currentTime = Mathf.Clamp01(t) * duration;
    }

    public void Tick(float deltaTime)
    {
        if (!_isPlaying || data == null) return;

        _currentTime += deltaTime;

        float duration = (data.frameCount - 1) / data.fps;
        if (loop && duration > 0f)
        {
            _currentTime %= duration;
        }
        else if (_currentTime >= duration)
        {
            _currentTime = duration;
            _isPlaying = false;
        }
    }

    private void Update()
    {
        Tick(Time.deltaTime);
        ApplyMaterialProperties();
    }

    public void ApplyMaterialProperties()
    {
        if (_renderer == null || data == null || data.frameUVs == null) return;

        data.GetFrameInterpolation(_currentTime, loop, out int frameA, out int frameB, out float t);

        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(FrameA_UVId, data.frameUVs[frameA]);
        _mpb.SetVector(FrameB_UVId, data.frameUVs[frameB]);
        _mpb.SetFloat(FrameLerpId, t);
        _mpb.SetFloat(SDFThresholdId, sdfThreshold);
        _mpb.SetFloat(SDFSoftnessId, sdfSoftness);
        _renderer.SetPropertyBlock(_mpb);
    }
}
