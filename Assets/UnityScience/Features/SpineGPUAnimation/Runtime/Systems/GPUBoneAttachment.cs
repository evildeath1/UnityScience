using UnityEngine;

public class GPUBoneAttachment : MonoBehaviour
{
    [Tooltip("The GPUSpineAnimator providing bone data")]
    public GPUSpineAnimator animator;

    [Tooltip("Name of the bone to attach to (must match baked boneNames)")]
    public string boneName;

    [Tooltip("Local offset relative to the bone")]
    public Vector3 localOffset;

    private void LateUpdate()
    {
        if (animator == null || string.IsNullOrEmpty(boneName)) return;

        Matrix4x4 boneMat = animator.GetBoneMatrix(boneName);
        Vector3 worldPos = animator.transform.TransformPoint(
            boneMat.MultiplyPoint3x4(localOffset));

        transform.position = worldPos;

        // Extract 2D rotation from the bone matrix
        float angle = Mathf.Atan2(boneMat.m10, boneMat.m00) * Mathf.Rad2Deg;
        transform.rotation = animator.transform.rotation * Quaternion.Euler(0f, 0f, angle);
    }
}
