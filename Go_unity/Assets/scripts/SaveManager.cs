using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }
    private const string PrefKey = "go_save_v1";
    public SaveData Data { get; private set; } = new SaveData();

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Load();
    }

    public void Save()
    {
        PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(Data));
        PlayerPrefs.Save();
        Debug.Log("[SaveManager] Saved");
    }

    private void Load()
    {
        var json = PlayerPrefs.GetString(PrefKey, "");

        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                {
                    Data = JsonUtility.FromJson<SaveData>(json);
                    Debug.Log($"[SaveManager] Loaded - userId={Data.userId[..Mathf.Min(8, Data.userId.Length)]}....");
                    return;
                }
            }
            catch
            {
                Debug.LogWarning("[SaveManager] JSON corrupt - reset ve mac dinh.");
                Data = new SaveData();
            }
        }

        // Không có data mới → thử migrate từ key cũ (người dùng update từ version trước)
        MigrateFromLegacyKeys();
    }

    /// <summary>
    /// Migration 1 lần duy nhất: đọc các PlayerPrefs key riêng lẻ từ version cũ,
    /// gom vào SaveData, lưu lại, rồi xóa key cũ.
    /// Sau khi migrate xong, đoạn này không bao giờ chạy lại (vì go_save_v1 đã có).

    private void MigrateFromLegacyKeys()
    {
        string legacyUserId = PlayerPrefs.GetString("go_user_id", "");
        string legacyPasscode = PlayerPrefs.GetString("go_passcode_cache", "");

        if (string.IsNullOrEmpty(legacyUserId)) return;

        Data.userId = legacyUserId;
        Data.passcode = legacyPasscode;
        // avatarId giữ default = 1, server sẽ trả về đúng khi FetchProfile

        Save();

        PlayerPrefs.DeleteKey("go_user_id");
        PlayerPrefs.DeleteKey("go_passcode_cache");
        PlayerPrefs.Save();

        Debug.Log("[SaveManager] Migration tu legacy keys hoan tat");
    }
}
