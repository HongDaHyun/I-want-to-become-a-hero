using System;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 상태별 모습
//   보유: 분기 색 띠, 원래 색 아이콘, 금색 테두리
//   구매 가능: 분기 색 띠, 원래 색 아이콘
//   잠김: 회색 띠, 회색 아이콘, 자물쇠
public class PerkNodeUI : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] Button button;
    [SerializeField, Required] Image band;        // 머리 색 띠 (Band, 분기 색을 입힘)
    [SerializeField, Required] Image icon;
    [SerializeField] TMP_Text nameTxt;            // 큰 노드만 (작은 노드는 비워 둠)
    [SerializeField, Required] GameObject lockMark;
    [SerializeField, Required] Image highlight;   // 살 수 있을 때 금색 테두리 (Glow, 맨 뒤)

    public string Id { get; private set; }
    public event Action<PerkNodeUI> Clicked;

    Color branchColor;

    void Awake()
    {
        button.onClick.AddListener(() => Clicked?.Invoke(this));
    }

    public void Setup(PerkData data, Color color, Sprite iconSprite)
    {
        Id = data.id;
        branchColor = color;
        icon.sprite = iconSprite;
        if (nameTxt != null) nameTxt.text = data.name;
    }

    public void SetState(PerkState state, bool affordable)
    {
        GameColors c = GameColors.I;
        bool owned = state == PerkState.Owned;

        // 보유: 분기 색 / 아직 안 삼: 회색
        band.color = owned ? branchColor : c.gray;
        icon.color = owned ? Color.white : c.gray;
        if (nameTxt != null) nameTxt.color = owned ? branchColor : c.gray;

        // 돈이 모자라서 못 사면 자물쇠
        lockMark.SetActive(!owned && !affordable);

        // 빛은 보유한 노드만 (선과 같은 빨강)
        highlight.gameObject.SetActive(owned);
        highlight.color = c.red;
    }

    // 보이기 / 숨기기 (animate면 톡 튀어나옴)
    public void SetVisible(bool show, bool animate)
    {
        if (gameObject.activeSelf == show) return;
        gameObject.SetActive(show);
        if (!show || !animate) return;

        transform.DOKill();
        transform.localScale = Vector3.zero;
        transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetLink(gameObject);
    }

    // 샀을 때 톡
    public void PlayBuy()
    {
        transform.DOKill(true);
        transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }

    // 살 수 없을 때 도리도리
    public void PlayDeny()
    {
        transform.DOKill(true);
        transform.DOShakePosition(0.3f, new Vector3(12f, 0f, 0f), 20, 0f).SetLink(gameObject);
    }
}
