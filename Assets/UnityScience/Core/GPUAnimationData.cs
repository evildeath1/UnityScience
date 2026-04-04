// Assets/UnityScience/Core/GPUAnimationData.cs
using System;
using UnityEngine;

[Serializable]
public struct GPUAnimClipInfo
{
    public string name;
    public int startFrame;
    public int frameCount;
    public float duration;
    public bool loop;
}

[CreateAssetMenu(fileName = "GPUAnimationData", menuName = "UnityScience/GPUAnimationData")]
public class GPUAnimationData : ScriptableObject
{
    public int boneCount;
    public int fps = 30;
    public GPUAnimClipInfo[] clips;
    public string[] boneNames;

    [Tooltip("Setup pose bone world transforms (2D affine as 4x4), for CPU-side attachment")]
    public Matrix4x4[] setupBoneMatrices;

    public bool TryGetClip(string clipName, out GPUAnimClipInfo clip)
    {
        if (clips != null)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].name == clipName)
                {
                    clip = clips[i];
                    return true;
                }
            }
        }
        clip = default;
        return false;
    }

    public int GetBoneIndex(string boneName)
    {
        if (boneNames != null)
        {
            for (int i = 0; i < boneNames.Length; i++)
            {
                if (boneNames[i] == boneName) return i;
            }
        }
        return -1;
    }
}
