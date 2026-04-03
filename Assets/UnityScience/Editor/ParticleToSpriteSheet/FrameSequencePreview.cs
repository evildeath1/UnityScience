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
