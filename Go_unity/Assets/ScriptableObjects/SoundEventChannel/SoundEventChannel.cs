using System;
using UnityEngine;

[CreateAssetMenu(fileName = "SoundEventChannel", menuName = "Scriptable Objects/SoundEventChannel")]

public class SoundEventChannel : ScriptableObject
{
    public event Action<SoundData, Vector3?> OnSoundRequested;

    public void RaiseEvent(SoundData sound, Vector3? pos = null)
        => OnSoundRequested?.Invoke(sound, pos);
}