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
            texW = (texW + 1) & ~1;
            texH = (texH + 1) & ~1;
            if (texW < 2) texW = 2;
            if (texH < 2) texH = 2;

            _instance = Object.Instantiate(prefab);
            _instance.transform.position = Vector3.zero;
            _instance.hideFlags = HideFlags.HideAndDontSave;

            _allPS = _instance.GetComponentsInChildren<ParticleSystem>();
            foreach (var ps in _allPS)
            {
                ps.useAutoRandomSeed = false;
                ps.randomSeed = 42;
            }

            _rt = new RenderTexture(texW, texH, 0, RenderTextureFormat.ARGBFloat);
            _rt.hideFlags = HideFlags.HideAndDontSave;
            _rt.Create();

            var camGo = new GameObject("__ParticleCaptureCamera__");
            camGo.hideFlags = HideFlags.HideAndDontSave;
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _camera.cullingMask = -1;
            _camera.targetTexture = _rt;
            _camera.enabled = false;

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
