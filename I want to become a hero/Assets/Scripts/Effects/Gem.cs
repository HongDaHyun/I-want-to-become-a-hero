using System;
using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 경험치 젬 (풀링): 몬스터 자리에서 통통 튀며 흩어졌다가, 레벨 별로 빨려 들어간다
// 구조: ExpGem(루트 = 바닥 위치) ─ Shadow(바닥 그림자) / Gem(구체, 점프하는 부분)
// 사용: XPBar.PlayGems()가 풀에서 꺼내 Play()를 호출
public class Gem : MonoBehaviour, IPoolObject
{
    [Title("구성")]
    [SerializeField, Required] RectTransform gem;      // 구체 (튀어 오르는 부분)
    [SerializeField, Required] Image shadow;           // 바닥 그림자

    [Title("연출")]
    [SerializeField] float jumpPower = 60f;            // 흩어질 때 튀어 오르는 높이
    [SerializeField] float scatterDuration = 0.4f;     // 흩어지는 시간
    [SerializeField, MinMaxSlider(1f, 3f, true)]
    Vector2 sizeRange = new Vector2(1f, 1.6f);         // 젬 크기 배율 (지금 크기 = 1 = 최솟값)

    RectTransform rect;
    RectTransform shadowRect;
    Vector2 gemBasePos;        // 구체의 기본 위치 (그림자 위)
    Color shadowColor;
    Image orbImg;
    Sprite baseSprite;
    Sequence seq;

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");
        rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);

        shadowRect = shadow.rectTransform;
        gemBasePos = gem.anchoredPosition;
        shadowColor = shadow.color;
        orbImg = gem.GetComponent<Image>();
        baseSprite = orbImg.sprite;

        // 판 위 카드 클릭을 막지 않게
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false;
    }

    public void OnGettingFromPool()
    {
        seq?.Kill();
        gem.anchoredPosition = gemBasePos;
        gem.localScale = Vector3.one;
        shadowRect.localScale = Vector3.one;
        shadow.color = shadowColor;
        orbImg.sprite = baseSprite;   // 풀에서 다시 꺼내면 원래 젬으로
    }

    public void SetSprite(Sprite s)
    {
        if (s != null) orbImg.sprite = s;
    }

    void OnDisable()
    {
        seq?.Kill();
    }

    // from: 나오는 위치, scatter: 떨어질 위치 (둘 다 부모 기준 anchoredPosition)
    // target: 빨려 들어갈 대상 (별), wait: 떨어진 뒤 기다리는 시간 (젬마다 다르게 → 하나씩 순서대로 도착)
    public void Play(Vector2 from, Vector2 scatter, RectTransform target, float wait, float flyDuration, Action onArrive)
    {
        rect.anchoredPosition = from;
        rect.localScale = Vector3.zero;
        rect.SetAsLastSibling();
        float size = UnityEngine.Random.Range(sizeRange.x, sizeRange.y);   // 젬마다 크기 다르게

        seq = DOTween.Sequence().SetLink(gameObject);

        // 1) 톡 튀어나와 포물선을 그리며 흩어진다 (그림자는 바닥을 따라가고, 구체만 점프)
        seq.Append(rect.DOScale(size, 0.2f).SetEase(Ease.OutBack));
        seq.Join(rect.DOAnchorPos(scatter, scatterDuration).SetEase(Ease.OutQuad));
        seq.Join(gem.DOJumpAnchorPos(gemBasePos, jumpPower * size, 1, scatterDuration));
        seq.Join(shadowRect.DOScale(0.6f, scatterDuration * 0.5f).SetLoops(2, LoopType.Yoyo));   // 높이 뜨면 그림자가 작아짐

        // 2) 잠깐 기다렸다가
        seq.AppendInterval(wait);

        // 3) 별로 빨려 들어간다 (그림자는 바닥에서 사라지고, 구체는 점점 빨라지며 작아짐)
        seq.Append(shadow.DOFade(0f, 0.1f));
        seq.Join(rect.DOMove(target.position, flyDuration).SetEase(Ease.InCubic));
        seq.Join(gem.DOAnchorPos(Vector2.zero, flyDuration));   // 구체를 루트 중심으로 → 별 한가운데로 들어감
        seq.Join(rect.DOScale(size * 0.5f, flyDuration).SetEase(Ease.InQuad));   // 날아가며 자기 크기의 절반으로

        seq.OnComplete(() =>
        {
            onArrive?.Invoke();
            PoolManager.Instance.TakeToPool<Gem>(name, this);
        });
    }
}
