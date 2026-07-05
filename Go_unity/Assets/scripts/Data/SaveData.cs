[System.Serializable]
public class SaveData
{
    // ── Account ───────────────────────────────────────────────────────────────
    public string userId   = "";
    public string passcode = "";

    // ── Avatar ────────────────────────────────────────────────────────────────
    public int avatarId = 1;

    // ── Audio ─────────────────────────────────────────────────────────────────
    public float musicVolume = 1f;
    public float sfxVolume   = 1f;
}