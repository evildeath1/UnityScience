using System.Collections.Generic;
using System.IO;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

namespace UnityScience.Editor.SpineGPUAnimation
{
    public class SpineGPUAnimationBaker : EditorWindow
    {
        private SkeletonDataAsset _skeletonDataAsset;
        private int _fps = 30;
        private string _outputPath = "Assets/BakedAnimations";

        private List<string> _animNames = new List<string>();
        private List<bool> _animSelected = new List<bool>();

        private SkeletonDataAsset _prevAsset;
        private Vector2 _scrollPos;

        [MenuItem("Tools/UnityScience/SpineGPUAnimation/Bake Animation")]
        public static void ShowWindow()
        {
            var win = GetWindow<SpineGPUAnimationBaker>("Spine GPU Anim Baker");
            win.minSize = new Vector2(400, 350);
        }

        private void OnGUI()
        {
            DrawSettings();
            DrawAnimationList();
            DrawBakeButton();
        }

        private void DrawSettings()
        {
            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);

            _skeletonDataAsset = (SkeletonDataAsset)EditorGUILayout.ObjectField(
                "Skeleton Data Asset", _skeletonDataAsset, typeof(SkeletonDataAsset), false);

            if (_skeletonDataAsset != _prevAsset)
            {
                _prevAsset = _skeletonDataAsset;
                RefreshAnimationList();
            }

            _fps = Mathf.Clamp(EditorGUILayout.IntField("Sample FPS", _fps), 1, 120);

            EditorGUILayout.BeginHorizontal();
            _outputPath = EditorGUILayout.TextField("Output Path", _outputPath);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
            {
                string dir = EditorUtility.OpenFolderPanel("Select Output Directory", _outputPath, "");
                if (!string.IsNullOrEmpty(dir))
                {
                    string projectPath = Application.dataPath;
                    if (dir.StartsWith(projectPath))
                        dir = "Assets" + dir.Substring(projectPath.Length);
                    _outputPath = dir;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
        }

        private void DrawAnimationList()
        {
            if (_skeletonDataAsset == null) return;

            EditorGUILayout.LabelField("Animations", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select All"))
                for (int i = 0; i < _animSelected.Count; i++) _animSelected[i] = true;
            if (GUILayout.Button("Deselect All"))
                for (int i = 0; i < _animSelected.Count; i++) _animSelected[i] = false;
            EditorGUILayout.EndHorizontal();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.MaxHeight(200));
            for (int i = 0; i < _animNames.Count; i++)
            {
                _animSelected[i] = EditorGUILayout.ToggleLeft(_animNames[i], _animSelected[i]);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);
        }

        private void DrawBakeButton()
        {
            GUI.enabled = _skeletonDataAsset != null && HasSelectedAnimations();
            if (GUILayout.Button("Bake", GUILayout.Height(30)))
            {
                DoBake();
            }
            GUI.enabled = true;
        }

        private void DoBake()
        {
            var selectedAnims = new List<string>();
            for (int i = 0; i < _animNames.Count; i++)
            {
                if (_animSelected[i])
                    selectedAnims.Add(_animNames[i]);
            }

            if (selectedAnims.Count == 0) return;

            string name = _skeletonDataAsset.name;
            string dir = Path.Combine(_outputPath, name);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            EditorUtility.DisplayProgressBar("Baking", "Baking bone animations...", 0.2f);
            BakeResult result = SpineBoneTextureBaker.Bake(_skeletonDataAsset, selectedAnims, _fps);

            EditorUtility.DisplayProgressBar("Baking", "Extracting mesh...", 0.6f);
            Mesh bakedMesh = SpineMeshBaker.BakeMesh(_skeletonDataAsset);

            EditorUtility.DisplayProgressBar("Baking", "Saving assets...", 0.8f);

            string texPath = Path.Combine(dir, $"{name}_AnimTex.asset");
            string meshPath = Path.Combine(dir, $"{name}_Mesh.asset");
            string dataPath = Path.Combine(dir, $"{name}_AnimData.asset");
            string matPath = Path.Combine(dir, $"{name}_Mat.mat");

            AssetDatabase.CreateAsset(result.animTexture, texPath);
            AssetDatabase.CreateAsset(bakedMesh, meshPath);
            AssetDatabase.CreateAsset(result.animData, dataPath);

            var shader = Shader.Find("UnityScience/SpineGPUSkinning");
            if (shader != null)
            {
                var material = new Material(shader);
                material.SetTexture("_AnimTex", result.animTexture);
                AssetDatabase.CreateAsset(material, matPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.ClearProgressBar();

            EditorUtility.DisplayDialog("Bake Complete",
                $"Baked {selectedAnims.Count} animations ({result.animData.boneCount} bones)\n" +
                $"Texture: {result.animTexture.width}x{result.animTexture.height}\n" +
                $"Output: {dir}/", "OK");
        }

        private void RefreshAnimationList()
        {
            _animNames.Clear();
            _animSelected.Clear();

            if (_skeletonDataAsset == null) return;

            var skeletonData = _skeletonDataAsset.GetSkeletonData(true);
            if (skeletonData == null) return;

            var anims = skeletonData.Animations;
            for (int i = 0; i < anims.Count; i++)
            {
                _animNames.Add(anims.Items[i].Name);
                _animSelected.Add(true);
            }
        }

        private bool HasSelectedAnimations()
        {
            for (int i = 0; i < _animSelected.Count; i++)
            {
                if (_animSelected[i]) return true;
            }
            return false;
        }
    }
}
