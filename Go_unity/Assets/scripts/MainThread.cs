using System;
using System.Collections.Generic;
using UnityEngine;

public class MainThread : MonoBehaviour
{
    static readonly Queue<Action> _queue = new();
    static readonly object        _lock  = new();
    public static MainThread Instance;

    void Awake() { Instance = this; DontDestroyOnLoad(gameObject); }

    void Update()
    {
        lock (_lock)
        {
            while (_queue.Count > 0) _queue.Dequeue()?.Invoke();
        }
    }

    public static void Run(Action action)
    {
        lock (_lock) { _queue.Enqueue(action); }
    }
}