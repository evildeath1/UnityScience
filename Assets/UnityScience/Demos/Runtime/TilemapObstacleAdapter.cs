using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 把 Unity Tilemap 转成 DynamicAvoidance 的 obstacle mask。
/// 该 Tilemap 上有 tile 的 cell 视作障碍。
/// </summary>
public sealed class TilemapObstacleAdapter : MonoBehaviour, IObstacleProvider
{
    [Header("引用")]
    public Tilemap Tilemap;

    [Header("参数（必须与 AvoidanceConfig 一致）")]
    [Tooltip("每 chunk 一边 cell 数")]
    public int CellsPerChunkValue = 64;
    public float CellSizeValue = 0.5f;

    public int   CellsPerChunk => CellsPerChunkValue;
    public float CellSize      => CellSizeValue;

    public bool TryGetChunk(Vector2Int chunkCoord, byte[] mask)
    {
        if (Tilemap == null) return false;

        int side = CellsPerChunkValue;
        int chunkOriginCellX = chunkCoord.x * side;
        int chunkOriginCellY = chunkCoord.y * side;

        bool anyObstacle = false;
        for (int ly = 0; ly < side; ly++)
        {
            for (int lx = 0; lx < side; lx++)
            {
                int worldCellX = chunkOriginCellX + lx;
                int worldCellY = chunkOriginCellY + ly;
                Vector3 worldPos = new Vector3(worldCellX * CellSizeValue, worldCellY * CellSizeValue, 0);
                Vector3Int tilePos = Tilemap.WorldToCell(worldPos);
                bool blocked = Tilemap.HasTile(tilePos);
                mask[ly * side + lx] = blocked ? (byte)1 : (byte)0;
                if (blocked) anyObstacle = true;
            }
        }
        return anyObstacle;
    }
}
