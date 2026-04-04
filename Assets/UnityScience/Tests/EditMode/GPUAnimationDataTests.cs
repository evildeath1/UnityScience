// Assets/UnityScience/Tests/EditMode/GPUAnimationDataTests.cs
using NUnit.Framework;
using UnityEngine;

public class GPUAnimationDataTests
{
    [Test]
    public void TryGetClip_ExistingClip_ReturnsTrue()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.clips = new GPUAnimClipInfo[]
        {
            new GPUAnimClipInfo { name = "idle", startFrame = 0, frameCount = 30, duration = 1f, loop = true },
            new GPUAnimClipInfo { name = "walk", startFrame = 30, frameCount = 24, duration = 0.8f, loop = true },
        };

        Assert.IsTrue(data.TryGetClip("walk", out var clip));
        Assert.AreEqual(30, clip.startFrame);
        Assert.AreEqual(24, clip.frameCount);
        Assert.AreEqual(0.8f, clip.duration, 0.001f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void TryGetClip_MissingClip_ReturnsFalse()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.clips = new GPUAnimClipInfo[]
        {
            new GPUAnimClipInfo { name = "idle", startFrame = 0, frameCount = 30, duration = 1f, loop = true },
        };

        Assert.IsFalse(data.TryGetClip("attack", out _));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void TryGetClip_NullClips_ReturnsFalse()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.clips = null;

        Assert.IsFalse(data.TryGetClip("idle", out _));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetBoneIndex_ExistingBone_ReturnsIndex()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneNames = new[] { "root", "hip", "spine", "weapon" };

        Assert.AreEqual(0, data.GetBoneIndex("root"));
        Assert.AreEqual(2, data.GetBoneIndex("spine"));
        Assert.AreEqual(3, data.GetBoneIndex("weapon"));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetBoneIndex_MissingBone_ReturnsNegativeOne()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneNames = new[] { "root", "hip" };

        Assert.AreEqual(-1, data.GetBoneIndex("nonexistent"));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetBoneIndex_NullBoneNames_ReturnsNegativeOne()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneNames = null;

        Assert.AreEqual(-1, data.GetBoneIndex("root"));

        Object.DestroyImmediate(data);
    }
}
