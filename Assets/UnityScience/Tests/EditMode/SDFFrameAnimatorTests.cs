using NUnit.Framework;
using UnityEngine;

public class SDFFrameAnimatorTests
{
    private SDFFrameData CreateTestData()
    {
        var data = ScriptableObject.CreateInstance<SDFFrameData>();
        data.frameCount = 10;
        data.fps = 10f;
        data.sdfMaxDistance = 16f;
        data.frameUVs = new Vector4[10];
        for (int i = 0; i < 10; i++)
            data.frameUVs[i] = new Vector4(i * 0.1f, 0f, 0.1f, 1f);
        return data;
    }

    [Test]
    public void Play_SetsIsPlaying()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();

        Assert.IsTrue(animator.IsPlaying);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Stop_ResetsTimeAndStopsPlaying()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.3f);
        animator.Stop();

        Assert.IsFalse(animator.IsPlaying);
        Assert.AreEqual(0f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Pause_StopsPlayingKeepsTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.3f);
        animator.Pause();

        Assert.IsFalse(animator.IsPlaying);
        Assert.AreEqual(0.3f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_AdvancesTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.25f);

        Assert.AreEqual(0.25f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_Loop_WrapsTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // 10 frames, 10fps, loop duration 1.0s
        animator.loop = true;
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(1.5f);

        Assert.IsTrue(animator.IsPlaying);
        Assert.Less(animator.CurrentTime, 1.0f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_NoLoop_ClampsAndStops()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // non-loop duration = (10-1)/10 = 0.9s
        animator.loop = false;
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(2.0f);

        Assert.IsFalse(animator.IsPlaying);
        Assert.AreEqual(0.9f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void SetNormalizedTime_SetsCorrectTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // loop=true (default), duration = 10/10 = 1.0s
        animator.playOnAwake = false;

        animator.SetNormalizedTime(0.5f);

        Assert.AreEqual(0.5f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void NormalizedTime_ReturnsCorrectValue()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // loop=true (default), duration = 1.0s
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.5f);

        Assert.AreEqual(0.5f, animator.NormalizedTime, 0.01f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_NotPlaying_DoesNotAdvance()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Tick(0.5f);

        Assert.AreEqual(0f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }
}
