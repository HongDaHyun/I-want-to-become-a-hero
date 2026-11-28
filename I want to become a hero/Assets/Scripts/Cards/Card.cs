using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using TMPro;
using DG.Tweening;
using Sirenix.OdinInspector;
using Redcode.Pools;
using UnityEngine.UI;
using System.Collections;

public enum CardType { Player, Monster, Trap, Npc, Item, Equipment, Chest }

public abstract class Card : MonoBehaviour, IPoolObject, IPointerClickHandler
{
    [Title("UI")]
    [SerializeField, Required] Image portrait;
    Sprite normalSprite, hurtSprite;
    [SerializeField, Required] protected TMP_Text nameTxt;
    [SerializeField] protected TMP_Text mainValueTxt, subValueTxt;
    // 아이콘 = 숫자 텍스트의 부모 (프리팹에서 아이콘 안에 숫자를 넣어 두면 자동으로 찾음)
    // 숫자가 없는 카드는 null
    protected RectTransform mainValueIcon => mainValueTxt != null ? (RectTransform)mainValueTxt.transform.parent : null;
    protected RectTransform subValueIcon => subValueTxt != null ? (RectTransform)subValueTxt.transform.parent : null;
    public bool FaceRight { get; private set; } = true;   // 그림은 기본적으로 오른쪽을 본다
    float FacingSign => FaceRight ? 1f : -1f;

    [Title("변수")]
    public abstract CardType Type { get; }

    public int Hp { get; private set; }
    public int MaxHp { get; private set; }
    public int Dmg { get; private set; }
    public bool IsDead => Hp <= 0;

    public virtual bool FacesPlayer => false;     // 상호작용할 때 플레이어 쪽을 돌아보는지
    public virtual bool TurnsPlayer => true;     // 상호작용할 때 플레이어가 이 카드 쪽으로 방향을 바꾸는지

    public event Action<Card> Clicked;

    [Title("피격 연출")]
    [SerializeField] RectTransform hpIcon;       // 하트 아이콘 (비워두면 hpTxt 사용)
    [SerializeField] Color hitColor = new Color(0.965f, 0.506f, 0.506f);   // Res64 #F68181

    protected RectTransform portraitRect;
    protected Vector2 portraitPos;
    Color portraitColor;
    Sequence hitSeq;


    [Title("컴포넌트")]
    RectTransform rect;

    public int Index { get; private set; }

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");
        rect = (RectTransform)transform;

        portraitRect = portrait.rectTransform;
        // 피벗을 발밑(0.5, 0)으로: 늘어나는 앵커라서 offset을 보존하면 위치가 안 바뀐다
        Vector2 oMin = portraitRect.offsetMin, oMax = portraitRect.offsetMax;
        portraitRect.pivot = new Vector2(0.5f, 0f);
        portraitRect.offsetMin = oMin;
        portraitRect.offsetMax = oMax;

        portraitPos = portraitRect.anchoredPosition;
        portraitColor = portrait.color;
    }

    public void OnGettingFromPool()
    {
        Clicked = null;
        rect.DOKill();
        rect.localScale = Vector3.one;
        hitSeq?.Kill();
        FaceRight = true;
        ResetHitVisual();
        OnReset();
    }

    protected virtual void OnReset() { } // 풀에서 다시 꺼낼 때 이전 구독 정리

    protected virtual void OnDisable()
        {
        if (rect != null) rect.DOKill();
    }

    // ----------------- 설정 / 스탯 -----------------

    // 모든 카드 공통 초기화 (하위 클래스의 Setup에서만 호출)
    // hp, dmg는 수치가 있는 카드만 넘긴다 (없으면 0)
    protected void Init(int index, string name, Sprite sprite, Sprite hurtSprite = null, int hp = 0, int dmg = 0)
    {
        Index = index;
        MaxHp = hp;
        Hp = hp;
        Dmg = dmg;

        SetName(name);
        SetPortrait(sprite, hurtSprite);
        RefreshStatsUI();
    }

    public void SetIndex(int idx)
    {
        Index = idx;
    }

    protected virtual void SetName(string name)
    {
        nameTxt.text = name;
    }

    private void SetPortrait(Sprite sprite, Sprite hurt)
    {
        if (sprite != null) portrait.sprite = sprite;
        normalSprite = portrait.sprite;
        hurtSprite = hurt;
    }

    private void RefreshStatsUI()
    {
        if (mainValueTxt != null) mainValueTxt.text = Hp.ToString();
        if (subValueTxt != null) subValueTxt.text = Dmg.ToString();
    }

    public void TakeDmg(int amount)
    {
        Hp = Mathf.Max(0, Hp - amount);
        RefreshStatsUI();
    }

    protected void SetHp(int hp)
    {
        Hp = Mathf.Clamp(hp, 0, MaxHp);
        RefreshStatsUI();
    }

    protected void SetDmg(int dmg)
    {
        Dmg = Mathf.Max(0, dmg);
        RefreshStatsUI();
    }

    // ----------------- 상호작용 -----------------

    // 플레이어가 이 카드와 부딪혔을 때의 처리 (카드 종류마다 재정의)
    public virtual IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield break;
    }

    // 상호작용이 끝난 뒤 플레이어가 이 칸으로 이동하는지 (상점, NPC처럼 이동하지 않는 카드는 false로 재정의)
    public virtual bool AdvanceAfterInteract => true;

    // ----------------- 입력 -----------------

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked?.Invoke(this);
    }

    // ----------------- 연출 -----------------

    // 이동
    public Tween MoveTo(Vector2 target, float duration)
    {
        return rect.DOAnchorPos(target, duration)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    // 바라보는 방향 전환 (짧게 뒤집히는 연출)
    public Tween Face(bool right, float duration = 0.1f)
    {
        FaceRight = right;
        return portraitRect.DOScaleX(FacingSign, duration)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    // 사라지는 연출 (크기 1 -> 0)
    public Tween Vanish(float duration)
    {
        return rect.DOScale(0f, duration)
            .SetEase(Ease.InBack)
            .SetLink(gameObject);
    }

    // 생성 연출 (크기 0 -> 1)
    public Tween PopIn(float duration)
    {
        rect.localScale = Vector3.zero;
        return rect.DOScale(1f, duration)
            .SetEase(Ease.OutBack)
            .SetLink(gameObject);
    }

    // 피격
    public Tween PlayHit()
    {
        ResetHitVisual();

        RectTransform heart = hpIcon != null ? hpIcon : (mainValueTxt != null ? mainValueTxt.rectTransform : null);
        float w = rect.rect.width;
        float f = FacingSign;                                  // 반전 상태 유지용
        float back = -f;                                       // 뒤쪽 방향
        Vector2 knock = new Vector2(back * w * 0.04f, 0f);
        float lean = -9f * back;

        hitSeq = DOTween.Sequence().SetLink(gameObject);

        // ── 1. 메인 동작 (Append: 0초부터 순서대로) ──
        hitSeq.Append(portraitRect.DOScale(new Vector3(1.14f * f, 0.86f, 1f), 0.05f));
        hitSeq.Join(portrait.DOColor(hitColor, 0.05f));

        hitSeq.Append(portraitRect.DOScale(new Vector3(0.94f * f, 1.07f, 1f), 0.07f));
        hitSeq.Join(portraitRect.DOLocalRotate(new Vector3(0f, 0f, lean), 0.07f));
        hitSeq.Join(portraitRect.DOAnchorPos(portraitPos + knock, 0.07f));

        hitSeq.Append(portraitRect.DOScale(new Vector3(f, 1f, 1f), 0.22f).SetEase(Ease.OutBack));
        hitSeq.Join(portraitRect.DOLocalRotate(Vector3.zero, 0.22f).SetEase(Ease.OutBack));
        hitSeq.Join(portraitRect.DOAnchorPos(portraitPos, 0.22f).SetEase(Ease.OutBack));
        hitSeq.Join(portrait.DOColor(portraitColor, 0.18f));

        // ── 2. 곁들이는 동작 (Insert: 메인 동작과 동시에 시작) ──
        hitSeq.InsertCallback(0f, () => { if (hurtSprite != null) portrait.sprite = hurtSprite; });   // 맞는 순간 >< 표정
        hitSeq.Insert(0f, rect.DOPunchRotation(new Vector3(0f, 0f, 4f), 0.3f, 10, 1f));
        if (heart != null)
            hitSeq.Insert(0f, heart.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f));

        // ── 3. 모든 동작이 끝난 뒤 (AppendCallback: 맨 끝) ──
        hitSeq.AppendInterval(0.1f);                                   // 아픈 표정을 잠깐 더 보여주기
        hitSeq.AppendCallback(() => portrait.sprite = normalSprite);   // 원래 표정으로

        return hitSeq;
    }

    // 회복: 하트(main) 아이콘이 통통 튄다 (피격 때처럼)
    public Tween PlayHeal()
    {
        if (mainValueIcon == null) return DOTween.Sequence();

        mainValueIcon.DOKill(true);
        mainValueIcon.localScale = Vector3.one;
        return mainValueIcon.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }


    void ResetHitVisual()
    {
        portraitRect.localScale = new Vector3(FacingSign, 1f, 1f);
        portraitRect.localRotation = Quaternion.identity;
        portraitRect.anchoredPosition = portraitPos;
        portrait.color = portraitColor;
        if (normalSprite != null) portrait.sprite = normalSprite;

        rect.localRotation = Quaternion.identity;
        if (hpIcon != null) hpIcon.localScale = Vector3.one;
        else if (mainValueTxt != null) mainValueTxt.rectTransform.localScale = Vector3.one;
    }

    // 공격: 바라보는 방향으로 툭 튀어나갔다가 돌아옴 (위치는 원래대로 복귀)
    public Tween PlayAttack()
    {
        rect.SetAsLastSibling();                 // 다른 카드 위로 보이게

        float w = rect.rect.width;
        Vector2 forward = new Vector2(FacingSign, 0f);
        Vector2 start = rect.anchoredPosition;

        return DOTween.Sequence()
            .Append(rect.DOAnchorPos(start - forward * w * 0.05f, 0.08f).SetEase(Ease.OutQuad))  // 뒤로 기 모으기
            .Append(rect.DOAnchorPos(start + forward * w * 0.2f, 0.07f).SetEase(Ease.InQuad))    // 앞으로 돌진
            .Append(rect.DOAnchorPos(start, 0.15f).SetEase(Ease.OutQuad))                         // 복귀
            .SetLink(gameObject);
    }

    // 트윈 없이 즉시 배치 (레이아웃 갱신, 생성 시 사용)
    public void SnapTo(Vector2 pos)
    {
        rect.DOKill();
        rect.localScale = Vector3.one;
        rect.anchoredPosition = pos;
    }
}
