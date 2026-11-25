using UnityEngine;
using System;

[RequireComponent(typeof(RectTransform))]
public class BoardAreaNotifier : MonoBehaviour
{
    public event Action SizeChanged;

    private void OnRectTransformDimensionsChange()
    {
        SizeChanged?.Invoke();
    }
}
