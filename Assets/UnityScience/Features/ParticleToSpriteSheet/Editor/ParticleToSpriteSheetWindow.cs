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
        private bool _generateSDF = false;
        private float _sdfMaxDistance = 16f;

        // --- State ---
        private BoundsResult _boundsResult;
        private ParticleCapturer _capturer = new ParticleCapturer();
        private FrameSequencePreview _framePreview = new FrameSequencePreview();
        private bool _realtimePlaying;
        private double _lastRealtimeStep;
        private Texture2D _checkerTex;
        private bool _needsRecalc = true;

        [MenuItem("Tools/UnityScience/ParticleToSpriteSheet/Open Window")]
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
                    string projectPath = Application.dataPath;
                    if (dir.StartsWith(projectPath))
                        dir = "Assets" + dir.Substring(projectPath.Length);
                    _exportDir = dir;
                }
            }
            EditorGUILayout.EndHorizontal();

            _generateSDF = EditorGUILayout.Toggle(
                new GUIContent("Generate SDF", "Generate signed distance field sprite sheet alongside color sheet"),
                _generateSDF);
            if (_generateSDF)
            {
                EditorGUI.indentLevel++;
                _sdfMaxDistance = EditorGUILayout.FloatField(
                    new GUIContent("SDF Max Distance", "Maximum distance in pixels for SDF normalization"),
                    _sdfMaxDistance);
                _sdfMaxDistance = Mathf.Max(1f, _sdfMaxDistance);
                EditorGUI.indentLevel--;
            }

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
                frames, prefabName, _exportDir, _exportFormat, _fps, _sheetColumns,
                _generateSDF, _sdfMaxDistance);

            // Load exported frames into playback preview
            _framePreview.LoadFrames(frames, _fps);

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
