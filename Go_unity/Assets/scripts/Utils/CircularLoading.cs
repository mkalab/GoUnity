using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CircularLoading : MonoBehaviour
{
    private RectTransform rectTransform;

    [SerializeField]
    private float rotationSpeed = 360f; // Degrees per second

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    void Update()
    {
        rectTransform.Rotate(0f, 0f, -rotationSpeed * Time.deltaTime);

    }
}
