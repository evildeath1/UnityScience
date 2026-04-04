using UnityEngine;

[CreateAssetMenu(fileName = "SDFFrameData", menuName = "UnityScience/SDFFrameData")]
public class SDFFrameData : ScriptableObject
{
    [Tooltip("Total number of frames in the animation")]
    public int frameCount;

    [Tooltip("Playback frames per second")]
    public float fps = 30f;

    [Tooltip("UV offset/scale for each frame (x=offsetU, y=offsetV, z=scaleU, w=scaleV)")]
    public Vector4[] frameUVs;

    [Tooltip("Max distance in pixels used when generating SDF (for shader reconstruction)")]
    public float sdfMaxDistance = 16f;

    /// <summary>
    /// Total duration in seconds. Looping uses frameCount/fps (last frame blends back to first),
    /// non-looping uses (frameCount-1)/fps (stops at last frame).
    /// </summary>
    public float GetDuration(bool loop)
    {
        if (frameCount <= 1 || fps <= 0f) return 0f;
        return loop ? frameCount / fps : (frameCount - 1) / fps;
    }

    public void GetFrameInterpolation(float time, bool loop, out int frameA, out int frameB, out float t)
    {
        if (frameCount <= 1 || fps <= 0f)
        {
            frameA = 0;
            frameB = 0;
            t = 0f;
            return;
        }

        float duration = GetDuration(loop);
        if (loop && duration > 0f)
            time %= duration;
        else
            time = Mathf.Clamp(time, 0f, duration);

        float frameFloat = time * fps;
        frameA = Mathf.FloorToInt(frameFloat);
        t = frameFloat - frameA;

        if (loop)
        {
            frameA %= frameCount;
            frameB = (frameA + 1) % frameCount;
        }
        else
        {
            frameA = Mathf.Clamp(frameA, 0, frameCount - 1);
            frameB = Mathf.Clamp(frameA + 1, 0, frameCount - 1);
        }
    }
}
