using UnityEngine;

[CreateAssetMenu(fileName = "EntityConfig", menuName = "UnityScience/EntityConfig")]
public class EntityConfig : ScriptableObject
{
    [Header("预分配容量")]
    [Tooltip("实体数组总容量，启动时一次性分配")]
    public int maxEntityCount = 20000;

    [Header("碰撞事件")]
    [Tooltip("每帧最大碰撞事件数")]
    public int maxCollisionEvents = 10000;
}
