using UnityEditor;
using UnityEngine;

/// <summary>
/// AfterimageEmitter 的极简自定义 Inspector：运行时提供"测试喷发"按钮，便于不写代码即可观察残影。
/// </summary>
[CustomEditor(typeof(AfterimageEmitter))]
public class AfterimageEmitterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("测试喷发（仅运行时）"))
                ((AfterimageEmitter)target).EmitBurst();
        }
        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("进入 PlayMode 后可点击上方按钮手动喷发一个残影。", MessageType.Info);
    }
}
