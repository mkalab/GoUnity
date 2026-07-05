using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý toàn bộ audio — singleton DontDestroyOnLoad, gắn trên Bootstrap.
///
/// Kiến trúc:
///   - SFX: pool AudioSource tự tạo động, nhận lệnh qua SoundEventChannel (SO).
///   - Music: 1 AudioSource riêng, fade in/out khi đổi bài, nhận lệnh qua MusicChannel.
///
/// Không component nào gọi AudioManager trực tiếp — tất cả raise event lên channel.
/// AudioManager subscribe channel trong OnEnable/OnDisable, tự hủy khi scene thay đổi
/// nhưng vì DontDestroyOnLoad, nó tồn tại suốt vòng đời app.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Music Source (gán trong Inspector)")]
    [SerializeField] private AudioSource musicSource;

    [Header("SFX Pool")]
    [SerializeField] private int poolSize = 10;

    [Header("Event Channels (SO)")]
    [SerializeField] private SoundEventChannel sfxChannel;
    [SerializeField] private SoundEventChannel musicChannel;

    // Pool nội bộ — tạo động bằng AddComponent, không dùng Inspector
    private AudioSource[] _allSfxSources;
    private Queue<AudioSource> _availableSources;
    private int _stealIndex;   // dùng khi pool cạn

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitPool();
    }

    void OnEnable()
    {
        if (sfxChannel   != null) sfxChannel.OnSoundRequested   += PlaySFX;
        if (musicChannel != null) musicChannel.OnSoundRequested += OnMusicRequested;
    }

    void OnDisable()
    {
        if (sfxChannel   != null) sfxChannel.OnSoundRequested   -= PlaySFX;
        if (musicChannel != null) musicChannel.OnSoundRequested -= OnMusicRequested;
    }

    // ── Pool ──────────────────────────────────────────────────────────────────

    void InitPool()
    {
        _allSfxSources    = new AudioSource[poolSize];
        _availableSources = new Queue<AudioSource>(poolSize);

        for (int i = 0; i < poolSize; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            _allSfxSources[i] = src;
            _availableSources.Enqueue(src);
        }
    }

    AudioSource GetAvailableSource()
    {
        if (_availableSources.Count > 0) return _availableSources.Dequeue();

        // Pool cạn — dừng source cũ nhất và tái dùng (circular steal)
        var stolen = _allSfxSources[_stealIndex % poolSize];
        _stealIndex++;
        stolen.Stop();
        return stolen;
    }

    // ── SFX ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Phát một âm thanh một lần (hoặc loop). Gọi trực tiếp hoặc qua SoundEventChannel.
    /// </summary>
    public void PlaySFX(SoundData sound, Vector3? position = null)
    {
        if (sound == null || sound.clips == null || sound.clips.Length == 0) return;

        var source = GetAvailableSource();

        // Cache clip và pitch trước — tránh GetClip()/GetPitch() cho ra giá trị khác nhau
        // nếu gọi lại trong coroutine (random variation).
        var clip  = sound.GetClip();
        var pitch = sound.GetPitch();

        source.clip                  = clip;
        source.volume                = sound.volume;
        source.pitch                 = pitch;
        source.loop                  = sound.loop;
        source.outputAudioMixerGroup = sound.mixerGroup;

        if (position.HasValue)
            source.transform.position = position.Value;

        source.Play();

        if (!sound.loop)
            StartCoroutine(ReturnToPool(source, clip.length / Mathf.Max(pitch, 0.01f)));
    }

    IEnumerator ReturnToPool(AudioSource src, float delay)
    {
        yield return new WaitForSeconds(delay);
        _availableSources.Enqueue(src);
    }

    // ── Music ─────────────────────────────────────────────────────────────────

    private void OnMusicRequested(SoundData music, Vector3? _ = null)
        => PlayMusic(music);

    public void PlayMusic(SoundData music, float fadeDuration = 1f)
    {
        if (music == null) return;
        StartCoroutine(FadeMusic(music, fadeDuration));
    }

    IEnumerator FadeMusic(SoundData newMusic, float duration)
    {
        // Fade out
        float startVol = musicSource.volume;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            musicSource.volume = Mathf.Lerp(startVol, 0f, t / duration);
            yield return null;
        }

        musicSource.Stop();
        musicSource.clip                  = newMusic.GetClip();
        musicSource.loop                  = newMusic.loop;
        musicSource.outputAudioMixerGroup = newMusic.mixerGroup;
        musicSource.volume                = 0f;
        musicSource.Play();

        // Fade in
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            musicSource.volume = Mathf.Lerp(0f, newMusic.volume, t / duration);
            yield return null;
        }
        musicSource.volume = newMusic.volume; // đảm bảo đúng giá trị cuối
    }
}