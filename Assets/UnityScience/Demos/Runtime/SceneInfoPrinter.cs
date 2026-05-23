using UnityEngine;

/// <summary>
/// 场景启动时在控制台打印使用说明
/// </summary>
public class SceneInfoPrinter : MonoBehaviour
{
    [TextArea(5, 20)]
    public string message;

    private void Start()
    {
        if (!string.IsNullOrEmpty(message))
            Debug.Log(message);
    }
}
