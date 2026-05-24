using UnityEngine;

/// <summary>
/// 用 AABB 列表（中心 + 半尺寸）描述一组静态阻挡，喂给 DynamicAvoidance。
/// 不依赖 Unity Tilemap，便于 SceneBuilder 程序化布障。
/// 数组在 Inspector / SceneBuilder 阶段一次性赋值，运行期不增删，零 GC。
///
/// CellsPerChunk / CellSize 直接从绑定的 AvoidanceConfig 取，
/// 避免与 AvoidanceManager 内部用 config 分配的 mask buffer 长度漂移。
/// </summary>
public sealed class SimpleObstacleListAdapter : MonoBehaviour, IObstacleProvider
{
    [Header("阻挡列表（Centers 与 HalfSizes 长度必须一致）")]
    public Vector2[] Centers;
    public Vector2[] HalfSizes;

    [Header("尺寸来源（推荐绑定 AvoidanceConfig 以保证与 Manager 同步）")]
    public AvoidanceConfig Config;
    [Tooltip("Config 为 null 时的回退值；正常应指定 Config")]
    public int   FallbackCellsPerChunk = 64;
    public float FallbackCellSize      = 0.5f;

    public int   CellsPerChunk => Config != null ? Config.cellsPerChunk     : FallbackCellsPerChunk;
    public float CellSize      => Config != null ? Config.flowFieldCellSize : FallbackCellSize;

    public bool TryGetChunk(Vector2Int chunkCoord, byte[] mask)
    {
        if (Centers == null || HalfSizes == null) return false;
        int n = Centers.Length;
        if (n == 0 || HalfSizes.Length != n) return false;

        int side = CellsPerChunk;
        float cell = CellSize;
        // 防御性 guard：mask 长度与 side² 不匹配时直接放弃，避免越界写。
        if (mask == null || mask.Length < side * side) return false;

        float chunkOriginX = chunkCoord.x * side * cell;
        float chunkOriginY = chunkCoord.y * side * cell;

        bool anyObstacle = false;
        for (int ly = 0; ly < side; ly++)
        {
            float cellMinY = chunkOriginY + ly * cell;
            float cellMaxY = cellMinY + cell;
            int row = ly * side;
            for (int lx = 0; lx < side; lx++)
            {
                float cellMinX = chunkOriginX + lx * cell;
                float cellMaxX = cellMinX + cell;

                bool blocked = false;
                for (int i = 0; i < n; i++)
                {
                    Vector2 c = Centers[i];
                    Vector2 h = HalfSizes[i];
                    // AABB ∩ cell rect 非空 → 该 cell 被阻挡
                    if (cellMaxX > c.x - h.x && cellMinX < c.x + h.x &&
                        cellMaxY > c.y - h.y && cellMinY < c.y + h.y)
                    {
                        blocked = true;
                        break;
                    }
                }
                mask[row + lx] = blocked ? (byte)1 : (byte)0;
                if (blocked) anyObstacle = true;
            }
        }
        return anyObstacle;
    }
}
