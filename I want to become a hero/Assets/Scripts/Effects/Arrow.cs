using System;
using DG.Tweening;
using Redcode.Pools;
using UnityEngine;
using UnityEngine.UI;

// 화살 발사기에서 쏘는 화살: from에서 to까지 빠르게 날아간 뒤 onArrive를 부르고 풀로 돌아간다
// 그림은 오른쪽을 향한 화살 (중심이 캔버스 정중앙). 날아가는 방향으로 자동 회전
[RequireComponent(typeof(Image))]
public class Arrow : MonoBehaviour, IPoolObject
{
    RectTransform rect;
    Image img;

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");

        rect = (RectTransform)transform;
        img = GetComponent<Image>();

        img.raycastTarget = false;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
    }

    public void OnGettingFromPool()
    {
        rect.DOKill();
        img.DOKill();
        img.color = Color.white;
    }

    // fadeOut: 보드 밖으로 쏠 때처럼 맞을 대상이 없으면 날아가면서 사라진다
    public Tween Fly(Vector2 from, Vector2 to, float size, float duration, Action onArrive, bool fadeOut)
    {
        rect.anchoredPosition = from;
        rect.sizeDelta = new Vector2(size, size);

        Vector2 d = to - from;
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        rect.SetAsLastSibling();

        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Append(rect.DOAnchorPos(to, duration).SetEase(Ease.InQuad));   // 점점 빨라지며 꽂힘
        if (fadeOut) seq.Join(img.DOFade(0f, duration));
        seq.AppendCallback(() =>
        {
            onArrive?.Invoke();
            PoolManager.Instance.TakeToPool<Arrow>(name, this);
        });
        return seq;
    }
}
