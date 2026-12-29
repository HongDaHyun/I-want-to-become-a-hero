using System;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 퇴직증명서의 엔딩 카드 한 장
//   모음: 탭 색 밴드 + 그림 + 이름 + 초록 보너스 태그
//   못 모음: 회색 밴드 + 연한 바탕 + "?" + 회색 보너스 태그 (보너스는 미리 보여 줌)
public class EndingCardUI : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] Image baseImage;   // 카드 몸통 (UI_EndCard_Base, 못 모으면 연한 색을 곱함)
    [SerializeField, Required] Image band;        // 머리 띠 (UI_EndCard_Band, 탭 색)
    [SerializeField, Required] Image icon;        // 가운데 그림 (CSV sprite)
    [SerializeField, Required] TMP_Text nameTxt;
    [SerializeField, Required] TMP_Text questionTxt;   // 못 모았을 때 "?"
    [SerializeField, Required] TMP_Text bonusTxt;
    [SerializeField, Required] TMP_Text newTxt;        // 왼쪽 위 "NEW!"

    public EndingData Data { get; private set; }
    public bool Owned { get; private set; }
    public event Action<EndingCardUI> Clicked;   // EndingPanel이 구독 (모은 카드 → 상세 패널)

    void Awake()
    {
        // 카드 맨 위 오브젝트의 Button을 누르면 알림
        if (TryGetComponent(out Button button)) button.onClick.AddListener(() => Clicked?.Invoke(this));
    }

    public void Set(EndingData e, bool owned, Color tabColor)
    {
        GameColors c = GameColors.I;
        Data = e;
        Owned = owned;

        baseImage.color = owned ? Color.white : c.mint;
        band.color = owned ? tabColor : c.gray;

        icon.sprite = e.iconSprite;
        icon.gameObject.SetActive(owned && e.iconSprite != null);   // 못 모은 카드는 그림 대신 "?"
        nameTxt.text = e.name;
        nameTxt.gameObject.SetActive(owned);
        questionTxt.gameObject.SetActive(!owned);

        bonusTxt.text = $"+{Mathf.RoundToInt(e.Bonus * 100f)}%";
    }

    public void SetNew(bool isNew)
    {
        newTxt.gameObject.SetActive(isNew);
        newTxt.color = GameColors.I.gold;
    }

    // 못 모은 카드를 눌렀을 때: 좌우로 살짝 흔들림
    public void PlayLocked()
    {
        RectTransform rt = (RectTransform)transform;
        rt.DOKill(true);
        rt.DOShakeAnchorPos(0.25f, new Vector2(8f, 0f), 20, 0f).SetLink(gameObject);
    }
}