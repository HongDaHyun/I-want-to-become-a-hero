using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using TMPro;
using DG.Tweening;
using Sirenix.OdinInspector;
using Redcode.Pools;
using UnityEngine.UI;

public enum CardType { Player, Monster, Trap, Npc, Item, Equipment }

public abstract class Card : MonoBehaviour, IPoolObject, IPointerClickHandler
{
    [Title("UI")]
    [SerializeField, Required] Image mainImg;
    [SerializeField, Required] protected TMP_Text nameTxt;
    [SerializeField] protected TMP_Text hpTxt, dmgTxt;

    [Title("변수")]
    public abstract CardType Type { get; }

    public int Hp { get; private set; }
    public int MaxHp { get; private set; }
    public int Dmg { get; private set; }
    public bool IsDead => Hp <= 0;

    public event Action<Card> Clicked;

    [Title("컴포넌트")]
    RectTransform rect;

    public int Index { get; private set; }

    public void OnCreatedInPool()
    {
        name = name.Replace("(Clone)", "");
        rect = (RectTransform)transform;
    }

    public void OnGettingFromPool()
    {
        Clicked = null;
        rect.DOKill();
        rect.localScale = Vector3.one;
        OnReset();
    }

    protected virtual void OnReset() { }

    protected virtual void OnDisable()
        {
        if (rect != null) rect.DOKill();
    }

    // ----------------- 설정 / 스탯 -----------------

    public void Setup(int index, string name, int hp, int dmg, Sprite sprite)
    {
        // 변수 설정
        Index = index;
        MaxHp = hp;
        Hp = hp;
        Dmg = dmg;

        // UI 설정
        SetName(name);
        SetPortrait(sprite);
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

    private void SetPortrait(Sprite sprite)
    {
        mainImg.sprite = sprite;
    }

    private void RefreshStatsUI()
    {
        if (hpTxt != null) hpTxt.text = Hp.ToString();
        if (dmgTxt != null) dmgTxt.text = Dmg.ToString();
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

    // 사라지는 연출 (크기 1 -> 0)
    public Tween Vanish(float duration)
    {
        return rect.DOScale(0f, duration)
            .SetEase(Ease.InQuad)
            .SetLink(gameObject);
    }

    public Tween PopIn(float duration)
    {
        rect.localScale = Vector3.zero;
        return rect.DOScale(1f, duration)
            .SetEase(Ease.OutBack)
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
