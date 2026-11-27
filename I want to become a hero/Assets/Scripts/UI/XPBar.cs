using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Redcode.Pools;

// 경험치 바: 판 아래에 붙어 판 크기에 맞춰 커지고 작아진다
// 채움(Filled) + 채움 오른쪽 끝을 따라다니며 출렁이는 물결(4프레임) + 레벨/수치 텍스트
// 사용: xpBar.SetExp(레벨, 현재 경험치, 필요 경험치)
public class XPBar : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] Image fill;              // Image Type: Filled / Horizontal / Origin Left
    [SerializeField, Required] Image wave;              // Fill의 자식, 채움 끝에 붙는 물결
    [SerializeField, Required] Sprite[] waveFrames;     // XP_Wave_0 ~ 3
    [SerializeField, Required] TMP_Text levelTxt;
    [SerializeField, Required] TMP_Text expTxt;
    [SerializeField, Required] RectTransform star;      // 레벨 별 (젬이 빨려 들어가는 곳)

    [Title("경험치 젬")]
    [SerializeField, Required] RectTransform fxLayer;   // 젬이 날아다닐 부모 (최상위 Canvas)
    [SerializeField] float gemInterval = 0.07f;          // 젬이 하나씩 도착하는 간격
    [SerializeField] float gemFlyDuration = 0.4f;        // 별까지 날아가는 시간

    [Title("연출")]
    [SerializeField] float idleFps = 6f;                // 평소 출렁임 속도 (초당 프레임)
    [SerializeField] float riseFps = 16f;               // 차오를 때 출렁임 속도
    [SerializeField] float riseDuration = 0.5f;         // 차오르는 시간

    RectTransform waveRect;
    float shown;          // 지금 화면에 보이는 비율 (0~1)
    int shownLevel = -1;
    float frameTimer;
    int frame;
    bool rising;
    Sequence seq;
    GameManager gm;

    void Awake()
    {
        waveRect = wave.rectTransform;
        fill.raycastTarget = wave.raycastTarget = false;
        Apply(0f);
    }

    void Start()
    {
        gm = GameManager.Instance;
        gm.ExpChanged += OnExpChanged;
        SetExp(gm.lv, gm.exp, gm.ExpToNext, false);   // 처음엔 연출 없이
    }

    void OnDestroy()
    {
        if (gm != null) gm.ExpChanged -= OnExpChanged;
    }

    void OnExpChanged() => SetExp(gm.lv, gm.exp, gm.ExpToNext);

    // 경험치 젬 연출: worldFrom에서 count개가 흩어져 나와, 하나씩 별로 빨려 들어간다
    // 젬이 별에 닿을 때마다 경험치 +1 → 숫자와 바가 하나씩 오른다
    public void PlayGems(Vector3 worldFrom, int count, float spread)
    {
        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(worldFrom) - fxLayer.rect.center;
        for (int i = 0; i < count; i++)
        {
            ExpGem gem = PoolManager.Instance.GetFromPool<ExpGem>("ExpGem");
            gem.transform.SetParent(fxLayer, false);
            Vector2 scatter = from + UnityEngine.Random.insideUnitCircle * spread;
            gem.Play(from, scatter, star, 0.1f + i * gemInterval, gemFlyDuration, OnGemArrive);
        }
    }

    // 젬 하나가 별에 닿음: 경험치 +1, 별이 통통
    void OnGemArrive()
    {
        gm.AddExp(1);
        star.DOKill(true);
        star.localScale = Vector3.one;
        star.DOPunchScale(Vector3.one * 0.25f, 0.18f, 4, 0.5f).SetLink(gameObject);
    }

    void Update()
    {
        // 물결 프레임 넘기기 (차오르는 중에는 빠르게)
        frameTimer += Time.deltaTime * (rising ? riseFps : idleFps);
        if (frameTimer >= 1f)
        {
            frameTimer -= 1f;
            frame = (frame + 1) % waveFrames.Length;
            wave.sprite = waveFrames[frame];
        }
    }

    // 레벨과 경험치 표시. 레벨이 올랐으면 끝까지 찼다가 비우고 다시 차오른다
    public void SetExp(int level, int cur, int max, bool animate = true)
    {
        float target = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;
        expTxt.text = $"{cur}/{max}";

        seq?.Kill();

        if (!animate || shownLevel < 0)
        {
            shownLevel = level;
            levelTxt.text = level.ToString();
            Apply(target);
            return;
        }

        rising = true;
        seq = DOTween.Sequence().SetLink(gameObject);

        if (level > shownLevel)   // 레벨업: 끝까지 채우기 → 레벨 숫자 갱신 → 비우고 새 비율까지
        {
            seq.Append(DOTween.To(() => shown, Apply, 1f, riseDuration).SetEase(Ease.OutCubic));
            seq.AppendCallback(() =>
            {
                shownLevel = level;
                levelTxt.text = level.ToString();
                levelTxt.transform.DOPunchScale(Vector3.one * 0.4f, 0.3f, 6, 0.5f).SetLink(gameObject);
                Apply(0f);
            });
        }

        seq.Append(DOTween.To(() => shown, Apply, target, riseDuration).SetEase(Ease.OutCubic));
        seq.OnComplete(() => rising = false);
        seq.OnKill(() => rising = false);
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
    [Button("테스트: 젬 5개"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestGems() => PlayGems(fxLayer.position, 5, 150f);
#endif
}