# Particle to Sprite Sheet Tool — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a Unity Editor tool that captures ParticleSystem prefabs into sprite sheet sequences via offscreen RenderTexture rendering.

**Architecture:** EditorWindow + offscreen Camera/RenderTexture pipeline. BoundsCalculator scans full particle lifecycle to auto-size camera. ParticleCapturer steps simulation frame-by-frame. SpriteSheetPacker exports individual PNGs and/or packed sprite sheets. Dual preview panels for real-time vs exported comparison.

**Tech Stack:** Unity 2022 LTS, URP 14, C#, UnityEditor API, ParticleSystem.Simulate(), RenderTexture, Graphics

**Spec:** `docs/superpowers/specs/2026-04-03-particle-to-spritesheet-design.md`

---

## File Structure

```
Assets/UnityScience/Editor/ParticleToSpriteSheet/
├── ParticleToSpriteSheet.asmdef     — Editor-only assembly definition
├── BoundsCalculator.cs              — Scans particle lifecycle, returns max bounds + base resolution
├── ParticleCapturer.cs              — Offscreen camera setup, frame-by-frame capture
├── SpriteSheetPacker.cs             — PNG export + sprite sheet packing + JSON metadata
├── FrameSequencePreview.cs          — Exported frame playback (right panel)
├── ParticleToSpriteSheetWindow.cs   — EditorWindow: settings, real-time preview (left panel), export
```

---

### Task 1: Assembly Definition

**Files:**
- Create: `Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheet.asmdef`

- [ ] **Step 1: Create the asmdef file**

```json
{
    "name": "ParticleToSpriteSheet",
    "rootNamespace": "UnityScience.Editor.ParticleToSpriteSheet",
    "references": [],
    "includePlatforms": ["Editor"],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheet.asmdef
git commit -m "feat: add ParticleToSpriteSheet editor-only assembly definition"
```

---

### Task 2: BoundsCalculator

**Files:**
- Create: `Assets/UnityScience/Editor/ParticleToSpriteSheet/BoundsCalculator.cs`

- [ ] **Step 1: Create BoundsCalculator.cs**

This class takes an instantiated prefab root GameObject and fps, simulates all child ParticleSystems through their full lifecycle, and returns the maximum combined world-space bounds plus a computed base resolution.

```csharp
using UnityEngine;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public struct BoundsResult
    {
        public Bounds MaxBounds;
        public int BaseWidth;
        public int BaseHeight;
        public int TotalFrames;
    }

    public static class BoundsCalculator
    {
        private const int BaseShortEdge = 256;
        private const float Padding = 1.05f; // 5% padding

        public static BoundsResult Calculate(GameObject root, int fps)
        {
            var allPS = root.GetComponentsInChildren<ParticleSystem>();
            if (allPS.Length == 0)
                return default;

            // Find max duration across all particle systems
            float maxLifetime = 0f;
            foreach (var ps in allPS)
            {
                var main = ps.main;
                float total = main.duration + main.startLifetime.constantMax;
                if (total > maxLifetime)
                    maxLifetime = total;
            }

            int totalFrames = Mathf.CeilToInt(maxLifetime * fps);
            if (totalFrames <= 0) totalFrames = 1;

            float dt = 1f / fps;

            // Reset all systems
            foreach (var ps in allPS)
            {
                ps.useAutoRandomSeed = false;
                ps.randomSeed = 42;
                ps.Clear();
                ps.Simulate(0f, false, true);
            }

            Bounds combined = new Bounds(root.transform.position, Vector3.zero);
            bool boundsInitialized = false;
            var particles = new ParticleSystem.Particle[0];

            for (int f = 0; f < totalFrames; f++)
            {
                // Step each PS independently to accumulate time
                foreach (var ps in allPS)
                {
                    ps.Simulate(dt, false, false);
                }

                // Sample particle positions + sizes
                foreach (var ps in allPS)
                {
                    int count = ps.particleCount;
                    if (count == 0) continue;
                    if (particles.Length < count)
                        particles = new ParticleSystem.Particle[count];
                    ps.GetParticles(particles, count);

                    for (int i = 0; i < count; i++)
                    {
                        Vector3 pos = particles[i].position;
                        float halfSize = particles[i].GetCurrentSize(ps) * 0.5f;
                        var pBounds = new Bounds(pos, new Vector3(halfSize * 2f, halfSize * 2f, 0f));

                        if (!boundsInitialized)
                        {
                            combined = pBounds;
                            boundsInitialized = true;
                        }
                        else
                        {
                            combined.Encapsulate(pBounds);
                        }
                    }
                }
            }

            if (!boundsInitialized)
                combined = new Bounds(root.transform.position, Vector3.one);

            // Apply padding
            combined.size *= Padding;

            // Calculate base resolution preserving aspect ratio
            float width = combined.size.x;
            float height = combined.size.y;
            int baseW, baseH;

            if (width >= height)
            {
                baseH = BaseShortEdge;
                baseW = Mathf.CeilToInt(BaseShortEdge * (width / height));
            }
            else
            {
                baseW = BaseShortEdge;
                baseH = Mathf.CeilToInt(BaseShortEdge * (height / width));
            }

            // Ensure even dimensions
            baseW = (baseW + 1) & ~1;
            baseH = (baseH + 1) & ~1;

            return new BoundsResult
            {
                MaxBounds = combined,
                BaseWidth = baseW,
                BaseHeight = baseH,
                TotalFrames = totalFrames
            };
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/BoundsCalculator.cs
git commit -m "feat: add BoundsCalculator for particle lifecycle bounds scanning"
```

---

### Task 3: ParticleCapturer

**Files:**
- Create: `Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleCapturer.cs`

- [ ] **Step 1: Create ParticleCapturer.cs**

This class manages the offscreen Camera + RenderTexture setup and provides two modes of operation:
1. `CaptureAllFrames()` — returns a `List<Texture2D>` of all frames (used for export)
2. Single-frame update support for real-time preview (via `SetupPreview` / `StepAndRender` / `CleanupPreview`)

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public class ParticleCapturer
    {
        private GameObject _instance;
        private Camera _camera;
        private RenderTexture _rt;
        private ParticleSystem[] _allPS;
        private int _fps;
        private int _totalFrames;
        private int _currentFrame;
        private float _currentTime;
        private bool _isSetup;

        public int TotalFrames => _totalFrames;
        public int CurrentFrame => _currentFrame;
        public float CurrentTime => _currentTime;
        public RenderTexture PreviewTexture => _rt;

        public void Setup(GameObject prefab, BoundsResult boundsResult, int fps, float scale)
        {
            Cleanup();

            _fps = fps;
            _totalFrames = boundsResult.TotalFrames;
            _currentFrame = 0;
            _currentTime = 0f;

            int texW = Mathf.CeilToInt(boundsResult.BaseWidth * scale);
            int texH = Mathf.CeilToInt(boundsResult.BaseHeight * scale);
            // Ensure even
            texW = (texW + 1) & ~1;
            texH = (texH + 1) & ~1;
            if (texW < 2) texW = 2;
            if (texH < 2) texH = 2;

            // Instantiate prefab off-screen
            _instance = Object.Instantiate(prefab);
            _instance.transform.position = Vector3.zero;
            _instance.hideFlags = HideFlags.HideAndDontSave;

            _allPS = _instance.GetComponentsInChildren<ParticleSystem>();
            foreach (var ps in _allPS)
            {
                ps.useAutoRandomSeed = false;
                ps.randomSeed = 42;
            }

            // Create RenderTexture
            _rt = new RenderTexture(texW, texH, 0, RenderTextureFormat.ARGBFloat);
            _rt.hideFlags = HideFlags.HideAndDontSave;
            _rt.Create();

            // Create offscreen camera
            var camGo = new GameObject("__ParticleCaptureCamera__");
            camGo.hideFlags = HideFlags.HideAndDontSave;
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _camera.cullingMask = -1; // render all layers
            _camera.targetTexture = _rt;
            _camera.enabled = false; // we call Render() manually

            // Position camera based on bounds
            Bounds b = boundsResult.MaxBounds;
            _camera.transform.position = new Vector3(b.center.x, b.center.y, -10f);
            _camera.orthographicSize = b.extents.y;
            _camera.aspect = (float)texW / texH;

            _isSetup = true;
            ResetSimulation();
        }

        public void ResetSimulation()
        {
            if (!_isSetup) return;
            _currentFrame = 0;
            _currentTime = 0f;
            foreach (var ps in _allPS)
            {
                ps.Clear();
                ps.Simulate(0f, false, true);
            }
            RenderCurrentFrame();
        }

        public void StepAndRender()
        {
            if (!_isSetup || _currentFrame >= _totalFrames) return;
            float dt = 1f / _fps;
            foreach (var ps in _allPS)
            {
                ps.Simulate(dt, false, false);
            }
            _currentFrame++;
            _currentTime += dt;
            RenderCurrentFrame();
        }

        public void SeekToFrame(int frame)
        {
            if (!_isSetup) return;
            frame = Mathf.Clamp(frame, 0, _totalFrames - 1);

            // Re-simulate from start to target frame
            foreach (var ps in _allPS)
            {
                ps.Clear();
                ps.Simulate(0f, false, true);
            }
            float dt = 1f / _fps;
            for (int i = 0; i < frame; i++)
            {
                foreach (var ps in _allPS)
                {
                    ps.Simulate(dt, false, false);
                }
            }
            _currentFrame = frame;
            _currentTime = frame * dt;
            RenderCurrentFrame();
        }

        private void RenderCurrentFrame()
        {
            if (_camera != null)
                _camera.Render();
        }

        public Texture2D ReadCurrentFrame()
        {
            if (_rt == null) return null;
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        public List<Texture2D> CaptureAllFrames()
        {
            if (!_isSetup) return new List<Texture2D>();
            ResetSimulation();

            var frames = new List<Texture2D>(_totalFrames);
            // Capture frame 0
            frames.Add(ReadCurrentFrame());

            for (int i = 1; i < _totalFrames; i++)
            {
                StepAndRender();
                frames.Add(ReadCurrentFrame());
            }
            return frames;
        }

        public void Cleanup()
        {
            _isSetup = false;
            if (_instance != null)
                Object.DestroyImmediate(_instance);
            if (_camera != null)
                Object.DestroyImmediate(_camera.gameObject);
            if (_rt != null)
            {
                _rt.Release();
                Object.DestroyImmediate(_rt);
            }
            _instance = null;
            _camera = null;
            _rt = null;
            _allPS = null;
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleCapturer.cs
git commit -m "feat: add ParticleCapturer for offscreen particle rendering"
```

---

### Task 4: SpriteSheetPacker

**Files:**
- Create: `Assets/UnityScience/Editor/ParticleToSpriteSheet/SpriteSheetPacker.cs`

- [ ] **Step 1: Create SpriteSheetPacker.cs**

Handles exporting captured frames as individual PNGs, a packed sprite sheet, or both.

```csharp
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public enum ExportFormat
    {
        IndividualPNGs,
        SpriteSheet,
        Both
    }

    public static class SpriteSheetPacker
    {
        public static string[] ExportFrames(
            List<Texture2D> frames,
            string prefabName,
            string exportDir,
            ExportFormat format,
            int fps,
            int sheetColumns = 0)
        {
            if (frames == null || frames.Count == 0)
                return new string[0];

            string outputDir = Path.Combine(exportDir, prefabName);
            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var exportedFiles = new List<string>();

            if (format == ExportFormat.IndividualPNGs || format == ExportFormat.Both)
            {
                ExportIndividualPNGs(frames, prefabName, outputDir, exportedFiles);
            }

            if (format == ExportFormat.SpriteSheet || format == ExportFormat.Both)
            {
                ExportSpriteSheet(frames, prefabName, outputDir, fps, sheetColumns, exportedFiles);
            }

            AssetDatabase.Refresh();
            return exportedFiles.ToArray();
        }

        private static void ExportIndividualPNGs(
            List<Texture2D> frames,
            string prefabName,
            string outputDir,
            List<string> exportedFiles)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                byte[] png = frames[i].EncodeToPNG();
                string fileName = $"{prefabName}_frame_{i:D3}.png";
                string filePath = Path.Combine(outputDir, fileName);
                File.WriteAllBytes(filePath, png);
                exportedFiles.Add(filePath);

                EditorUtility.DisplayProgressBar(
                    "Exporting PNGs",
                    $"Frame {i + 1}/{frames.Count}",
                    (float)(i + 1) / frames.Count);
            }
            EditorUtility.ClearProgressBar();
        }

        private static void ExportSpriteSheet(
            List<Texture2D> frames,
            string prefabName,
            string outputDir,
            int fps,
            int sheetColumns,
            List<string> exportedFiles)
        {
            int frameW = frames[0].width;
            int frameH = frames[0].height;
            int count = frames.Count;

            int cols = sheetColumns > 0 ? sheetColumns : Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / cols);

            var sheet = new Texture2D(cols * frameW, rows * frameH, TextureFormat.RGBA32, false);

            // Fill with transparent
            var clearPixels = new Color[sheet.width * sheet.height];
            sheet.SetPixels(clearPixels);

            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = rows - 1 - (i / cols); // top-to-bottom, left-to-right
                int x = col * frameW;
                int y = row * frameH;
                sheet.SetPixels(x, y, frameW, frameH, frames[i].GetPixels());

                EditorUtility.DisplayProgressBar(
                    "Packing Sprite Sheet",
                    $"Frame {i + 1}/{count}",
                    (float)(i + 1) / count);
            }
            sheet.Apply();
            EditorUtility.ClearProgressBar();

            // Save sheet PNG
            byte[] sheetPng = sheet.EncodeToPNG();
            string sheetPath = Path.Combine(outputDir, $"{prefabName}_sheet.png");
            File.WriteAllBytes(sheetPath, sheetPng);
            exportedFiles.Add(sheetPath);

            // Save JSON metadata
            string json = JsonUtility.ToJson(new SheetMetadata
            {
                frameCount = count,
                columns = cols,
                rows = rows,
                frameWidth = frameW,
                frameHeight = frameH,
                fps = fps
            }, true);
            string jsonPath = Path.Combine(outputDir, $"{prefabName}_sheet.json");
            File.WriteAllText(jsonPath, json);
            exportedFiles.Add(jsonPath);

            Object.DestroyImmediate(sheet);
        }

        [System.Serializable]
        private struct SheetMetadata
        {
            public int frameCount;
            public int columns;
            public int rows;
            public int frameWidth;
            public int frameHeight;
            public int fps;
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/SpriteSheetPacker.cs
git commit -m "feat: add SpriteSheetPacker for PNG and sprite sheet export"
```

---

### Task 5: FrameSequencePreview

**Files:**
- Create: `Assets/UnityScience/Editor/ParticleToSpriteSheet/FrameSequencePreview.cs`

- [ ] **Step 1: Create FrameSequencePreview.cs**

Manages loading exported frame textures and providing playback state for the right-side preview panel.

```csharp
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public class FrameSequencePreview
    {
        private List<Texture2D> _frames = new List<Texture2D>();
        private int _currentFrame;
        private int _fps = 30;
        private bool _isPlaying;
        private double _lastFrameTime;

        public bool HasFrames => _frames.Count > 0;
        public int FrameCount => _frames.Count;
        public int CurrentFrameIndex => _currentFrame;
        public bool IsPlaying => _isPlaying;

        public Texture2D CurrentTexture =>
            _frames.Count > 0 ? _frames[_currentFrame] : null;

        public void LoadFrames(List<Texture2D> frames, int fps)
        {
            Clear();
            _frames = new List<Texture2D>(frames);
            _fps = fps;
            _currentFrame = 0;
            _isPlaying = false;
        }

        public void LoadFromDirectory(string directory, string prefabName, int fps)
        {
            Clear();
            _fps = fps;

            int index = 0;
            while (true)
            {
                string path = Path.Combine(directory, prefabName,
                    $"{prefabName}_frame_{index:D3}.png");
                if (!File.Exists(path)) break;

                byte[] data = File.ReadAllBytes(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(data);
                tex.hideFlags = HideFlags.HideAndDontSave;
                _frames.Add(tex);
                index++;
            }

            _currentFrame = 0;
            _isPlaying = false;
        }

        public void Play()
        {
            if (_frames.Count == 0) return;
            _isPlaying = true;
            _lastFrameTime = EditorTimeHelper.Time;
        }

        public void Pause() => _isPlaying = false;

        public void Reset()
        {
            _currentFrame = 0;
            _isPlaying = false;
        }

        public void SetFrame(int frame)
        {
            _currentFrame = Mathf.Clamp(frame, 0, Mathf.Max(0, _frames.Count - 1));
        }

        public void Update()
        {
            if (!_isPlaying || _frames.Count == 0) return;

            double now = EditorTimeHelper.Time;
            double elapsed = now - _lastFrameTime;
            double frameInterval = 1.0 / _fps;

            if (elapsed >= frameInterval)
            {
                _currentFrame = (_currentFrame + 1) % _frames.Count;
                _lastFrameTime = now;
            }
        }

        public void Clear()
        {
            foreach (var tex in _frames)
            {
                if (tex != null)
                    Object.DestroyImmediate(tex);
            }
            _frames.Clear();
            _currentFrame = 0;
            _isPlaying = false;
        }
    }

    // Thin wrapper so preview code doesn't depend on UnityEditor directly
    public static class EditorTimeHelper
    {
        public static double Time =>
#if UNITY_EDITOR
            UnityEditor.EditorApplication.timeSinceStartup;
#else
            0.0;
#endif
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/FrameSequencePreview.cs
git commit -m "feat: add FrameSequencePreview for exported frame playback"
```

---

### Task 6: ParticleToSpriteSheetWindow — EditorWindow

**Files:**
- Create: `Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheetWindow.cs`

- [ ] **Step 1: Create the EditorWindow**

This is the main UI. It wires together all components: settings area, dual preview panels, and export button.

```csharp
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public class ParticleToSpriteSheetWindow : EditorWindow
    {
        // --- Settings ---
        private GameObject _prefab;
        private GameObject _prevPrefab;
        private int _fps = 30;
        private float _scale = 1f;
        private ExportFormat _exportFormat = ExportFormat.Both;
        private int _sheetColumns = 0; // 0 = auto
        private string _exportDir = "Assets/Export/SpriteSheets";

        // --- State ---
        private BoundsResult _boundsResult;
        private ParticleCapturer _capturer = new ParticleCapturer();
        private FrameSequencePreview _framePreview = new FrameSequencePreview();
        private bool _realtimePlaying;
        private double _lastRealtimeStep;
        private Texture2D _checkerTex;
        private bool _needsRecalc = true;

        [MenuItem("Tools/UnityScience/Particle To Sprite Sheet")]
        public static void ShowWindow()
        {
            var win = GetWindow<ParticleToSpriteSheetWindow>("Particle To SpriteSheet");
            win.minSize = new Vector2(600, 500);
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
            _checkerTex = CreateCheckerTexture(16, 16, 8);
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            _capturer.Cleanup();
            _framePreview.Clear();
            if (_checkerTex != null)
                DestroyImmediate(_checkerTex);
        }

        private void OnEditorUpdate()
        {
            // Drive real-time preview
            if (_realtimePlaying && _capturer.PreviewTexture != null)
            {
                double now = EditorApplication.timeSinceStartup;
                if (now - _lastRealtimeStep >= 1.0 / _fps)
                {
                    if (_capturer.CurrentFrame >= _capturer.TotalFrames - 1)
                        _capturer.ResetSimulation();
                    else
                        _capturer.StepAndRender();
                    _lastRealtimeStep = now;
                    Repaint();
                }
            }

            // Drive frame sequence preview
            if (_framePreview.IsPlaying)
            {
                _framePreview.Update();
                Repaint();
            }
        }

        private void OnGUI()
        {
            DrawSettingsArea();
            DrawPreviewArea();
            DrawExportArea();
        }

        // ======================= SETTINGS =======================

        private void DrawSettingsArea()
        {
            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            _prefab = (GameObject)EditorGUILayout.ObjectField(
                "Particle Prefab", _prefab, typeof(GameObject), false);

            _fps = Mathf.Clamp(EditorGUILayout.IntField("Frame Rate (fps)", _fps), 1, 120);

            _scale = EditorGUILayout.Slider("Scale", _scale, 0.25f, 4f);

            if (EditorGUI.EndChangeCheck())
                _needsRecalc = true;

            // Handle prefab change
            if (_prefab != _prevPrefab)
            {
                _prevPrefab = _prefab;
                _needsRecalc = true;
                _framePreview.Clear();
                _realtimePlaying = false;
            }

            // Recalculate if needed
            if (_needsRecalc && _prefab != null)
            {
                RecalculateBounds();
                _needsRecalc = false;
            }

            // Show computed resolution
            if (_prefab != null && _boundsResult.TotalFrames > 0)
            {
                int w = Mathf.CeilToInt(_boundsResult.BaseWidth * _scale);
                int h = Mathf.CeilToInt(_boundsResult.BaseHeight * _scale);
                w = (w + 1) & ~1;
                h = (h + 1) & ~1;
                EditorGUILayout.LabelField("Output Resolution",
                    $"{w} x {h}  ({_boundsResult.TotalFrames} frames)");
            }

            _exportFormat = (ExportFormat)EditorGUILayout.EnumPopup("Export Format", _exportFormat);

            if (_exportFormat != ExportFormat.IndividualPNGs)
            {
                _sheetColumns = EditorGUILayout.IntField(
                    new GUIContent("Sheet Columns", "0 = auto (square-ish)"),
                    _sheetColumns);
                _sheetColumns = Mathf.Max(0, _sheetColumns);
            }

            EditorGUILayout.BeginHorizontal();
            _exportDir = EditorGUILayout.TextField("Export Directory", _exportDir);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
            {
                string dir = EditorUtility.OpenFolderPanel("Select Export Directory",
                    _exportDir, "");
                if (!string.IsNullOrEmpty(dir))
                {
                    // Convert to project-relative path if inside Assets
                    string projectPath = Application.dataPath;
                    if (dir.StartsWith(projectPath))
                        dir = "Assets" + dir.Substring(projectPath.Length);
                    _exportDir = dir;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
        }

        // ======================= PREVIEW =======================

        private void DrawPreviewArea()
        {
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);

            Rect previewRect = GUILayoutUtility.GetRect(
                GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true));

            if (previewRect.width < 1 || previewRect.height < 1) return;

            float halfW = previewRect.width * 0.5f - 2f;
            Rect leftRect = new Rect(previewRect.x, previewRect.y,
                halfW, previewRect.height);
            Rect rightRect = new Rect(previewRect.x + halfW + 4f, previewRect.y,
                halfW, previewRect.height);

            DrawRealtimePreviewPanel(leftRect);
            DrawFramePlaybackPanel(rightRect);
        }

        private void DrawRealtimePreviewPanel(Rect rect)
        {
            GUI.Box(rect, GUIContent.none);

            float controlH = 24f;
            float labelH = 18f;
            Rect labelRect = new Rect(rect.x + 4, rect.y + 2, rect.width - 8, labelH);
            Rect texRect = new Rect(rect.x + 4, rect.y + labelH + 4,
                rect.width - 8, rect.height - controlH - labelH - 12);
            Rect ctrlRect = new Rect(rect.x + 4, rect.yMax - controlH - 4,
                rect.width - 8, controlH);

            GUI.Label(labelRect, "Real-time Preview", EditorStyles.boldLabel);

            if (_capturer.PreviewTexture != null)
            {
                // Checker background
                GUI.DrawTextureWithTexCoords(texRect, _checkerTex,
                    new Rect(0, 0, texRect.width / 16f, texRect.height / 16f));
                // Draw the preview, fitting aspect ratio
                DrawTextureFitted(texRect, _capturer.PreviewTexture);

                // Controls
                GUILayout.BeginArea(ctrlRect);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(_realtimePlaying ? "||" : "\u25B6", GUILayout.Width(30)))
                    _realtimePlaying = !_realtimePlaying;
                if (GUILayout.Button("Reset", GUILayout.Width(45)))
                {
                    _realtimePlaying = false;
                    _capturer.ResetSimulation();
                }
                EditorGUI.BeginChangeCheck();
                int seekFrame = EditorGUILayout.IntSlider(
                    _capturer.CurrentFrame, 0,
                    Mathf.Max(0, _capturer.TotalFrames - 1));
                if (EditorGUI.EndChangeCheck())
                {
                    _realtimePlaying = false;
                    _capturer.SeekToFrame(seekFrame);
                }
                EditorGUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            else
            {
                GUI.Label(texRect, "Drag a particle prefab above",
                    GetCenteredStyle());
            }
        }

        private void DrawFramePlaybackPanel(Rect rect)
        {
            GUI.Box(rect, GUIContent.none);

            float controlH = 24f;
            float labelH = 18f;
            Rect labelRect = new Rect(rect.x + 4, rect.y + 2, rect.width - 8, labelH);
            Rect texRect = new Rect(rect.x + 4, rect.y + labelH + 4,
                rect.width - 8, rect.height - controlH - labelH - 12);
            Rect ctrlRect = new Rect(rect.x + 4, rect.yMax - controlH - 4,
                rect.width - 8, controlH);

            GUI.Label(labelRect, "Frame Playback", EditorStyles.boldLabel);

            if (_framePreview.HasFrames)
            {
                // Checker background
                GUI.DrawTextureWithTexCoords(texRect, _checkerTex,
                    new Rect(0, 0, texRect.width / 16f, texRect.height / 16f));
                DrawTextureFitted(texRect, _framePreview.CurrentTexture);

                // Controls
                GUILayout.BeginArea(ctrlRect);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(_framePreview.IsPlaying ? "||" : "\u25B6",
                    GUILayout.Width(30)))
                {
                    if (_framePreview.IsPlaying) _framePreview.Pause();
                    else _framePreview.Play();
                }
                if (GUILayout.Button("Reset", GUILayout.Width(45)))
                    _framePreview.Reset();
                EditorGUI.BeginChangeCheck();
                int frame = EditorGUILayout.IntSlider(
                    _framePreview.CurrentFrameIndex, 0,
                    Mathf.Max(0, _framePreview.FrameCount - 1));
                if (EditorGUI.EndChangeCheck())
                {
                    _framePreview.Pause();
                    _framePreview.SetFrame(frame);
                }
                GUILayout.Label($"{_framePreview.CurrentFrameIndex + 1}/{_framePreview.FrameCount}",
                    GUILayout.Width(60));
                EditorGUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            else
            {
                GUI.Label(texRect, "Not exported yet", GetCenteredStyle());
            }
        }

        // ======================= EXPORT =======================

        private void DrawExportArea()
        {
            EditorGUILayout.Space(4);
            GUI.enabled = _prefab != null && _boundsResult.TotalFrames > 0;
            if (GUILayout.Button("Export", GUILayout.Height(30)))
            {
                DoExport();
            }
            GUI.enabled = true;
        }

        private void DoExport()
        {
            var frames = _capturer.CaptureAllFrames();
            if (frames.Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "No frames captured.", "OK");
                return;
            }

            string prefabName = _prefab.name;
            var exported = SpriteSheetPacker.ExportFrames(
                frames, prefabName, _exportDir, _exportFormat, _fps, _sheetColumns);

            // Load exported frames into playback preview
            _framePreview.LoadFrames(frames, _fps);

            // Don't destroy frames — they're now owned by _framePreview
            EditorUtility.DisplayDialog("Export Complete",
                $"Exported {exported.Length} files to:\n{_exportDir}/{prefabName}/", "OK");
        }

        // ======================= HELPERS =======================

        private void RecalculateBounds()
        {
            if (_prefab == null) return;
            var tempInstance = Instantiate(_prefab);
            tempInstance.hideFlags = HideFlags.HideAndDontSave;
            tempInstance.transform.position = Vector3.zero;
            _boundsResult = BoundsCalculator.Calculate(tempInstance, _fps);
            DestroyImmediate(tempInstance);

            _capturer.Setup(_prefab, _boundsResult, _fps, _scale);
            _realtimePlaying = false;
        }

        private void DrawTextureFitted(Rect rect, Texture tex)
        {
            if (tex == null) return;
            float aspect = (float)tex.width / tex.height;
            float rectAspect = rect.width / rect.height;
            Rect fitted;
            if (aspect > rectAspect)
            {
                float h = rect.width / aspect;
                fitted = new Rect(rect.x, rect.y + (rect.height - h) * 0.5f,
                    rect.width, h);
            }
            else
            {
                float w = rect.height * aspect;
                fitted = new Rect(rect.x + (rect.width - w) * 0.5f, rect.y,
                    w, rect.height);
            }
            GUI.DrawTexture(fitted, tex, ScaleMode.ScaleToFit);
        }

        private static Texture2D CreateCheckerTexture(int w, int h, int cellSize)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            var c0 = new Color(0.8f, 0.8f, 0.8f, 1f);
            var c1 = new Color(0.6f, 0.6f, 0.6f, 1f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool even = ((x / cellSize) + (y / cellSize)) % 2 == 0;
                tex.SetPixel(x, y, even ? c0 : c1);
            }
            tex.Apply();
            return tex;
        }

        private GUIStyle _centeredStyle;
        private GUIStyle GetCenteredStyle()
        {
            if (_centeredStyle == null)
            {
                _centeredStyle = new GUIStyle(GUI.skin.label);
                _centeredStyle.alignment = TextAnchor.MiddleCenter;
                _centeredStyle.fontSize = 14;
            }
            return _centeredStyle;
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheetWindow.cs
git commit -m "feat: add ParticleToSpriteSheetWindow editor window"
```

---

### Task 7: Integration Verification

- [ ] **Step 1: Verify all files exist**

```bash
ls -la Assets/UnityScience/Editor/ParticleToSpriteSheet/
```

Expected output: 6 files (`.asmdef`, `BoundsCalculator.cs`, `ParticleCapturer.cs`, `SpriteSheetPacker.cs`, `FrameSequencePreview.cs`, `ParticleToSpriteSheetWindow.cs`)

- [ ] **Step 2: Verify no compile errors**

Open Unity Editor, wait for domain reload. Check Console window for errors in the `ParticleToSpriteSheet` assembly.

- [ ] **Step 3: Verify menu item**

In Unity Editor: `Tools > UnityScience > Particle To Sprite Sheet` — should open the window.

- [ ] **Step 4: Manual smoke test**

1. Create a test particle prefab (any simple ParticleSystem)
2. Drag into the Particle Prefab slot
3. Verify auto-size calculates and shows output resolution
4. Adjust scale slider — resolution updates
5. Press Play in real-time preview — particles animate
6. Press Export — files created in export directory
7. Frame Playback panel shows exported frames
8. Compare left (real-time) and right (exported) visually

- [ ] **Step 5: Final commit**

```bash
git add -A Assets/UnityScience/Editor/ParticleToSpriteSheet/
git commit -m "feat: complete Particle to Sprite Sheet editor tool"
```
