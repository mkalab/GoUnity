using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ServerConfig : MonoBehaviour
{
    public static ServerConfig Instance { get; private set; }

    [Header("Server Host")]
    [Tooltip("Chỉ điền host:port, KHÔNG kèm scheme (http/ws). VD: 192.168.1.61:5156")]
    [SerializeField] private string host = "192.168.1.61:5156";

    [Header("Dùng HTTPS/WSS")]
    [SerializeField] private bool useSecure = false;

    void Awake()
    {
        if(Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>VD: "http://192.168.1.61:5156" — dùng cho UnityWebRequest (AccountManager).</summary>
    public string HttpBaseUrl => $"{(useSecure ? "https" : "http")}://{host}";

    /// <summary>VD: "192.168.1.61:5156" — dùng cho WebSocket (NetworkManager).</summary>
    public string WsHost => host;

    /// <summary>VD: "wss://..." hoặc "ws://..." — scheme đầy đủ nếu cần dùng trực tiếp.</summary>
    public string WsScheme => useSecure ? "wss" : "ws";
}
