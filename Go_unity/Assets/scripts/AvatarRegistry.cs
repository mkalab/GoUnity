using System.Collections.Generic;
using UnityEngine;

public class AvatarRegistry : MonoBehaviour
{
    public static AvatarRegistry Instance { get; private set; }

    [SerializeField] private List<AvatarData> _avatars = new();

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public AvatarData GetById(int avatarId)
    {
        foreach (var a in _avatars)
            if (a.avatarId == avatarId) return a;
        return null;
    }

    public AvatarData GetByIdOrFallback(int avatarId)
    {
        var found = GetById(avatarId);
        if (found != null) return found;
        Debug.LogWarning($"[AvatarRegistry] avatarId={avatarId} không tìm thấy — dùng fallback.");
        return Fallback;
    }

    public AvatarData Fallback => _avatars.Count > 0 ? _avatars[0] : null;
    public IReadOnlyList<AvatarData> All => _avatars;
}