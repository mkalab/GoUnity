using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Điều chỉnh âm lượng Music và SFX qua AudioMixer.
/// Lưu setting vào SaveManager (không dùng PlayerPrefs trực tiếp).
/// Gắn trong Settings scene — gọi Set*Volume() từ UI Slider.onValueChanged.
///
/// Yêu cầu AudioMixer:
///   - Tạo 1 AudioMixer asset trong Project
///   - Expose 2 parameter: "MusicVolume" và "SFXVolume"
///   - Gán AudioMixer vào field mixer trong Inspector
/// </summary>
public class AudioSettingsController : MonoBehaviour
{
    [SerializeField] private AudioMixer mixer;

    private const string MixerMusicParam = "MusicVolume";
    private const string MixerSFXParam   = "SFXVolume";

    void Start()
    {
        // Áp dụng setting đã lưu khi vào scene — không để mixer về default 0dB mỗi lần
        ApplyToMixer(MixerMusicParam, SaveManager.Instance.Data.musicVolume);
        ApplyToMixer(MixerSFXParam,   SaveManager.Instance.Data.sfxVolume);
    }

    // ── Public — bind vào Slider.onValueChanged trong Inspector ──────────────

    public void SetMusicVolume(float linear01)
    {
        SaveManager.Instance.Data.musicVolume = linear01;
        SaveManager.Instance.Save();
        ApplyToMixer(MixerMusicParam, linear01);
    }

    public void SetSFXVolume(float linear01)
    {
        SaveManager.Instance.Data.sfxVolume = linear01;
        SaveManager.Instance.Save();
        ApplyToMixer(MixerSFXParam, linear01);
    }

    // ── Internal ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Chuyển đổi linear (0–1) → decibel (−80 to 0 dB) trước khi gán vào mixer.
    /// AudioMixer dùng thang dB; 0 linear = silence = −80dB (không thể log(0)).
    /// </summary>
    private void ApplyToMixer(string param, float linear01)
    {
        float dB = linear01 > 0.0001f ? Mathf.Log10(linear01) * 20f : -80f;
        mixer.SetFloat(param, dB);
    }
}