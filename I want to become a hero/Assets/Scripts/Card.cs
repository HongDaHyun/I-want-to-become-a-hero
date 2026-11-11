using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Sirenix.OdinInspector;
using Redcode.Pools;

public class Card : MonoBehaviour, IPoolObject
{
    [Title("UI")]
    [SerializeField] Image background;
    [SerializeField] TMP_Text label;

    public int Index { get; private set; }

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");
    }

    public void OnGettingFromPool()
    {
    }

    public void Setup(int index, string text)
    {
        Index = index;
        label.text = text;
    }
}
