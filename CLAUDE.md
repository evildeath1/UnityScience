# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

UnityScience is a high-performance entity simulation framework for Unity (2022 LTS, URP 14.0.8). It manages 10,000+ entities using ECS-style Structure-of-Arrays data layout, spatial partitioning, and GPU instancing.

## Running Tests

```bash
# Run EditMode tests via Unity CLI (adjust Unity path as needed)
unity -runTests -testPlatform EditMode -projectPath . -testResults results.xml

# Tests are in Assets/UnityScience/Tests/EditMode/ (assembly: EditModeTests)
# 4 test suites, 18 tests: EntityManager, UniformGrid, CollisionSystem, MovementSystem
# Tests use NUnit, instantiate systems directly (no MonoBehaviour dependency)
```

## Architecture

### Update Pipeline (per frame, sequential)

```
GameManager.Update()
  1. MovementSystem.Tick()     — position += velocity * dt
  2. CollisionSystem.Tick()    — broad-phase grid → narrow-phase tests → events
  3. SpriteInstanceManager.Render() — GPU instanced batch rendering
```

### Core Data (Assets/UnityScience/Core/)

- **EntityManager** — SoA storage for all entity data (positions, velocities, rotations, scales, colliders, layers, sprites, colors, alive flags, tags). Object pool with free stack for O(1) spawn/despawn, pre-allocated to `EntityConfig.maxEntityCount` (default 20,000).
- **EntityConfig / RenderConfig / CollisionConfig** — ScriptableObjects holding all tunable parameters. No hardcoded constants.

### Systems (Assets/UnityScience/Systems/)

- **MovementSystem** — Simple Euler integration, skips dead entities.
- **CollisionSystem** — Broad-phase via UniformGrid, narrow-phase (Circle-Circle, AABB-AABB, Circle-AABB). Collision events (Enter/Stay/Exit) via open-address hash table keyed by packed entity pair. Supports per-layer-pair time-slicing (frequency throttling) and 8x8 layer collision matrix.
- **UniformGrid** — Fixed-size cell spatial partitioning. Cell size must be >= 2× max collider radius. Clamps out-of-range entities to world bounds.
- **SpriteInstanceManager** — Batches up to 1023 entities per `Graphics.DrawMeshInstanced()` call using MaterialPropertyBlock for UV/color data.

### Key Design Decisions

- **SoA over AoS**: Entity data stored in parallel arrays by field, not per-entity structs, for cache-friendly system iteration.
- **Zero-allocation runtime**: All arrays pre-allocated at init. Free stack avoids GC pressure.
- **Collision pair caching**: Open-address hash table (`ulong key = sorted entity pair`) tracks previous vs current frame for Enter/Stay/Exit generation.
- **Time-slicing**: `CollisionConfig` defines per-layer-pair check intervals (e.g., particle-particle every 3 frames) to reduce work.
- **No main assembly definition**: Game code compiles to default Assembly-CSharp. Only tests have an `.asmdef` (EditModeTests, editor-only).
