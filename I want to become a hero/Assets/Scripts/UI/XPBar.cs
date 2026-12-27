using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Redcode.Pools;

// 경험치 바: 판 아래에 붙어 판 크기에 맞춰 커지고 작아진다
// 채움(Filled) + 채움 오른쪽 끝을 따라다니며 출렁이는 물결(4프레임) + 수치 텍스트 + 사원증(직급)
// 사용: CardManager가 경험치·직급을 알려 줌 (ExpChanged, SetRank)
public class XPBar : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] Image fill;              // Image Type: Filled / Horizontal / Origin Left
    [SerializeField, Required] Image wave;              // Fill의 자식, 채움 끝에 붙는 물결
    [SerializeField, Required] Sprite[] waveFrames;     // XP_Wave_0 ~ 3
    [SerializeField, Required] TMP_Text expTxt;

    [Title("사원증")]
    [SerializeField, Required] RectTransform nameTag;   // 사원증 전체 (젬이 빨려 드는 곳, 승진 때 뒤집힘)
    public RectTransform NameTag => nameTag;   // 안내 말풍선이 사원증을 가리킬 때
    [SerializeField, Required] Image band;              // 밴드 (Icon_NameTag_Fill, 직급 색)
    [SerializeField, Required] TMP_Text rankTxt;        // 직급 이름
    [SerializeField] GameObject badge;                  // 승진 확률 보너스 뱃지 (0이면 숨김)
    [SerializeField] TMP_Text badgeTxt;
    [SerializeField] string promotePop = "Effect_Pop2";  // 승진 때 터지는 이펙트 풀 이름
    [SerializeField] float popSize = 1.4f;              // 이펙트 크기 (사원증 폭 대비)

    [Title("사원증 알림 (엔딩을 모았는데 아직 퇴직증명서를 안 열어 봤을 때)")]
    [SerializeField] float tagHintInterval = 2.5f;   // 이 간격마다 한 번 통통
    [SerializeField] float tagHintScale = 0.18f;     // 커지는 비율
    bool tagHint;

    [Title("승진 확률 탭")]
    [SerializeField, Required] TMP_Text promotionTxt;           // PromotionTab 안의 글자
    [SerializeField] float promotionPopupSize = 400f;   // 승진 확률 팝업 글자 크기 기준 (클수록 큼)
    [SerializeField] string promotionFormat = "승진 확률: {0}%";

    [Title("경험치 젬")]
    [SerializeField, Required] RectTransform fxLayer;   // 젬이 날아다닐 부모 (최상위 Canvas)
    [SerializeField] float gemInterval = 0.07f;          // 젬이 하나씩 도착하는 간격
    [SerializeField] float gemFlyDuration = 0.4f;        // 사원증까지 날아가는 시간
    [SerializeField] Sprite bonusGemSprite;   // 퍽·장비로 더 얻는 경험치 젬

    [Title("연출")]
    [SerializeField] float idleFps = 6f;                // 평소 출렁임 속도 (초당 프레임)
    [SerializeField] float riseFps = 16f;               // 차오를 때 출렁임 속도
    [SerializeField] float riseDuration = 0.5f;         // 차오르는 시간

    RectTransform waveRect;
    float shown;          // 지금 화면에 보이는 비율 (0~1)
    Sequence tagSeq;
    float frameTimer;
    int frame;
    bool rising;
    Sequence seq;
    CardManager cm;
    int shownPercent = -1;   // 지금 탭에 보이는 승진 확률 (처음엔 튀지 않게 -1)
    Vector3 promoBaseScale;   // 글자의 원래 크기 (PromotionTab을 뒤집어 둔 Scale Y -1 포함)

    void Awake()
    {
        waveRect = wave.rectTransform;
        fill.raycastTarget = wave.raycastTarget = false;
        Apply(0f);
        SetBadge(0f);   // 뱃지는 처음엔 숨김 (값은 엔딩 패널이 넣어 줌)
    }

    void Start()
    {
        cm = CardManager.Instance;
        cm.ExpChanged += OnExpChanged;
        cm.PromotionChanged += RefreshPromotion;
        if (EndingManager.HasInstance) EndingManager.Instance.Changed += RefreshTagHint;
        EndingPanel.Opened += RefreshTagHint;
        RefreshTagHint();
        SetExp(cm.Exp, cm.ExpToPromote, false);
        RefreshPromotion();
    }

    void OnDestroy()
    {
        // static 이벤트라 먼저 풀어야 함 (씬을 다시 불러도 사라진 XPBar가 남아서 오류 나지 않게)
        EndingPanel.Opened -= RefreshTagHint;
        if (EndingManager.HasInstance) EndingManager.Instance.Changed -= RefreshTagHint;

        if (cm == null) return;
        cm.ExpChanged -= OnExpChanged;
        cm.PromotionChanged -= RefreshPromotion;
    }

    void OnExpChanged() => SetExp(cm.Exp, cm.ExpToPromote);

    // 퇴직증명서함에 NEW 카드가 있으면 사원증이 주기적으로 커졌다 작아짐
    void RefreshTagHint()
    {
        if (nameTag == null) return;   // 사라진 XPBar가 불려도 조용히 넘어감
        tagHint = EndingManager.HasInstance && EndingManager.Instance.HasNew;
        if (!tagHint && !DOTween.IsTweening(nameTag)) nameTag.localScale = Vector3.one;
    }

    // 경험치 젬 연출: worldFrom에서 count개가 흩어져 나와, 하나씩 사원증으로 빨려 들어간다
    // 젬이 사원증에 닿을 때마다 경험치 +1 → 숫자와 바가 하나씩 오른다
    public void PlayGems(Vector3 worldFrom, int count, float spread, int bonusCount = 0)
    {
        int total = count + bonusCount;
        if (total > 0) AudioManager.Play(Sfx.GemDrop);
        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(worldFrom) - fxLayer.rect.center;
        for (int i = 0; i < total; i++)
        {
            Gem gem = PoolManager.Instance.GetFromPool<Gem>("ExpGem");
            gem.transform.SetParent(fxLayer, false);
            if (i >= count) gem.SetSprite(bonusGemSprite);   // 뒤쪽은 보너스 젬
            Vector2 scatter = from + UnityEngine.Random.insideUnitCircle * spread;
            gem.Play(from, scatter, nameTag, 0.1f + i * gemInterval, gemFlyDuration, OnGemArrive);
        }
    }

    void OnGemArrive()
    {
        AudioManager.PlayGem();   // 먹을수록 한 음씩 올라감 (높은 도에서 멈춤)
        cm.AddExp(1);
        if (tagSeq != null && tagSeq.IsActive()) return;   // 뒤집히는 중이면 통통 생략
        nameTag.DOKill(true);
        nameTag.localScale = Vector3.one;
        nameTag.DOPunchScale(Vector3.one * 0.15f, 0.18f, 4, 0.5f).SetLink(gameObject);
    }

    void Update()
    {
        // 사원증 알림: 다른 연출(젬 통통, 승진)이 없을 때만 주기적으로 한 번 커졌다 작아짐
        if (tagHint && !DOTween.IsTweening(nameTag))
        {
            float t = Time.unscaledTime % tagHintInterval;
            float pulse = t < 0.5f ? Mathf.Sin(t / 0.5f * Mathf.PI) : 0f;   // 0.5초 동안 한 번 통통, 나머지는 쉼
            nameTag.localScale = Vector3.one * (1f + tagHintScale * pulse);
        }

        // 물결 프레임 넘기기 (차오르는 중에는 빠르게)
        frameTimer += Time.deltaTime * (rising ? riseFps : idleFps);
        if (frameTimer >= 1f)
        {
            frameTimer -= 1f;
            frame = (frame + 1) % waveFrames.Length;
            wave.sprite = waveFrames[frame];
        }
    }

    // 경험치 표시. 시험이 끝나 0이 되면 가득 찬 바가 쭉 내려감
    public void SetExp(int cur, int max, bool animate = true)
    {
        float target = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;
        expTxt.text = $"{cur}/{max}";

        seq?.Kill();
        if (!animate)
        {
            Apply(target);
            return;
        }

        rising = true;
        seq = DOTween.Sequence().SetLink(gameObject)
            .Append(DOTween.To(() => shown, Apply, target, riseDuration).SetEase(Ease.OutCubic))
            .OnComplete(() => rising = false)
            .OnKill(() => rising = false);
    }

    // 직급 표시: 밴드 색 + 이름. animate면 pop2가 터지면서 바뀜 (승진)
    public void SetRank(PlayerData data, bool animate)
    {
        Color c = data.BandColor;
        tagSeq?.Kill();
        nameTag.DOKill(true);              // 통통 튀던 연출도 끝내고
        nameTag.localScale = Vector3.one;  // 원래 크기에서 시작

        if (!animate)
        {
            rankTxt.text = data.JobName;
            band.color = c;
            return;
        }

        tagSeq = DOTween.Sequence().SetLink(gameObject)
            .Append(nameTag.DOScale(0.85f, 0.1f).SetEase(Ease.InQuad))   // 살짝 움츠렸다가
            .AppendCallback(() =>
            {
                PlayPromotePop();                                         // 뿅!
                rankTxt.text = data.JobName;                              // 터지는 순간 새 직급으로
                band.color = c;
            })
            .Append(nameTag.DOScale(1.2f, 0.1f).SetEase(Ease.OutQuad))   // 톡 커졌다가
            .Append(nameTag.DOScale(1f, 0.25f).SetEase(Ease.OutBack));   // 제자리로
    }

    // 사원증 가운데에서 이펙트 (젬과 같은 fxLayer 위에)
    void PlayPromotePop()
    {
        AudioManager.Play(Sfx.Transform);   // 사원증이 뿅 하고 바뀔 때 (pop-1, 2)
        Effect fx = PoolManager.Instance.GetFromPool<Effect>(promotePop);
        fx.transform.SetParent(fxLayer, false);

        // NameTag의 Pivot이 오른쪽 끝(1, 0.5)이라 position 대신 사각형의 가운데를 씀
        Vector3 center = nameTag.TransformPoint(nameTag.rect.center);
        Vector2 pos = (Vector2)fxLayer.InverseTransformPoint(center) - fxLayer.rect.center;
        fx.Play(pos, nameTag.rect.width * (nameTag.lossyScale.x / fxLayer.lossyScale.x) * popSize);
    }

    // 승진 확률 보너스 뱃지 (0.09 → "+9%")
    void SetBadge(float bonus)
    {
        if (badge == null) return;
        badge.SetActive(bonus > 0f);
        if (badgeTxt != null) badgeTxt.text = $"+{bonus * 100f:0}%";
    }

    // 승진 확률 탭 위에 글자 팝업 (예스맨 퍽 등)
    public void ShowPromotionPopup(string text, Color color)
    {
        PopUp_Text p = PoolManager.Instance.GetFromPool<PopUp_Text>("PopUp_Text");
        p.transform.SetParent(fxLayer, false);   // 최상위 Canvas → 판보다 위에 그려짐

        // 탭 글자의 화면 위치를 fxLayer 기준 좌표로 (팝업 앵커가 가운데라서 rect.center를 뺀다)
        Vector2 pos = (Vector2)fxLayer.InverseTransformPoint(promotionTxt.rectTransform.position) - fxLayer.rect.center;
        p.Play(text, color, pos, promotionPopupSize);
    }

    // 승진 확률 탭: 숫자가 바뀌면 통통 (처음 표시할 때는 튀지 않음)
    void RefreshPromotion()
    {
        SetBadge(cm.EndingBonus);   // 뱃지도 데이터 기준으로

        int percent = Mathf.RoundToInt(cm.PromotionChance * 100f);
        promotionTxt.text = string.Format(promotionFormat, percent);

        if (shownPercent >= 0 && percent != shownPercent)
        {
            RectTransform rt = promotionTxt.rectTransform;
            rt.DOKill(true);
            if (promoBaseScale == Vector3.zero) promoBaseScale = rt.localScale;   // 처음 한 번만 저장
            rt.localScale = promoBaseScale;
            rt.DOPunchScale(promoBaseScale * 0.25f, 0.3f, 6, 0.5f).SetLink(gameObject);

            if (percent > shownPercent)   // 올랐을 때만: NPC, 엔딩 수집, 퍽 등 원인과 상관없이
                ShowPromotionPopup($"+{percent - shownPercent}%", GameColors.I.green);
        }
        shownPercent = percent;
    }

    // 채움 비율 적용: 채움 길이 + 물결 위치 (0이면 물결 숨김)
    void Apply(float r)
    {
        shown = r;
        fill.fillAmount = r;
        waveRect.anchorMin = new Vector2(r, 0f);
        waveRect.anchorMax = new Vector2(r, 1f);
        wave.enabled = r > 0.001f;
    }

#if UNITY_EDITOR
    public void TestGems() => PlayGems(fxLayer.position, 5, 150f);
#endif
}