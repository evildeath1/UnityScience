# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

UnityScience is a high-performance entity simulation framework for Unity (2022 LTS, URP 14.0.8). It manages 10,000+ entities using ECS-style Structure-of-Arrays data layout, spatial partitioning, and GPU instancing. Also includes a GPU-based Spine animation pipeline for baking skeletal animations into textures for shader-driven skinning.

## Running Tests

```bash
# Run all EditMode tests
unity -runTests -testPlatform EditMode -projectPath . -testResults results.xml

# Run a single test suite
unity -runTests -testPlatform EditMode -projectPath . -testFilter EntityManagerTests

# Run a single test
unity -runTests -testPlatform EditMode -projectPath . -testFilter "Tick_LoopingClip_Wraps"
```

Tests are in `Assets/UnityScience/Tests/EditMode/` (assembly: EditModeTests, editor-only).
12 test suites, 60+ tests: EntityManager, UniformGrid, CollisionSystem, MovementSystem, GPUAnimationData, GPUSpineAnimator, SDFGenerator, SDFFrameData, SDFFrameAnimator, Light2DData, Shadow2DSystem, Shadow2DAdapter.
Tests use NUnit, instantiate systems/ScriptableObjects directly (no MonoBehaviour dependency for most; GPUSpineAnimator tests use `AddComponent` on temp GameObjects).

## Architecture

### Update Pipeline (per frame, sequential)

```
GameManager.Update()
  1. MovementSystem.Update(dt)       — position += velocity * dt
  2. CollisionSystem.Update(frame)   — broad-phase grid -> narrow-phase -> events
  3. SpriteInstanceManager.Render()  — GPU instanced batch rendering
  4. Light2DManager.UpdateAndRender() — optional 2D light + shadow

Light2DManager.UpdateAndRender()
  1. Shadow2DAdapter.Sync()          — convert ECS entities to edges
  2. Shadow2DSystem.Update()         — generate shadow geometry
  3. Light2DRenderer.Render()        — light RT accumulation + composite

GPUSpineAnimator.Update()  — independent per-object, drives shader via MaterialPropertyBlock
```

### Core Data (Assets/UnityScience/Core/)

- **EntityManager** — SoA storage for all entity data (positions, velocities, rotations, scales, colliders, layers, sprites, colors, alive flags, tags). Object pool with free stack for O(1) spawn/despawn, pre-allocated to `EntityConfig.maxEntityCount` (default 20,000).
- **EntityConfig / RenderConfig / CollisionConfig / Light2DConfig** — ScriptableObjects holding all tunable parameters. No hardcoded constants.
- **GPUAnimationData** — ScriptableObject storing baked animation clip info, bone names, setup-pose matrices. Created by the Spine GPU Animation Baker.
- **SDFFrameData** — ScriptableObject storing frame animation metadata (frame count, FPS, per-frame UVs, SDF max distance). Created by ParticleToSpriteSheet export or manually.

### Systems (Assets/UnityScience/Systems/)

- **MovementSystem** — Simple Euler integration, skips dead entities.
- **CollisionSystem** — Broad-phase via UniformGrid, narrow-phase (Circle-Circle, AABB-AABB, Circle-AABB). Collision events (Enter/Stay/Exit) via open-address hash table keyed by packed entity pair. Supports per-layer-pair time-slicing (frequency throttling) and 8x8 layer collision matrix.
- **UniformGrid** — Fixed-size cell spatial partitioning. Cell size must be >= 2x max collider radius. Clamps out-of-range entities to world bounds.
- **SpriteInstanceManager** — Batches up to 1023 entities per `Graphics.DrawMeshInstanced()` call using MaterialPropertyBlock for UV/color data.
- **GPUSpineAnimator** — Per-instance MonoBehaviour that drives GPU-skinned Spine animations. Supports `Play()` and `CrossFade()` with blend weights. Passes `_AnimParams`/`_BlendParams`/`_BlendWeight` to shader via MaterialPropertyBlock. CPU-side `GetBoneMatrix()` reads the animation texture for bone attachment.
- **GPUBoneAttachment** — Mounts a Transform to a named bone from GPUSpineAnimator, with local offset support.
- **SDFFrameAnimator** — Per-instance MonoBehaviour that drives SDF frame blend animations. Supports `Play()`, `Stop()`, `Pause()`, `SetNormalizedTime()`. Passes frame UV and interpolation data to shader via MaterialPropertyBlock.
- **Light2DManager** — Entry point MonoBehaviour for the 2D point light + shadow system. Public API for adding/removing lights and occluders (edges, rects). Optional ECS attachment via `AttachToEntitySystem()`.
- **Light2DData** — SoA arrays for lights and occluders with free-stack ID management.
- **Shadow2DSystem** — CPU shadow geometry generation. Backface-tests occluder edges per light, extrudes shadow trapezoids, optional penumbra triangles for soft shadows. Pre-allocated zero-GC buffers.
- **Shadow2DAdapter** — Reads EntityManager SoA arrays (ShadowCasterFlags, ColliderTypes, ColliderSizes) and converts to OccluderEdge list, merged with static edges.
- **Light2DRenderer** — Manages Light RenderTexture. Per-light: additive light quad + reverse-subtract shadow mesh. Optional Kawase blur. Final multiply composite onto scene.

### Shaders (Assets/UnityScience/Shaders/)

- **SpriteInstancing.shader** — Sprite atlas GPU instancing for the entity system.
- **SpineGPUSkinning.shader** — URP transparent shader that samples `_AnimTex` bone texture in the vertex stage, supporting animation blending.
- **SDFFrameBlend** — Modular HLSL shader library (`Assets/UnityScience/Shaders/SDFFrameBlend/`) for SDF-based frame interpolation. `SDFFrameBlendInput.hlsl` declares per-instance properties, `SDFFrameBlend.hlsl` provides reusable blend functions. `SDFFrameBlend.shader` is a complete URP reference implementation. Can be included in any custom shader.
- **Light2D** — Modular shader library (`Assets/UnityScience/Shaders/Light2D/`) for 2D lighting. `Light2DInput.hlsl` (shared attenuation), `Light2D.shader` (additive light), `Light2DShadow.shader` (reverse subtract shadow), `Light2DComposite.shader` (multiply composite), `Light2DBlur.shader` (Kawase blur). All WebGL compatible, no Compute/MRT.

### Editor Tools (Assets/UnityScience/Editor/)

- **ParticleToSpriteSheet** — EditorWindow (`Tools > UnityScience > Particle To Sprite Sheet`) that captures ParticleSystem frames into sprite sheets or individual PNGs with real-time preview. Own asmdef: `ParticleToSpriteSheet`.
- **SpineGPUAnimationBaker** — EditorWindow (`Tools > UnityScience > Spine GPU Animation Baker`) that bakes Spine skeleton animations into a bone texture + mesh + GPUAnimationData + material. Depends on `spine-unity`. Own asmdef: `SpineGPUAnimation`.
- **SDFGenerator** — Static utility class (`Assets/UnityScience/Editor/SDFGenerator/`) that generates sub-pixel precision SDF textures using the 8SSEDT algorithm. Can process single images or pack multiple frames into an SDF sprite sheet. Own asmdef: `SDFGenerator`.

### Key Design Decisions

- **SoA over AoS**: Entity data stored in parallel arrays by field, not per-entity structs, for cache-friendly system iteration.
- **Zero-allocation runtime**: All arrays pre-allocated at init. Free stack avoids GC pressure.
- **Collision pair caching**: Open-address hash table (`ulong key = sorted entity pair`) tracks previous vs current frame for Enter/Stay/Exit generation.
- **Time-slicing**: `CollisionConfig` defines per-layer-pair check intervals (e.g., particle-particle every 3 frames) to reduce work.
- **No main assembly definition**: Game code compiles to default Assembly-CSharp. Only tests and editor tools have `.asmdef` files (EditModeTests, ParticleToSpriteSheet, SpineGPUAnimation, SDFGenerator — all editor-only).
- **Bone texture encoding**: Each bone uses 2 pixels per frame (2D affine matrix as RGBA). Animation texture width = boneCount * 2, height = total frames across all clips.
- **CPU bone reads**: `GPUSpineAnimator.GetBoneMatrix()` reads `_AnimTex` on CPU for runtime bone attachment — texture must be marked as readable.
