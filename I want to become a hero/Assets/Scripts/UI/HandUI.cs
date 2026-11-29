using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public enum HandSlot { Weapon, Shield }

// 화면 왼쪽 아래: 플레이어가 착용한 무기(이미지, 공격력, 내구도)를 손에 쥔 모습으로 보여준다
// 사용: CardManager에서 플레이어를 만든 뒤 handUI.Bind(player) 호출
public class HandUI : MonoBehaviour
{
    [Title("담당 장비")]
    [SerializeField] HandSlot slot = HandSlot.Weapon;   // 왼손 = Weapon, 오른손 = Shield

    [Title("손과 무기")]
    [SerializeField, Required] RectTransform handBack;
    [SerializeField, Required] Image equipImg;
    [SerializeField, Required] RectTransform handFront;

    [Title("수치")]
    [SerializeField, Required] RectTransform mainIcon;
    [SerializeField, Required] TMP_Text mainTxt;
    [SerializeField] Image subIcon;
    [SerializeField] TMP_Text subTxt;

    [Title("가변 스프라이트")]
    [SerializeField, Required] Sprite iconNormal;     // 왼손: 쇠 주괴 / 오른손: 방패 아이콘
    [SerializeField, Required] Sprite iconCracked;    // 값이 1일 때 아이콘

    [Title("연출")]
    [SerializeField] float hideMargin = 40f;                               // 화면 밖으로 빠질 때 여유 거리 (해상도와 무관하게 자동 계산 + 이만큼 더)
    [SerializeField] float slideDuration = 0.25f;
    [SerializeField] float swingAngle = 14f;                               // 공격할 때 휘두르는 각도
    [SerializeField] Color warnColor = new Color(0.910f, 0.231f, 0.231f);  // Res64 #E83B3B (값 1 경고)
    [SerializeField] Color blockColor = new Color(0.302f, 0.608f, 0.902f);   // Res64 #4D9BE6 (방패가 막은 양)
    [SerializeField] Color repairColor = new Color32(0xF7, 0x96, 0x17, 0xFF);   // 수리 팝업 색 (카드 수리 FX와 같은 주황)
    [SerializeField] Color enhanceColor = new Color32(0xF9, 0xC2, 0x2B, 0xFF);   // 강화 성공 (금색)
    [SerializeField] float popupSize = 560f;   // 팝업 글자 크기 기준 (카드 높이와 비슷하게, 캔버스 단위)

    RectTransform rect;
    Vector2 shownPos;        // 현재 화면 크기에 맞춘 보이는 위치
    Vector2 baseShownPos;    // 에디터에서 배치한 원래 위치
    bool visible;
    public float Height => rect.rect.height * rect.localScale.y;     // 화면에 실제로 보이는 손 UI 높이 (캔버스 단위)
    Card_Player player;

    bool IsWeapon => slot == HandSlot.Weapon;
    bool FromRight => !IsWeapon;                                    // 오른손은 오른쪽 화면 밖에서 들어온다
    bool Has => IsWeapon ? player.HasWeapon : player.HasShield;

    Image mainIconImg;
    Image WarnIcon => IsWeapon ? subIcon : mainIconImg;      // 무기: 내구도 칸 / 방패: 방어도 칸
    TMP_Text WarnText => IsWeapon ? subTxt : mainTxt;

    Sequence seq;
    Tween warnTween;
    Color warnTxtColor;
    int lastValue;   // 마지막으로 표시한 방어도 (막은 양 계산용)

    void Awake()
    {
        rect = (RectTransform)transform;

        // 판 위 카드 클릭을 막지 않게 손 UI의 모든 이미지/텍스트 Raycast Target을 끈다
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false;

        baseShownPos = rect.anchoredPosition;
        shownPos = baseShownPos;
        mainIconImg = mainIcon.GetComponent<Image>();
        warnTxtColor = WarnText.color;

        // 처음에는 무기가 없으니 화면 밖에 숨겨 둔다 (알파는 건드리지 않음)
        Canvas.ForceUpdateCanvases();   // Canvas Scaler가 적용된 크기로 계산하기 위해
        rect.anchoredPosition = HiddenPos();
    }

    // 크기 적용 (LayoutManager가 화면 크기에 맞춰 호출)
    public void SetScale(float s)
    {
        rect.localScale = new Vector3(s, s, 1f);
        shownPos = baseShownPos * s;   // 모서리에서 떨어진 거리도 같이 비례

        seq?.Kill(true);
        rect.anchoredPosition = visible ? shownPos : HiddenPos();
    }

    // 숨김 위치: 손·무기 중 가장 오른쪽 끝이 화면(부모) 왼쪽 끝 밖으로 나가는 위치를 매번 계산
    // → 기기 해상도/비율이 달라도, 손 크기를 바꿔도 항상 딱 화면 밖으로 빠진다
    Vector2 HiddenPos()
    {
        RectTransform parent = (RectTransform)rect.parent;
        Vector3[] corners = new Vector3[4];
        // 왼손: 가장 오른쪽 끝이 화면 왼쪽 밖으로 / 오른손: 가장 왼쪽 끝이 화면 오른쪽 밖으로
        float edge = FromRight ? float.MaxValue : float.MinValue;

        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
        {
            g.rectTransform.GetWorldCorners(corners);
            foreach (Vector3 c in corners)
            {
                float x = parent.InverseTransformPoint(c).x;
                edge = FromRight ? Mathf.Min(edge, x) : Mathf.Max(edge, x);
            }
        }

        float dist = FromRight
            ? parent.rect.xMax - edge + hideMargin       // 오른쪽으로 이만큼
            : -(edge - parent.rect.xMin + hideMargin);   // 왼쪽으로 이만큼
        return new Vector2(rect.anchoredPosition.x + dist, shownPos.y);
    }

    void Listen(bool on)
    {
        if (player == null) return;
        if (IsWeapon)
        {
            if (on) player.WeaponChanged += OnChanged;
            else player.WeaponChanged -= OnChanged;
        }
        else
        {
            if (on) player.ShieldChanged += OnChanged;
            else player.ShieldChanged -= OnChanged;
        }
    }

    void OnDestroy()
    {
        Listen(false);
    }

    // 플레이어 카드와 연결 (플레이어가 새로 만들어질 때마다 호출)
    public void Bind(Card_Player p)
    {
        Listen(false);
        player = p;
        Listen(true);

        if (Has) { Refresh(); Show(); }
        else Hide(true);
    }

    // ----------------- 이벤트 -----------------

    void OnChanged(EquipmentEvent e)
    {
        // 방패: 막았거나 부서졌으면, 줄어든 방어도만큼 아이콘에서 파란 팝업
        if (!IsWeapon && (e == EquipmentEvent.Use || e == EquipmentEvent.Break) && lastValue > 0)
            ShowPopup($"-{lastValue}", blockColor, mainIcon);

        switch (e)
        {
            case EquipmentEvent.Equip: Refresh(); Show(); break;
            case EquipmentEvent.Swap: PlaySwap(); break;
            case EquipmentEvent.Use: Refresh(); if (IsWeapon) PlaySwing(); else PlayBlock(); break;
            case EquipmentEvent.Break: PlayBreak(); break;
            case EquipmentEvent.Repair:
                int.TryParse(WarnText.text, out int before);   // 갱신 전 화면 숫자
                Refresh();
                int.TryParse(WarnText.text, out int after);    // 갱신 후 화면 숫자
                if (after > before) ShowPopup($"+{after - before}", repairColor, WarnIcon.rectTransform);
                PlayRepair();
                break;
            case EquipmentEvent.Enhance:
                int.TryParse(mainTxt.text, out int prevMain);   // 무기: 공격력 / 방패: 방어도
                int.TryParse(WarnText.text, out int prevDur);   // 무기: 내구도
                Refresh();
                int.TryParse(mainTxt.text, out int nextMain);
                int.TryParse(WarnText.text, out int nextDur);

                if (nextMain > prevMain) ShowPopup($"+{nextMain - prevMain}", enhanceColor, mainIcon);
                if (IsWeapon && nextDur > prevDur) ShowPopup($"+{nextDur - prevDur}", enhanceColor, WarnIcon.rectTransform);
                PlayEnhance();
                break;

            case EquipmentEvent.Destroy:
                PlayBreak();
                break;

        }
    }

    // ----------------- 표시 -----------------

    void Refresh()
    {
        if (!Has) return;

        if (IsWeapon)
        {
            equipImg.sprite = player.Weapon.sprite;
            mainTxt.text = player.WeaponDmg.ToString();
            subTxt.text = player.WeaponDurability.ToString();

            bool warn = player.WeaponDurability <= 1;
            WarnIcon.sprite = warn ? iconCracked : iconNormal;
            SetWarning(warn);
        }
        else
        {
            equipImg.sprite = player.Shield.sprite;
            mainTxt.text = player.ShieldDef.ToString();   // 남은 방어도
            lastValue = player.ShieldDef;

            bool warn = player.ShieldDef <= 1;
            WarnIcon.sprite = warn ? iconCracked : iconNormal;
            SetWarning(warn);
        }
    }

    // 내구도 1: 숫자가 빨갛게 깜빡인다
    void SetWarning(bool on)
    {
        warnTween?.Kill();
        WarnText.color = warnTxtColor;
        if (!on) return;

        warnTween = WarnText.DOColor(warnColor, 0.45f)
            .SetLoops(-1, LoopType.Yoyo)
            .SetEase(Ease.InOutSine)
            .SetLink(gameObject);
    }

    // 손 UI 아이콘 위에 팝업 텍스트 (막은 양, 수리량 등 공용)
    void ShowPopup(string text, Color color, RectTransform at)
    {
        RectTransform area = (RectTransform)rect.parent;
        PopUp_Text p = PoolManager.Instance.GetFromPool<PopUp_Text>("PopUp_Text");
        p.transform.SetParent(area, false);

        // 아이콘의 화면 위치를 부모 기준 좌표로 바꾼다 (팝업 앵커는 부모 가운데)
        Vector2 pos = (Vector2)area.InverseTransformPoint(at.position) - area.rect.center;
        p.Play(text, color, pos, popupSize * rect.localScale.x);   // 손 UI 크기에 맞춰 글자 크기도 비례
    }

    // ----------------- 연출 -----------------

    void Begin()
    {
        seq?.Kill(true);
        seq = DOTween.Sequence().SetLink(gameObject);
    }

    // 장착: 손이 화면 밖에서 쑥 올라오고, 무기가 톡 꽂힌다
    void Show()
    {
        Begin();
        visible = true;
        equipImg.rectTransform.localScale = Vector3.one;
        seq.Append(rect.DOAnchorPos(shownPos, slideDuration).SetEase(Ease.OutCubic));
        seq.Append(equipImg.rectTransform.DOPunchScale(Vector3.one * 0.15f, 0.25f, 6, 0.5f));
        seq.Join(mainIcon.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
        if (subIcon != null) seq.Join(subIcon.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
    }

    // 숨기기: 화면 밖으로 빠진다
    void Hide(bool instant = false)
    {
        Begin();
        visible = false;
        SetWarning(false);
        Vector2 hidden = HiddenPos();
        if (instant)
        {
            rect.anchoredPosition = hidden;
            return;
        }
        seq.Append(rect.DOAnchorPos(hidden, slideDuration).SetEase(Ease.InCubic));
    }

    // 교체: 기존 무기가 쏙 작아졌다가 새 무기가 톡 커진다
    void PlaySwap()
    {
        Begin();
        RectTransform w = equipImg.rectTransform;
        seq.Append(w.DOScale(0f, 0.12f).SetEase(Ease.InBack));
        seq.AppendCallback(Refresh);
        seq.Append(w.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        seq.Join(mainIcon.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
        if (subIcon != null) seq.Join(subIcon.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
    }

    // 사용: 손과 무기를 함께 휘두르고, 내구도 숫자가 펄떡인다
    void PlaySwing()
    {
        Begin();
        Vector3 swing = new Vector3(0f, 0f, -swingAngle);   // 칼끝이 오른쪽 위 → 시계 방향으로 내려친다
        foreach (RectTransform r in new[] { handBack, equipImg.rectTransform, handFront })
        {
            r.localRotation = Quaternion.identity;
            seq.Join(r.DOPunchRotation(swing, 0.3f, 1, 0.5f));
        }
        seq.Join(subIcon.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f));
    }

    // 막기: 손과 방패가 충격에 덜덜 떨리고, 방어도 숫자가 펄떡인다
    void PlayBlock()
    {
        Begin();
        foreach (RectTransform r in new[] { handBack, equipImg.rectTransform, handFront })
        {
            r.localRotation = Quaternion.identity;
            seq.Join(r.DOPunchRotation(new Vector3(0f, 0f, 8f), 0.3f, 8, 0.6f));
        }
        seq.Join(mainIcon.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f));
    }

    // 수리: 장비와 내구도(방어도) 아이콘이 통 튄다. 금 간 아이콘, 빨간 깜빡임은 Refresh에서 풀린다
    void PlayRepair()
    {
        Begin();
        RectTransform w = equipImg.rectTransform;
        w.localScale = Vector3.one;
        seq.Join(w.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.5f));
        seq.Join(WarnIcon.rectTransform.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.5f));
    }

    void PlayEnhance()
    {
        Begin();
        RectTransform w = equipImg.rectTransform;
        w.localScale = Vector3.one;
        seq.Join(w.DOPunchScale(Vector3.one * 0.3f, 0.4f, 8, 0.5f));                      // 장비 그림
        seq.Join(mainIcon.DOPunchScale(Vector3.one * 0.4f, 0.4f, 8, 0.5f));               // 공격력(방어도) 아이콘
        seq.Join(w.DOPunchRotation(new Vector3(0, 0, 10f), 0.4f, 8, 0.5f));
        if (IsWeapon) seq.Join(WarnIcon.rectTransform.DOPunchScale(Vector3.one * 0.4f, 0.4f, 8, 0.5f));   // 추가: 내구도 아이콘
    }

    // 부서짐: 무기가 부풀었다가 사라지고, 손이 화면 밖으로 내려간다
    void PlayBreak()
    {
        Begin();
        visible = false;
        SetWarning(false);
        RectTransform w = equipImg.rectTransform;
        Vector2 hidden = HiddenPos();   // 무기가 작아지기 전에 미리 계산
        seq.Append(w.DOScale(1.25f, 0.1f).SetEase(Ease.OutQuad));
        seq.Append(w.DOScale(0f, 0.15f).SetEase(Ease.InBack));
        seq.Join(mainIcon.DOScale(0f, 0.15f));
        if (subIcon != null) seq.Join(subIcon.rectTransform.DOScale(0f, 0.15f));
        seq.AppendInterval(0.1f);
        seq.Append(rect.DOAnchorPos(hidden, slideDuration).SetEase(Ease.InCubic));
        seq.AppendCallback(() =>   // 다음 장착을 위해 크기 원래대로
        {
            w.localScale = Vector3.one;
            mainIcon.localScale = Vector3.one;
            if (subIcon != null) subIcon.rectTransform.localScale = Vector3.one;
        });
    }
}