# Light2D Shadow System Design

## Overview

A high-performance 2D point light + shadow system for UnityScience, targeting Unity WebGL export to WeChat/Douyin mini-games. Uses CPU shadow volume geometry generation with GPU light accumulation rendering. Designed as an independent module with optional ECS integration.

## Requirements

- **Light type**: Point lights
- **Occluders**: Simple geometry (rect/circle/convex polygon) + predefined line segments
- **Shadow style**: Configurable hard/soft shadows (penumbra geometry + optional blur)
- **Integration**: Independent module as core, with EntityManager adapter layer
- **Platform**: Unity URP 14.0.8, WebGL export. No Compute Shader, no MRT, no advanced GPU features
- **Performance**: Zero GC at runtime, pre-allocated SoA arrays, scalable from few to many lights/occluders

## Architecture

```
Light2DManager (entry point, coordinates all components)
  |
  +-- Light2DConfig          -- ScriptableObject, all tunable parameters
  +-- Light2DData            -- Runtime SoA arrays for lights + occluders + enums
  +-- Shadow2DSystem         -- CPU shadow geometry generation (core algorithm)
  +-- Light2DRenderer        -- RT management, light accumulation, final composite
  +-- Shadow2DAdapter        -- EntityManager bridge (optional)

Shader layer:
  Assets/UnityScience/Shaders/Light2D/
  +-- Light2DInput.hlsl        -- Shared property declarations
  +-- Light2D.shader           -- Light area pass (Additive)
  +-- Light2DShadow.shader     -- Shadow geometry pass (ReverseSubtract)
  +-- Light2DComposite.shader  -- Final composite (lightRT x scene)
  +-- Light2DBlur.shader       -- Optional Kawase blur (soft shadows)
```

## Data Flow (Per Frame)

```
1. Shadow2DAdapter.SyncFromEntityManager()   [optional, if ECS attached]
   - Read ShadowCasterFlags, ColliderTypes, ColliderSizes, Positions
   - Convert entity colliders to OccluderEdge list
   - Merge with static edges

2. Shadow2DSystem.Update()
   - For each light x occluder pair (with spatial culling):
     a. Convert occluder to edges (rect->4, circle->N, segment->1)
     b. Backface test: dot(edgeNormal, toLight) < 0
     c. For each backfacing edge, extrude shadow trapezoid (4 verts, 2 tris)
     d. If softness > 0, add penumbra triangles on both sides
     e. Append to pre-allocated vertices/indices/colors arrays
   - Build Mesh (reuse, MarkDynamic)

3. Light2DRenderer.Render()
   a. Clear lightRT to ambientColor
   b. For each active light:
      - Draw light quad (Additive blend) with distance attenuation
      - Draw shadow mesh (ReverseSubtract blend) to mask light
   c. Optional: 1-2 pass Kawase blur (if blurQuality != None)
   d. Full-screen composite: lightRT * sceneColor (Multiply blend)
```

## Enums

```csharp
public enum ShadowShapeType : byte
{
    FromCollider = 0,   // Use entity's collider shape
    Custom = 1          // Custom edge list
}

public enum LightRTDownscale : int
{
    Full = 1,
    Half = 2,
    Quarter = 4
}

public enum BlurQuality : int
{
    None = 0,
    Low = 1,            // 1 pass Kawase
    Medium = 2          // 2 pass Kawase
}
```

## Configuration (Light2DConfig ScriptableObject)

```csharp
[CreateAssetMenu(menuName = "UnityScience/Light2DConfig")]
public class Light2DConfig : ScriptableObject
{
    public Color ambientColor = new Color(0.1f, 0.1f, 0.15f, 1f);
    public int maxLights = 32;
    public int maxOccluders = 256;
    public int maxEdgesPerOccluder = 12;
    public float shadowLength = 50f;
    public LightRTDownscale downscale = LightRTDownscale.Full;
    public BlurQuality blurQuality = BlurQuality.None;
    public float blurOffset = 1.5f;
}
```

## Runtime Data (SoA Layout)

### Light2DData - Light Arrays

```csharp
Vector2[] lightPositions
Color[] lightColors
float[] lightRadii
float[] lightIntensities
float[] lightFalloffs          // Attenuation exponent
float[] lightSoftness          // Penumbra angle (0 = hard shadow)
bool[] lightActive
int activeLightCount
```

### Light2DData - Occluder Arrays

```csharp
struct OccluderEdge {
    Vector2 start;
    Vector2 end;
}
OccluderEdge[] staticEdges;
int staticEdgeCount;
```

### EntityManager Extensions (ECS Adapter)

```csharp
bool[] ShadowCasterFlags;
ShadowShapeType[] ShadowShapeTypes;
```

ID management uses free stack pattern (same as EntityManager).

## Shadow Geometry Algorithm

### Edge Extraction

All occluder types are unified into edge lists:
- Rectangle -> 4 edges
- Circle -> N-gon approximation (N from config, max 12)
- Line segment -> 1 edge
- Convex polygon -> N edges

### Shadow Extrusion (per light x per backfacing edge)

```
1. Backface test:
   edgeNormal = Perpendicular(end - start)
   toLight = lightPos - edgeMidpoint
   if dot(edgeNormal, toLight) < 0 -> backfacing, produces shadow

2. Extrude shadow trapezoid:
   dirA = normalize(start - lightPos)
   dirB = normalize(end - lightPos)
   farA = start + dirA * shadowLength
   farB = end + dirB * shadowLength
   quad = [start, end, farB, farA] -> 2 triangles

3. Append to global vertices/indices arrays
```

### Soft Shadow (Penumbra Geometry)

When softness > 0, add penumbra triangles on each side of the shadow trapezoid:

```
For each shadow edge endpoint (e.g., start):
  penumbraDir = rotate dirA outward by penumbraAngle
  penumbraFar = start + penumbraDir * shadowLength
  penumbra triangle = [start, farA, penumbraFar]
  vertex alpha: 1 at full-shadow edge, 0 at penumbra outer edge
```

`penumbraAngle` is derived from the light's `softness` parameter.

### Memory Management

```
Pre-allocated at Init:
  maxShadowVertices = maxLights * maxOccluders * maxEdgesPerOccluder * 6
  Vector3[] shadowVertices = new Vector3[maxShadowVertices]
  Color32[] shadowColors = new Color32[maxShadowVertices]
  int[] shadowIndices = new int[maxShadowVertices * 3 / 2]
  Mesh shadowMesh (reused, MarkDynamic)

Per frame:
  Reset counters (vertexCount = 0, indexCount = 0), no array clearing
  Fill data, then SetVertices/SetIndices with valid range only
```

Zero GC, consistent with project SoA style.

### Spatial Culling (Optional Optimization)

```
For each light:
  lightBounds = Circle(lightPos, lightRadius)
  Skip occluders where:
    distance(lightPos, occluderCenter) > lightRadius + occluderRadius
```

Can reuse existing UniformGrid or simple AABB test.

## Shader Design

### Light2DInput.hlsl (Shared Declarations)

```hlsl
#ifndef LIGHT2D_INPUT_INCLUDED
#define LIGHT2D_INPUT_INCLUDED

CBUFFER_START(Light2DParams)
    float2 _LightPos;
    float4 _LightColor;       // RGB + intensity pre-multiplied
    float  _LightRadius;
    float  _LightFalloff;
CBUFFER_END

float Light2DAttenuation(float2 worldPos)
{
    float dist = distance(worldPos, _LightPos);
    float atten = saturate(1.0 - dist / _LightRadius);
    return pow(atten, _LightFalloff);
}

#endif
```

### Light2D.shader (Light Area - Additive)

```
Blend One One
ZWrite Off, Cull Off

Fragment:
  float atten = Light2DAttenuation(worldPos);
  return _LightColor * atten;
```

### Light2DShadow.shader (Shadow Geometry - ReverseSubtract)

```
BlendOp RevSub
Blend One One
ZWrite Off, Cull Off

Fragment:
  float atten = Light2DAttenuation(worldPos);
  float shadowAlpha = vertexColor.a;   // 1=full shadow, 0=penumbra outer
  return _LightColor * atten * shadowAlpha;
```

### Light2DComposite.shader (Final Composite - Multiply)

```
Blend DstColor Zero
ZWrite Off

Fragment:
  float4 light = SAMPLE_TEXTURE2D(_LightRT, sampler_LightRT, uv);
  return light;
```

### Light2DBlur.shader (Kawase Blur)

```
Fragment:
  float2 offset = _BlurOffset * _LightRT_TexelSize.xy;
  float4 c  = SAMPLE_TEXTURE2D(_LightRT, uv);
  c += SAMPLE_TEXTURE2D(_LightRT, uv + float2( offset.x,  offset.y));
  c += SAMPLE_TEXTURE2D(_LightRT, uv + float2(-offset.x,  offset.y));
  c += SAMPLE_TEXTURE2D(_LightRT, uv + float2( offset.x, -offset.y));
  c += SAMPLE_TEXTURE2D(_LightRT, uv + float2(-offset.x, -offset.y));
  return c * 0.2;
```

All shaders use basic features only: simple blend modes, single texture sampling, no MRT, no Compute. Fully WebGL compatible.

## Public API

### Light2DManager (Entry Point)

```csharp
public class Light2DManager : MonoBehaviour
{
    public Light2DConfig config;

    // Light management
    int AddLight(Vector2 pos, Color color, float radius, float intensity, float falloff, float softness);
    void RemoveLight(int lightId);
    void SetLightPosition(int lightId, Vector2 pos);
    void SetLightColor(int lightId, Color color);
    void SetLightEnabled(int lightId, bool enabled);

    // Occluder management
    int AddOccluderEdge(Vector2 start, Vector2 end);
    int AddOccluderRect(Vector2 center, Vector2 size);
    void RemoveOccluder(int occluderId);

    // ECS integration
    void AttachToEntitySystem(EntityManager em);
    void DetachFromEntitySystem();
}
```

### Standalone Usage (No ECS)

```csharp
var lightMgr = GetComponent<Light2DManager>();
int torch = lightMgr.AddLight(pos, Color.yellow, 8f, 1.2f, 2f, 0.05f);
lightMgr.AddOccluderEdge(wallStart, wallEnd);
lightMgr.AddOccluderRect(boxCenter, boxSize);
// Runs automatically each frame
```

### ECS Integration

```csharp
lightMgr.AttachToEntitySystem(entityManager);
entityManager.ShadowCasterFlags[entityId] = true;
entityManager.ShadowShapeTypes[entityId] = ShadowShapeType.FromCollider;
// Shadow2DAdapter auto-reads ECS data and merges with static edges
```

### GameManager Integration Point

```csharp
void Update()
{
    float dt = Time.deltaTime;
    movementSystem.Update(dt);
    collisionSystem.Update(Time.frameCount);
    spriteInstanceManager.Render();
    light2DManager.UpdateAndRender();  // after scene render
}
```

## Pipeline Integration

Light2DRenderer executes after scene rendering as a post-process overlay. It does NOT modify the existing SpriteInstanceManager logic.

```
GameManager.Update():
  1. MovementSystem.Update(dt)
  2. CollisionSystem.Update(frame)
  3. SpriteInstanceManager.Render()     -- normal scene to framebuffer
  4. light2DManager.UpdateAndRender()   -- shadow geometry + light RT + composite
```

## File Layout

```
Assets/UnityScience/Core/
  Light2DConfig.cs

Assets/UnityScience/Systems/
  Light2DManager.cs
  Light2DData.cs
  Shadow2DSystem.cs
  Light2DRenderer.cs
  Shadow2DAdapter.cs

Assets/UnityScience/Shaders/Light2D/
  Light2DInput.hlsl
  Light2D.shader
  Light2DShadow.shader
  Light2DComposite.shader
  Light2DBlur.shader

Assets/UnityScience/Tests/EditMode/
  Shadow2DSystemTests.cs
  Light2DDataTests.cs
```

## Testing Strategy

### Shadow2DSystemTests

- Single backfacing edge -> correct shadow trapezoid (4 verts, 2 tris)
- Single frontfacing edge -> no shadow generated
- Rectangle occluder -> only backfacing edges produce shadows
- Light inside occluder -> all edges backface, full surround shadow
- softness > 0 -> penumbra triangles generated with correct vertex alpha
- softness = 0 -> no penumbra triangles
- Vertex/index counts stay within pre-allocated limits

### Light2DDataTests

- AddLight / RemoveLight -> correct ID allocation and free stack recycling
- AddOccluderEdge / AddOccluderRect -> edge data correct
- Rectangle -> 4 edges conversion correct
- Exceeding maxLights -> returns -1, no crash

### Shadow2DAdapterTests

- Read ShadowCasterFlags from EntityManager -> correct occluder extraction
- FromCollider type -> collider shape correctly converted to edges
- Merge static edges + ECS edges -> correct total count

### Spatial Culling Tests

- Occluder outside light radius -> culled, no geometry generated
- Occluder inside light radius -> normal generation

Test style: NUnit, direct instantiation, no MonoBehaviour dependency (consistent with existing tests).

## WebGL Compatibility Checklist

| Feature Used | WebGL Support |
|---|---|
| RenderTexture | Yes |
| Additive / ReverseSubtract Blend | Yes |
| Vertex Color | Yes |
| pow / smoothstep / saturate | Yes |
| Kawase blur (single texture sample) | Yes |
| No MRT | Yes |
| No Compute Shader | Yes |
