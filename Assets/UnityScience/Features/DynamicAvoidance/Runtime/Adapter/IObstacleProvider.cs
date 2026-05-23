using UnityEngine;

/// <summary>
/// 由逻辑层实现，按 chunk 提供静态遮挡 cell mask。
/// 烘焙流场时调用；逻辑层应该尽量缓存 mask 数组复用，避免分配。
/// </summary>
public interface IObstacleProvider
{
    /// <summary>每 chunk 一边的 cell 数（典型 64）。</summary>
    int CellsPerChunk { get; }

    /// <summary>每个 cell 的世界尺寸（米）。</summary>
    float CellSize { get; }

    /// <summary>
    /// 把 chunkCoord 对应的遮挡 mask 写到调用方提供的 buffer 里。
    /// mask 长度必须 == CellsPerChunk * CellsPerChunk。
    /// 0 = 可通过，非 0 = 阻挡。
    /// 返回 false 表示该 chunk 视为完全可通过（不写 mask）。
    /// </summary>
    bool TryGetChunk(Vector2Int chunkCoord, byte[] mask);
}
