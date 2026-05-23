using NUnit.Framework;
using UnityEngine;

public class LodPolicyTests
{
    [Test]
    public void Classify_BoundariesAreInclusiveOnNearMid()
    {
        var policy = new LodPolicy(nearRadius: 10f, midRadius: 30f);
        Vector2 cam = Vector2.zero;

        Assert.AreEqual(LodPolicy.Near, policy.Classify(new Vector2(5f, 0f), cam));
        Assert.AreEqual(LodPolicy.Near, policy.Classify(new Vector2(10f, 0f), cam));
        Assert.AreEqual(LodPolicy.Mid,  policy.Classify(new Vector2(20f, 0f), cam));
        Assert.AreEqual(LodPolicy.Mid,  policy.Classify(new Vector2(30f, 0f), cam));
        Assert.AreEqual(LodPolicy.Far,  policy.Classify(new Vector2(50f, 0f), cam));
    }
}
