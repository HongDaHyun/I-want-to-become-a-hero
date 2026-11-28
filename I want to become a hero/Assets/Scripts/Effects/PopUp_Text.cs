using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

// 데미지, 회복 등 숫자/글자가 톡 튀어나와 떠오르며 사라지는 팝업 (풀링)
[RequireComponent(typeof(TMP_Text))]
public class PopUp_Text : MonoBehaviour, IPoolObject
{
    [Title("연출")]
    [SerializeField] float fontRatio = 0.13f;   // 카드 높이 대비 글자 크기
    [SerializeField] float riseRatio = 0.22f;   // 카드 높이 대비 떠오르는 거리
    [SerializeField] float duration = 0.6f;

    [SerializeField] float holdTime = 0.5f;     // 다 떠오른 뒤 머무는 시간
    [SerializeField] float fadeTime = 0.25f;    // 사라지는 시간

    [SerializeField] float startScale = 0.4f;   // 처음 크기
    [SerializeField] float endScale = 1.15f;    // 다 떠올랐을 때 크기

    RectTransform rect;
    TMP_Text txt;
    Sequence seq;

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");

        rect = (RectTransform)transform;
        txt = GetComponent<TMP_Text>();

        txt.raycastTarget = false;
        txt.alignment = TextAlignmentOptions.Center;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
    }

    public void OnGettingFromPool()
    {
        seq?.Kill();
    }

    void OnDisable()
    {
        seq?.Kill();
    }

    public void Play(string text, Color color, Vector2 pos, float cardHeight)
    {
        txt.text = text;
        txt.color = color;
        txt.alpha = 1f;
        txt.fontSize = cardHeight * fontRatio;

        rect.sizeDelta = new Vector2(cardHeight, cardHeight * fontRatio * 1.5f);
        rect.anchoredPosition = pos;
        rect.localScale = Vector3.one * startScale;
        rect.SetAsLastSibling();

        seq = DOTween.Sequence().SetLink(gameObject);

        // 떠오르는 동안 작게 → 크게 (떠오르는 움직임과 같은 속도로)
        seq.Insert(0f, rect.DOScale(endScale, duration).SetEase(Ease.OutCubic));

        // 떠오르기
        seq.Insert(0f, rect.DOAnchorPosY(pos.y + cardHeight * riseRatio, duration).SetEase(Ease.OutCubic));
        // 다 떠오른 뒤 holdTime만큼 머물렀다가 사라지기
        // (TMP DOFade는 DOTween Pro 전용이라 DOTween.To로 처리)
        seq.Insert(duration + holdTime, DOTween.To(() => txt.alpha, a => txt.alpha = a, 0f, fadeTime));

        seq.OnComplete(() => PoolManager.Instance.TakeToPool<PopUp_Text>(name, this));
    }
}
