using System;
using UnityEngine;

[CreateAssetMenu(fileName = "CollisionConfig", menuName = "UnityScience/CollisionConfig")]
public class CollisionConfig : ScriptableObject
{
    public const int MAX_LAYERS = 8;

    [Header("空间网格")]
    [Tooltip("网格单元格大小，必须 >= 2 * maxColliderRadius")]
    public float gridCellSize = 2f;

    [Tooltip("所有碰撞体的最大覆盖半径（圆形=半径，AABB=max(halfW,halfH)），用于运行时断言校验")]
    public float maxColliderRadius = 0.5f;

    [Header("碰撞层矩阵")]
    [Tooltip("8x8 碰撞层矩阵，展开为一维数组，layerMatrix[a * MAX_LAYERS + b] = true 表示层 a 和层 b 之间检测碰撞")]
    public bool[] layerMatrix = new bool[MAX_LAYERS * MAX_LAYERS];

    [Header("时间分片")]
    [Tooltip("层对检测频率，timeSliceIntervals[a * MAX_LAYERS + b] = N 表示每 N 帧检测一次，0 或 1 表示每帧")]
    public int[] timeSliceIntervals = new int[MAX_LAYERS * MAX_LAYERS];

    public bool ShouldCollide(int layerA, int layerB)
    {
        return layerMatrix[layerA * MAX_LAYERS + layerB];
    }

    public int GetTimeSlice(int layerA, int layerB)
    {
        int val = timeSliceIntervals[layerA * MAX_LAYERS + layerB];
        return val <= 1 ? 1 : val;
    }

    public bool ShouldCheckThisFrame(int layerA, int layerB, int frameCount)
    {
        if (!ShouldCollide(layerA, layerB)) return false;
        int interval = GetTimeSlice(layerA, layerB);
        return (frameCount % interval) == 0;
    }

    /// <summary>
    /// 便捷方法：设置两个层之间的碰撞关系（对称设置）
    /// </summary>
    public void SetLayerCollision(int layerA, int layerB, bool collide, int timeSlice = 1)
    {
        layerMatrix[layerA * MAX_LAYERS + layerB] = collide;
        layerMatrix[layerB * MAX_LAYERS + layerA] = collide;
        timeSliceIntervals[layerA * MAX_LAYERS + layerB] = timeSlice;
        timeSliceIntervals[layerB * MAX_LAYERS + layerA] = timeSlice;
    }
}
