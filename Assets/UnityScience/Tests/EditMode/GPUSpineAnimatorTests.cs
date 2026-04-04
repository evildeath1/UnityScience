using NUnit.Framework;
using UnityEngine;

public class GPUSpineAnimatorTests
{
    private GPUAnimationData CreateTestData()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneCount = 3;
        data.fps = 30;
        data.boneNames = new[] { "root", "hip", "weapon" };
        data.setupBoneMatrices = new[]
        {
            Matrix4x4.identity,
            Matrix4x4.identity,
            Matrix4x4.identity,
        };
        data.clips = new[]
        {
            new GPUAnimClipInfo { name = "idle", startFrame = 0, frameCount = 30, duration = 1f, loop = true },
            new GPUAnimClipInfo { name = "walk", startFrame = 30, frameCount = 24, duration = 0.8f, loop = true },
            new GPUAnimClipInfo { name = "attack", startFrame = 54, frameCount = 15, duration = 0.5f, loop = false },
        };
        return data;
    }

    [Test]
    public void Play_SetsCurrentClip()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("walk");

        Assert.AreEqual("walk", animator.CurrentClipName);
        Assert.AreEqual(0f, animator.BlendWeight);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Play_InvalidClip_DoesNothing()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.Play("nonexistent");

        Assert.AreEqual("idle", animator.CurrentClipName);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Tick_AdvancesNormalizedTime()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle"); // duration = 1.0s
        animator.Tick(0.5f);

        Assert.AreEqual(0.5f, animator.NormalizedTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Tick_LoopingClip_Wraps()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle", true); // duration = 1.0s, loop
        animator.Tick(1.3f);

        Assert.AreEqual(0.3f, animator.NormalizedTime, 0.01f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Tick_NonLoopingClip_ClampsAtEnd()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("attack", false); // duration = 0.5s, no loop
        animator.Tick(1.0f);

        Assert.AreEqual(1f, animator.NormalizedTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void CrossFade_SetsBlendState()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.Tick(0.2f);
        animator.CrossFade("walk", 0.3f);

        Assert.AreEqual("walk", animator.CurrentClipName);
        Assert.AreEqual(1f, animator.BlendWeight, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void CrossFade_BlendWeightDecreases()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.CrossFade("walk", 0.4f);
        animator.Tick(0.2f); // half of fade duration

        Assert.AreEqual(0.5f, animator.BlendWeight, 0.01f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void CrossFade_CompletesBlend()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.CrossFade("walk", 0.2f);
        animator.Tick(0.3f); // past fade duration

        Assert.AreEqual(0f, animator.BlendWeight, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void GetAnimParams_ReturnsCorrectVector()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("walk"); // startFrame=30, frameCount=24
        animator.Tick(0.4f);   // normalizedTime = 0.4/0.8 = 0.5

        Vector4 p = animator.GetAnimParams();
        Assert.AreEqual(30f, p.x, 0.001f);  // startFrame
        Assert.AreEqual(24f, p.y, 0.001f);  // frameCount
        Assert.AreEqual(0.5f, p.z, 0.01f);  // normalizedTime

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }
}
