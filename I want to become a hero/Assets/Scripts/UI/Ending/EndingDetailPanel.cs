using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 엔딩 상세 패널 (퇴직 증명서): 퇴직증명서에서 모은 카드를 누르면 열림
//   띠 색·도장: 탭 / 보안 등급·태그: security / 유형: cause → EndingManager / 사유·비고: CSV
//   화면 아무 곳이나 누르면 닫힘
// 이 스크립트는 항상 켜진 오브젝트에 붙이고, 실제 패널(root)만 켜고 끈다
public class EndingDetailPanel : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] GameObject root;      // 어두운 판 + 증명서 (처음엔 꺼 둠)
    [SerializeField, Required] Image dim;            // 어두운 판 (Button: 누르면 닫힘)
    [SerializeField, Required] RectTransform paper;  // 증명서 (톡 튀어나옴)

    [Title("내용")]
    [SerializeField, Required] Image band;           // 머리 띠 (탭 색)
    [SerializeField, Required] Image portrait;           // 엔딩 그림
    [SerializeField, Required] TMP_Text securityTxt; // 보안 등급
    [SerializeField, Required] TMP_Text typeTxt;     // 유형
    [SerializeField, Required] TMP_Text reasonTxt;   // 사유
    [SerializeField, Required] TMP_Text noteTxt;     // 비고
    [SerializeField, Required] TMP_Text bonusTxt;    // 오른쪽 위 태그 (+1%)

    [Title("도장")]
    [SerializeField, Required] RectTransform stamp;  // 도장 묶음 (글자 + 테두리)
    [SerializeField, Required] TMP_Text stampTxt;    // 도장 글자 (순직 / 퇴사 / 특수)
    [SerializeField] Graphic stampRing;              // 도장 테두리 (있으면 탭 색)
    [SerializeField] float stampAngle = -12f;        // 도장 기울기

    [Title("연출")]
    [SerializeField, Range(0f, 1f)] float dimAlpha = 0.6f;
    [SerializeField] float popDuration = 0.25f;
    [SerializeField] float stampDelay = 0.15f;       // 증명서가 뜬 뒤 도장 찍기까지

    Sequence anim;
    CanvasGroup stampGroup;

    void Awake()
    {
        if (dim.TryGetComponent(out Button button)) button.onClick.AddListener(Close);
        stampGroup = stamp.GetComponent<CanvasGroup>();
        root.SetActive(false);
    }

    public void Open(EndingData e, bool locked = false)
    {
        Fill(e, locked);

        root.SetActive(true);

        anim?.Kill();
        SetAlpha(dim, 0f);
        paper.localScale = Vector3.one * 0.85f;
        stamp.gameObject.SetActive(false);

        anim = DOTween.Sequence().SetLink(gameObject)
            .Join(dim.DOFade(dimAlpha, popDuration))
            .Join(paper.DOScale(1f, popDuration).SetEase(Ease.OutBack));
        if (!locked)   // 못 모은 엔딩에는 도장이 없다
            anim.AppendInterval(stampDelay)
                .AppendCallback(() => stamp.gameObject.SetActive(true))
                .Append(StampTween());
    }

    public void Close()
    {
        if (!root.activeSelf) return;
        anim?.Kill();
        anim = DOTween.Sequence().SetLink(gameObject)
            .Join(dim.DOFade(0f, popDuration * 0.8f))
            .Join(paper.DOScale(0.85f, popDuration * 0.8f).SetEase(Ease.InBack))
            .OnComplete(() => root.SetActive(false));
    }

    void Fill(EndingData e, bool locked)
    {
        Color tabColor = locked ? GameColors.I.gray : EndingPanel.TabColor(e.tab);

        band.color = tabColor;

        portrait.sprite = locked ? null : e.portraitSprite;
        portrait.preserveAspect = true;
        portrait.gameObject.SetActive(!locked && e.portraitSprite != null);

        if (locked)   // 못 모은 엔딩: 정보는 ???로, 비고 자리에 힌트
        {
            securityTxt.text = "???";
            typeTxt.text = "???";
            reasonTxt.text = "???";
            noteTxt.text = string.IsNullOrEmpty(e.hint) ? "아직 알려진 단서가 없습니다." : "[힌트]\n" + e.hint.Replace("/", "\n");
            bonusTxt.text = $"+{(int)e.security}%";
            return;
        }

        securityTxt.text = e.security.ToString();
        typeTxt.text = EndingManager.TypeOf(e.cause);
        reasonTxt.text = e.reason;
        noteTxt.text = string.IsNullOrEmpty(e.note) ? "" : e.note.Replace("/", "\n");   // CSV의 / → 줄바꿈
        bonusTxt.text = $"+{(int)e.security}%";

        stampTxt.text = e.tab.ToString();
        stampTxt.color = tabColor;
        if (stampRing != null) stampRing.color = tabColor;
    }

    // 도장: 크게 떠 있다가 쾅 찍히고, 종이가 살짝 흔들림
    Sequence StampTween()
    {
        stamp.localRotation = Quaternion.Euler(0f, 0f, stampAngle);
        stamp.localScale = Vector3.one * 1.8f;
        if (stampGroup != null) stampGroup.alpha = 0f;

        Sequence s = DOTween.Sequence()
            .Append(stamp.DOScale(1f, 0.12f).SetEase(Ease.InQuad));
        if (stampGroup != null) s.Join(stampGroup.DOFade(1f, 0.08f));
        s.Append(paper.DOShakeAnchorPos(0.15f, 6f, 20));
        return s;
    }

    static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }
}