using UnityEngine;

/// <summary>
/// 把 Transform 数组映射为 goalId 0..N-1。每帧检测位置变化更新 version。
/// </summary>
public sealed class GoalDispatcher : MonoBehaviour, IGoalSource
{
    [Tooltip("索引即 goalId")]
    public Transform[] Goals;

    [Tooltip("位置变化超过此阈值才递增 version")]
    public float VersionMoveThreshold = 4f;

    private Vector2[] lastVersionedPos;
    private int[]     versions;

    public int GoalCount => Goals == null ? 0 : Goals.Length;
    public Vector2 GetGoalPosition(int goalId) => (Vector2)Goals[goalId].position;
    public int GetGoalVersion(int goalId) => versions[goalId];

    void Awake()
    {
        int n = GoalCount;
        lastVersionedPos = new Vector2[n];
        versions = new int[n];
        for (int i = 0; i < n; i++)
        {
            lastVersionedPos[i] = (Vector2)Goals[i].position;
            versions[i] = 1;
        }
    }

    void Update()
    {
        int n = GoalCount;
        for (int i = 0; i < n; i++)
        {
            Vector2 cur = (Vector2)Goals[i].position;
            if ((cur - lastVersionedPos[i]).sqrMagnitude > VersionMoveThreshold * VersionMoveThreshold)
            {
                versions[i]++;
                lastVersionedPos[i] = cur;
            }
        }
    }
}
