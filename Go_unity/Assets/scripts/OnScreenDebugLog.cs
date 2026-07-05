using UnityEngine;
using System.Text;

/// <summary>
/// Hiện toàn bộ Debug.Log/LogError ngay trên màn hình — dùng để debug build
/// không cần USB debugging. Gắn vào 1 GameObject trong scene đầu (Managers).
/// Xóa script này (hoặc tắt component) trước khi build bản release thật.
/// </summary>
public class OnScreenDebugLog : MonoBehaviour
{
    private readonly StringBuilder _log = new();
    private const int MaxLines = 20;
    private int _lineCount = 0;

    void OnEnable()  => Application.logMessageReceived += HandleLog;
    void OnDisable() => Application.logMessageReceived -= HandleLog;

    private void HandleLog(string message, string stackTrace, LogType type)
    {
        string color = type switch
        {
            LogType.Error     => "red",
            LogType.Exception => "red",
            LogType.Warning   => "yellow",
            _                 => "white"
        };

        _log.Insert(0, $"<color={color}>{message}</color>\n");
        _lineCount++;

        if (_lineCount > MaxLines)
        {
            int cutIndex = _log.ToString().IndexOf('\n', _log.ToString().LastIndexOf('\n', _log.Length / 2));
            if (cutIndex > 0) _log.Length = cutIndex;
            _lineCount = MaxLines;
        }
    }

    void OnGUI()
    {
        GUI.Label(new Rect(10, 10, Screen.width - 20, Screen.height - 20), _log.ToString());
    }
}