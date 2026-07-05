using UnityEngine;
using UnityEngine.Audio;

[CreateAssetMenu(fileName = "SoundData", menuName = "Scriptable Objects/SoundData")]
public class SoundData : ScriptableObject
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;
    public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
    public bool loop = false;
    public AudioMixerGroup mixerGroup;

    // Dùng UnityEngine.Random tường minh — tránh xung đột với System.Random
    public AudioClip GetClip() => clips[UnityEngine.Random.Range(0, clips.Length)];
    public float GetPitch()    => UnityEngine.Random.Range(pitchRange.x, pitchRange.y);
}