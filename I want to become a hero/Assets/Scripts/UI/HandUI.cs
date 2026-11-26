using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// 화면 왼쪽 아래: 플레이어가 착용한 무기(이미지, 공격력, 내구도)를 손에 쥔 모습으로 보여준다
// 사용: CardManager에서 플레이어를 만든 뒤 handUI.Bind(player) 호출
public class HandUI : MonoBehaviour
{
    [Title("손과 무기")]
    [SerializeField, Required] RectTransform handBack;
    [SerializeField, Required] Image weaponImg;
    [SerializeField, Required] RectTransform handFront;

    [Title("수치")]
    [SerializeField, Required] RectTransform dmgIcon;
    [SerializeField, Required] TMP_Text dmgText;
    [SerializeField, Required] Image durIcon;
    [SerializeField, Required] TMP_Text durText;
    [SerializeField, Required] Sprite durNormal;     // 쇠 주괴
    [SerializeField, Required] Sprite durCracked;    // 금 간 쇠 주괴 (내구도 1)

    [Title("연출")]
    [SerializeField] float hideMargin = 40f;                               // 화면 밖으로 빠질 때 여유 거리 (해상도와 무관하게 자동 계산 + 이만큼 더)
    [SerializeField] float slideDuration = 0.25f;
    [SerializeField] float swingAngle = 14f;                               // 공격할 때 휘두르는 각도
    [SerializeField] Color warnColor = new Color(0.910f, 0.231f, 0.231f);  // Res64 #E83B3B (내구도 1 경고)

    [Title("반응형 크기")]
    [SerializeField] float referenceWidth = 1080f;                         // 이 화면 폭(캔버스 단위)일 때 지금 배치한 크기 그대로
    [SerializeField, MinMaxSlider(0.3f, 2f, true)] Vector2 scaleClamp = new Vector2(0.75f, 1.4f);  // 너무 작아지거나 커지지 않게

    RectTransform rect;
    Vector2 shownPos;        // 현재 화면 크기에 맞춘 보이는 위치
    Vector2 baseShownPos;    // 에디터에서 배치한 원래 위치
    float lastWidth = -1f;
    bool visible;
    Card_Player player;
    Sequence seq;
    Tween warnTween;
    Color durTextColor;

    void Awake()
    {
        rect = (RectTransform)transform;

        // 판 위 카드 클릭을 막지 않게 손 UI의 모든 이미지/텍스트 Raycast Target을 끈다
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false;

        baseShownPos = rect.anchoredPosition;
        shownPos = baseShownPos;
        durTextColor = durText.color;

        // 처음에는 무기가 없으니 화면 밖에 숨겨 둔다 (알파는 건드리지 않음)
        Canvas.ForceUpdateCanvases();   // Canvas Scaler가 적용된 크기로 계산하기 위해
        ApplyScale(true);
    }

    void LateUpdate() => ApplyScale(false);   // 화면 크기가 바뀌었을 때만 실제로 다시 계산

    // 화면 폭에 비례해서 손 전체 크기와 모서리 여백을 맞춘다
    void ApplyScale(bool force)
    {
        float width = ((RectTransform)rect.parent).rect.width;
        if (!force && Mathf.Approximately(width, lastWidth)) return;
        lastWidth = width;

        float s = Mathf.Clamp(width / referenceWidth, scaleClamp.x, scaleClamp.y);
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
        float right = float.MinValue;

        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
        {
            g.rectTransform.GetWorldCorners(corners);
            foreach (Vector3 c in corners)
                right = Mathf.Max(right, parent.InverseTransformPoint(c).x);
        }

        float dist = right - parent.rect.xMin + hideMargin;   // 지금 위치에서 왼쪽으로 이만큼 가면 완전히 사라짐
        return new Vector2(rect.anchoredPosition.x - dist, shownPos.y);
    }

    void OnDestroy()
    {
        if (player != null) player.WeaponChanged -= OnWeaponChanged;
    }

    // 플레이어 카드와 연결 (플레이어가 새로 만들어질 때마다 호출)
    public void Bind(Card_Player p)
    {
        if (player != null) player.WeaponChanged -= OnWeaponChanged;
        player = p;
        player.WeaponChanged += OnWeaponChanged;

        if (player.HasWeapon) { Refresh(); Show(); }
        else Hide(true);
    }

    // ----------------- 이벤트 -----------------

    void OnWeaponChanged(WeaponEvent e)
    {
        switch (e)
        {
            case WeaponEvent.Equip: Refresh(); Show(); break;
            case WeaponEvent.Swap: PlaySwap(); break;
            case WeaponEvent.Use: Refresh(); PlaySwing(); break;
            case WeaponEvent.Break: PlayBreak(); break;
        }
    }

    // ----------------- 표시 -----------------

    void Refresh()
    {
        if (!player.HasWeapon) return;

        EquipmentData w = player.Weapon;
        weaponImg.sprite = w.sprite;
        dmgText.text = w.dmg.ToString();
        durText.text = player.WeaponDurability.ToString();

        bool warn = player.WeaponDurability <= 1;
        durIcon.sprite = warn ? durCracked : durNormal;
        SetWarning(warn);
    }

    // 내구도 1: 숫자가 빨갛게 깜빡인다
    void SetWarning(bool on)
    {
        warnTween?.Kill();
        durText.color = durTextColor;
        if (!on) return;

        warnTween = durText.DOColor(warnColor, 0.45f)
            .SetLoops(-1, LoopType.Yoyo)
            .SetEase(Ease.InOutSine)
            .SetLink(gameObject);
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
        weaponImg.rectTransform.localScale = Vector3.one;
        seq.Append(rect.DOAnchorPos(shownPos, slideDuration).SetEase(Ease.OutCubic));
        seq.Append(weaponImg.rectTransform.DOPunchScale(Vector3.one * 0.15f, 0.25f, 6, 0.5f));
        seq.Join(dmgIcon.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
        seq.Join(durIcon.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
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
        RectTransform w = weaponImg.rectTransform;
        seq.Append(w.DOScale(0f, 0.12f).SetEase(Ease.InBack));
        seq.AppendCallback(Refresh);
        seq.Append(w.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        seq.Join(dmgIcon.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
        seq.Join(durIcon.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f));
    }

    // 사용: 손과 무기를 함께 휘두르고, 내구도 숫자가 펄떡인다
    void PlaySwing()
    {
        Begin();
        Vector3 swing = new Vector3(0f, 0f, -swingAngle);   // 칼끝이 오른쪽 위 → 시계 방향으로 내려친다
        foreach (RectTransform r in new[] { handBack, weaponImg.rectTransform, handFront })
        {
            r.localRotation = Quaternion.identity;
            seq.Join(r.DOPunchRotation(swing, 0.3f, 1, 0.5f));
        }
        seq.Join(durIcon.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f));
    }

    // 부서짐: 무기가 부풀었다가 사라지고, 손이 화면 밖으로 내려간다
    void PlayBreak()
    {
        Begin();
        visible = false;
        SetWarning(false);
        RectTransform w = weaponImg.rectTransform;
        Vector2 hidden = HiddenPos();   // 무기가 작아지기 전에 미리 계산
        seq.Append(w.DOScale(1.25f, 0.1f).SetEase(Ease.OutQuad));
        seq.Append(w.DOScale(0f, 0.15f).SetEase(Ease.InBack));
        seq.Join(dmgIcon.DOScale(0f, 0.15f));
        seq.Join(durIcon.rectTransform.DOScale(0f, 0.15f));
        seq.AppendInterval(0.1f);
        seq.Append(rect.DOAnchorPos(hidden, slideDuration).SetEase(Ease.InCubic));
        seq.AppendCallback(() =>   // 다음 장착을 위해 크기 원래대로
        {
            w.localScale = Vector3.one;
            dmgIcon.localScale = Vector3.one;
            durIcon.rectTransform.localScale = Vector3.one;
        });
    }
}