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

public enum CardType { Player, Monster, Trap, Npc, Item, Equipment, Chest, Coin, Boss }

public abstract class Card : MonoBehaviour, IPoolObject, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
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
    Image mainValueImgCache, subValueImgCache;   // 처음 쓸 때 한 번만 찾음
    protected Image mainValueImg => mainValueImgCache != null ? mainValueImgCache
        : (mainValueImgCache = mainValueIcon != null ? mainValueIcon.GetComponent<Image>() : null);
    protected Image subValueImg => subValueImgCache != null ? subValueImgCache
        : (subValueImgCache = subValueIcon != null ? subValueIcon.GetComponent<Image>() : null);
    public bool FaceRight { get; private set; } = true;   // 그림은 기본적으로 오른쪽을 본다
    float FacingSign => FaceRight ? 1f : -1f;

    [Title("변수")]
    public abstract CardType Type { get; }

    public int Hp { get; protected set; }
    public int MaxHp { get; private set; }
    public int Dmg { get; private set; }
    public bool IsDead => Hp <= 0;
    public bool IsOverHp => Hp > MaxHp;   // 최대 체력을 넘은 상태 (오버 체력)

    public virtual bool FacesPlayer => false;     // 상호작용할 때 플레이어 쪽을 돌아보는지
    public virtual bool TurnsPlayer => true;     // 상호작용할 때 플레이어가 이 카드 쪽으로 방향을 바꾸는지

    public event Action<Card> Clicked;
    // 스테이지 레벨 = 지금 직급 순서 + 1 (인턴 1, 사원 2 …, 직급마다 던전이 하나)
    protected static int StageLevel => GameManager.HasInstance ? (int)GameManager.Instance.rank + 1 : 1;

    // 기준값 ± 스테이지 레벨 중 무작위 (최소 1): 몬스터 체력, 트랩 공격력
    protected static int RollByStage(int baseValue)
    {
        int level = StageLevel;
        return Mathf.Max(1, UnityEngine.Random.Range(baseValue - level, baseValue + level + 1));   // 정수 Random.Range는 끝값 미포함이라 +1
    }

    [Title("피격")]
    [SerializeField] RectTransform hpIcon;       // 피격 시 숫자가 깎이는 아이콘 (main 또는 sub 아이콘). 비우면 피격되지 않음
    [SerializeField] bool isCharacter = true;   // 캐릭터 카드: 맞으면 그림이 찌그러졌다 밀리며 기울어짐 + 처음 생성될 때 플레이어 쪽을 바라봄 (아이템·트랩·코인 등은 끔)
    public bool IsCharacter => isCharacter;

    protected RectTransform portraitRect;
    // 카드 중심 → 그림 영역 중심까지의 거리 (카드 기준 좌표). 화살 발사 위치 등에 사용
    public Vector2 PortraitOffset =>
        (Vector2)rect.InverseTransformPoint(portraitRect.TransformPoint(portraitRect.rect.center));
    protected Vector2 portraitPos;
    Color portraitColor;
    Sequence hitSeq;

    // 연출용 (게임 오버 등)
    public Image Portrait => portrait;
    public RectTransform MainIcon => mainValueIcon;
    public RectTransform SubIcon => subValueIcon;


    [Title("컴포넌트")]
    RectTransform rect;
    CanvasGroup dimGroup;
    Canvas fogCanvas;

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
        SetDim(false);
        Clicked = null;
        rect.DOKill();
        rect.localScale = Vector3.one;
        hitSeq?.Kill();
        FaceRight = true;
        ResetHitVisual();
        OnReset();
    }

    // 튜토리얼: 누를 수 없는 카드를 흐리게 (CanvasGroup은 처음 흐리게 할 때만 붙음)
    public void SetDim(bool dim, float alpha = 0.35f)
    {
        if (dimGroup == null)
        {
            if (!dim) return;
            dimGroup = gameObject.AddComponent<CanvasGroup>();
        }
        dimGroup.alpha = dim ? alpha : 1f;
    }

    protected virtual void OnReset()
    {
        SetDim(false);
    } // 풀에서 다시 꺼낼 때 이전 구독 정리

    protected virtual void OnDisable()
    {
        if (rect != null) rect.DOKill();
        pressRoutine = null;
        longPressed = false;
    }

    // ----------------- 설정 / 스탯 -----------------

    // 모든 카드 공통 초기화 (하위 클래스의 Setup에서만 호출)
    // hp, dmg는 수치가 있는 카드만 넘긴다 (없으면 0)
    public string CardName { get; private set; }   // 화면 이름 (예: 풀슬라임)
    public string CardId { get; private set; }     // 엔딩 target 비교용 (id 없으면 이름)
    public virtual string InfoKey => CardName;   // CardInfos.csv에서 이 카드를 찾을 이름 (포션처럼 화면 이름과 다르면 재정의)

    // 설명 속 {main} {sub}를 카드에 보이는 숫자로 바꿈 (main = 큰 숫자, sub = 작은 숫자)
    public string FillInfo(string text)
        => string.IsNullOrEmpty(text) ? text : text.Replace("{main}", Hp.ToString()).Replace("{sub}", Dmg.ToString());
    protected void Init(int index, string name, Sprite sprite, Sprite hurtSprite = null, int hp = 0, int dmg = 0, string id = null)
    {
        Index = index;
        MaxHp = hp;
        Hp = hp;
        Dmg = dmg;

        CardName = name;
        CardId = string.IsNullOrEmpty(id) ? name : id;   // ← 추가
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

    // 카드 그림 교체 (트랩 활성/비활성 등)
    protected void ChangePortrait(Sprite sprite)
    {
        if (sprite == null) return;
        portrait.sprite = sprite;
        normalSprite = sprite;
    }

    Color? mainTxtBase;   // 숫자 원래 색 (오버 체력 색에서 되돌릴 때)

    protected virtual void RefreshStatsUI()
    {
        if (mainValueTxt != null)
        {
            mainValueTxt.text = Hp.ToString();
            if (mainTxtBase == null) mainTxtBase = mainValueTxt.color;
            mainValueTxt.color = IsOverHp ? GameColors.I.lime : mainTxtBase.Value;
        }
        if (subValueTxt != null) subValueTxt.text = Dmg.ToString();
    }

    public void TakeDmg(int amount)
    {
        Hp = Mathf.Max(0, Hp - amount);
        RefreshStatsUI();
    }

    protected void SetHp(int hp)
    {
        Hp = Mathf.Clamp(hp, 0, Mathf.Max(MaxHp, Hp));   // 넘친 체력은 유지, 회복으로 새로 넘치지는 않음
        RefreshStatsUI();
    }

    protected void SetDmg(int dmg)
    {
        Dmg = Mathf.Max(0, dmg);
        RefreshStatsUI();
    }

    // 연출용: 숫자를 모두 0으로 (게임 오버 등)
    public void ClearStats()
    {
        SetHp(0);
        SetDmg(0);
    }

    // ----------------- 피격 -----------------

    enum HitSlot { None, Main, Sub }
    HitSlot Slot => hpIcon == null ? HitSlot.None
                  : hpIcon == mainValueIcon ? HitSlot.Main
                  : hpIcon == subValueIcon ? HitSlot.Sub
                  : HitSlot.None;

    public bool CanBeHit => Slot != HitSlot.None;
    public int HitValue => Slot == HitSlot.Main ? Hp : Slot == HitSlot.Sub ? Dmg : 0;   // 지금 깎일 숫자

    // hpIcon의 숫자를 dmg만큼 깎는다. 0이 되면 true (카드 파괴)
    public bool ReceiveHit(int dmg)
    {
        if (Slot == HitSlot.Main) TakeDmg(dmg);
        else if (Slot == HitSlot.Sub) SetDmg(Dmg - dmg);
        else return false;

        OnHitValueChanged(HitValue);
        return HitValue <= 0;
    }

    // 피격으로 숫자가 바뀌었을 때 카드별 실제 값도 맞춘다 (포션 회복량, 수리량 등)
    protected virtual void OnHitValueChanged(int value) { }

    // ----------------- 상호작용 -----------------

    // 플레이어가 이 카드와 부딪혔을 때의 처리 (카드 종류마다 재정의)
    public virtual IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield break;
    }

    // 상호작용이 끝난 뒤 플레이어가 이 칸으로 이동하는지 (상점, NPC처럼 이동하지 않는 카드는 false로 재정의)
    public virtual bool AdvanceAfterInteract => true;
    // 턴 끝 행동 순서: 작은 값부터, 같은 값끼리는 동시에
    public virtual int TurnOrder => 0;
    // 턴이 끝날 때마다 호출 (트랩 카운트 등). 필요한 카드만 재정의
    public virtual IEnumerator OnTurnEnd(CardManager board) { yield break; }

    // ----------------- 입력 -----------------

    public void OnPointerClick(PointerEventData eventData)
    {
        if (longPressed) { longPressed = false; return; }   // 길게 눌러 설명을 열었으면, 손을 뗄 때의 클릭은 무시
        Clicked?.Invoke(this);
    }

    // ----------------- 길게 누르기 (설명 말풍선) -----------------

    [Title("길게 누르기")]
    [SerializeField] float longPressTime = 0.4f;
    Coroutine pressRoutine;
    bool longPressed;   // 설명을 연 상태 (이어서 오는 클릭을 무시하려고)

    public void OnPointerDown(PointerEventData eventData)
    {
        CancelPress();
        longPressed = false;
        pressRoutine = StartCoroutine(PressRoutine());
    }

    public void OnPointerUp(PointerEventData eventData) => CancelPress();

    public void OnPointerExit(PointerEventData eventData)
    {
        CancelPress();
        longPressed = false;
    }

    IEnumerator PressRoutine()
    {
        yield return new WaitForSecondsRealtime(longPressTime);
        pressRoutine = null;
        if (CardManager.HasInstance && CardManager.Instance.ShowInfo(this)) longPressed = true;
    }

    void CancelPress()
    {
        if (pressRoutine == null) return;
        StopCoroutine(pressRoutine);
        pressRoutine = null;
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

    // 바라보는 방향을 애니메이션 없이 바로 (생성할 때 등)
    public void SetFacing(bool right)
    {
        FaceRight = right;
        portraitRect.DOKill();
        portraitRect.localScale = new Vector3(FacingSign, 1f, 1f);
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

    // 피격: 모든 카드는 빨갛게 번쩍 + 흔들림. 캐릭터 카드(isCharacter)는 그림이 찌그러졌다 밀리는 동작까지
    public Tween PlayHit(bool blocked = false, bool silent = false)   // blocked: 방패가 다 막음 → 하늘색으로 번쩍, 아픈 표정 없음
    {
        if (!silent) AudioManager.Play(blocked ? Sfx.ShieldBlock : Sfx.Hit);

        hitSeq?.Kill();   // 이전 피격 연출이 아직 돌고 있으면 멈추고 처음부터 (흔들림이 겹쳐 각도가 남는 것 방지)
        ResetHitVisual();

        RectTransform heart = hpIcon != null ? hpIcon : (mainValueTxt != null ? mainValueTxt.rectTransform : null);
        float w = rect.rect.width;
        float f = FacingSign;                                  // 반전 상태 유지용
        float back = -f;                                       // 뒤쪽 방향
        Vector2 knock = new Vector2(back * w * 0.04f, 0f);
        float lean = -9f * back;

        hitSeq = DOTween.Sequence().SetLink(gameObject);

        // ── 1. 메인 동작 (0 ~ 0.34초) ──
        // 0.00 ~ 0.05: 납작하게 눌림 + 빨개짐
        hitSeq.AppendInterval(0.05f);
        if (isCharacter) hitSeq.Join(portraitRect.DOScale(new Vector3(1.14f * f, 0.86f, 1f), 0.05f));
        hitSeq.Join(portrait.DOColor(blocked ? GameColors.I.skyBlue : GameColors.I.pink, 0.05f));

        // 0.05 ~ 0.12: 반동으로 늘어나며 뒤로 밀리고 기울어짐
        hitSeq.AppendInterval(0.07f);
        if (isCharacter)
        {
            hitSeq.Join(portraitRect.DOScale(new Vector3(0.94f * f, 1.07f, 1f), 0.07f));
            hitSeq.Join(portraitRect.DOLocalRotate(new Vector3(0f, 0f, lean), 0.07f));
            hitSeq.Join(portraitRect.DOAnchorPos(portraitPos + knock, 0.07f));
        }

        // 0.12 ~ 0.34: 탄력 있게 원래대로 + 빨강이 빠짐
        hitSeq.AppendInterval(0.22f);
        if (isCharacter)
        {
            hitSeq.Join(portraitRect.DOScale(new Vector3(f, 1f, 1f), 0.22f).SetEase(Ease.OutBack));
            hitSeq.Join(portraitRect.DOLocalRotate(Vector3.zero, 0.22f).SetEase(Ease.OutBack));
            hitSeq.Join(portraitRect.DOAnchorPos(portraitPos, 0.22f).SetEase(Ease.OutBack));
        }
         hitSeq.Join(portrait.DOColor(portraitColor, 0.18f));

        // ── 2. 곁들이는 동작 (0초에 동시 시작) ──
        hitSeq.InsertCallback(0f, () => { if (!blocked && hurtSprite != null) portrait.sprite = hurtSprite; });   // 아픈 표정 (막았으면 없음)
        hitSeq.Insert(0f, rect.DOPunchRotation(new Vector3(0f, 0f, 4f), 0.3f, 10, 1f));
        if (heart != null) hitSeq.Insert(0f, heart.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f));

        // ── 3. 끝 (0.34 ~ 0.44초) ──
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
        if (isCharacter)   // 모양 연출을 끈 카드(회전형 트랩)는 그림의 크기, 회전, 위치를 건드리지 않음
        {
            portraitRect.localScale = new Vector3(FacingSign, 1f, 1f);
            portraitRect.localRotation = Quaternion.identity;
            portraitRect.anchoredPosition = portraitPos;
        }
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

    // 안개가 켜져 있을 때만, 이 카드를 안개 위로 올림 (트랩 연출이 안개에 가려 안 보이지 않게). 끝나면 false로 되돌림
    public void ShowAboveFog(bool on)
    {
        if (on && (CardManager.Instance == null || CardManager.Instance.Fog == null || !CardManager.Instance.Fog.IsOn)) return;
        if (fogCanvas == null && !TryGetComponent(out fogCanvas))
        {
            if (!on) return;
            fogCanvas = gameObject.AddComponent<Canvas>();
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();   // 올린 동안에도 눌리게
        }
        fogCanvas.overrideSorting = on;
        if (on && fogCanvas.rootCanvas != null) fogCanvas.sortingOrder = fogCanvas.rootCanvas.sortingOrder + 1;
    }
}
