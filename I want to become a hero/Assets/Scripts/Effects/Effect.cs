using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Sirenix.OdinInspector;
using Redcode.Pools;

[RequireComponent(typeof(Image), typeof(Animator))]
public class Effect : MonoBehaviour, IPoolObject
{
    [Title("스프라이트 한 프레임의 원본 크기 (가로/세로 비율 계산용)")]
    [SerializeField] Vector2 spriteRefSize;

    [Title("컴포넌트")]
    RectTransform rect;
    Image img;
    Animator anim;

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");

        rect = (RectTransform)transform;
        img = GetComponent<Image>();
        anim = GetComponent<Animator>();

        img.raycastTarget = false;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
    }

    public void OnGettingFromPool()
    {

    }

    public void Play(Vector2 pos, float width)
    {
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(width, width * spriteRefSize.y / spriteRefSize.x);
        rect.SetAsLastSibling();

        anim.Rebind();
        anim.Update(0f);
    }

    public void OnAnimationEnd()
    {
        PoolManager.Instance.TakeToPool<Effect>(name, this);
    }
}
